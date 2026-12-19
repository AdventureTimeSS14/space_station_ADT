using System.Numerics;
using Content.Server.ADT.Salvage.Systems;
using Content.Server.Destructible;
using Content.Server.NPC.Components;
using Content.Server.NPC.HTN;
using Content.Server.Weapons.Melee;
using Content.Shared.ADT.Wendigo;
using Content.Shared.Body.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stealth;
using Content.Shared.Stealth.Components;
using Content.Shared.Tag;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Physics.Events;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Wendigo;

public sealed partial class ADTWendigoSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ADTWendigoAttacksSystem _attacks = default!;
    [Dependency] private ADTWendigoPortalSystem _portals = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private MegafaunaSystem _megafauna = default!;
    [Dependency] private MeleeWeaponSystem _melee = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MovementSpeedModifierSystem _speed = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedMoverController _mover = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStealthSystem _stealth = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StatusEffectsSystem _status = default!;
    [Dependency] private TagSystem _tag = default!;

    private readonly HashSet<Entity<DestructibleComponent>> _treeLookup = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTWendigoComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<ADTWendigoComponent, MoveEvent>(OnMove);
        SubscribeLocalEvent<ADTWendigoComponent, DamageChangedEvent>(OnDamageChanged);
        SubscribeLocalEvent<ADTWendigoComponent, MeleeHitEvent>(OnMeleeHit);
        SubscribeLocalEvent<ADTWendigoComponent, MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<ADTWendigoComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
        SubscribeLocalEvent<ADTWendigoComponent, StartCollideEvent>(OnStartCollide);
        SubscribeLocalEvent<ADTWendigoComponent, PreventCollideEvent>(OnPreventCollide);
    }

    private void OnMapInit(Entity<ADTWendigoComponent> ent, ref MapInitEvent args)
    {
        var coords = _transform.GetMapCoordinates(ent);
        if (coords.MapId != MapId.Nullspace)
            ent.Comp.StartingCoords = coords;

        var now = _timing.CurTime;
        ent.Comp.NextStalkAt = now + ent.Comp.OpenFireCooldown;
        ent.Comp.NextFrostAt = now + ent.Comp.OpenFireCooldown;
        ent.Comp.NextHowlAt = now + TimeSpan.FromSeconds(5);
        ent.Comp.NextStompAt = now + ent.Comp.StompCooldown;

        RefreshVisuals(ent);
    }

    private void OnMove(Entity<ADTWendigoComponent> ent, ref MoveEvent args)
    {
        if (_mobState.IsDead(ent) || args.OldPosition == args.NewPosition)
            return;

        if (_timing.CurTime < ent.Comp.NextStompAt)
            return;

        ent.Comp.NextStompAt = _timing.CurTime + ent.Comp.StompCooldown;
        ent.Comp.PendingStomp = true;
    }

    private void OnDamageChanged(Entity<ADTWendigoComponent> ent, ref DamageChangedEvent args)
    {
        if (_mobState.IsDead(ent))
            return;

        if (args.Origin != null &&
            args.DamageDelta != null &&
            args.DamageDelta.GetTotal() > FixedPoint2.Zero &&
            _timing.CurTime < ent.Comp.StalkUntil)
        {
            EndStalk(ent);
        }

        UpdateEnraged(ent);
    }

    private void OnMeleeHit(Entity<ADTWendigoComponent> ent, ref MeleeHitEvent args)
    {
        if (!args.IsHit || _mobState.IsDead(ent))
            return;

        foreach (var target in args.HitEntities)
        {
            if (target == ent.Owner)
                continue;

            if (TryComp<TransformComponent>(target, out var xform))
                Spawn(ent.Comp.ClawSlashProto, xform.Coordinates);

            var bleeding = TryComp<BloodstreamComponent>(target, out var blood) && blood.BleedAmount > 0f;
            var frosted = _status.HasStatusEffect(target, ent.Comp.FrostbiteEffect);
            if (bleeding || frosted)
                ActivateBloodFrenzy(ent);
        }
    }

    public void UpdateEnraged(Entity<ADTWendigoComponent> ent)
    {
        var max = _megafauna.GetMaxHealth(ent);
        var hp = _megafauna.GetHealth(ent);
        var enraged = max > 0f && hp <= max * ent.Comp.EnrageHealthFraction;

        if (ent.Comp.Enraged == enraged)
            return;

        ent.Comp.Enraged = enraged;
        RefreshVisuals(ent);
        _speed.RefreshMovementSpeedModifiers(ent.Owner);
    }

    public void ActivateBloodFrenzy(Entity<ADTWendigoComponent> ent)
    {
        ent.Comp.BloodFrenzyUntil = _timing.CurTime + ent.Comp.BloodFrenzyDuration;
        RefreshVisuals(ent);
        _speed.RefreshMovementSpeedModifiers(ent.Owner);
    }

    public void StartStalk(Entity<ADTWendigoComponent> ent)
    {
        ent.Comp.StalkSequence++;
        ent.Comp.StalkUntil = _timing.CurTime + ent.Comp.StalkDuration;
        var stealth = EnsureComp<StealthComponent>(ent);
        stealth.EnabledOnDeath = false;
        stealth.ExamineThreshold = 1f;
        _stealth.SetEnabled(ent, true, stealth);
        _stealth.SetVisibility(ent, ent.Comp.StalkVisibility, stealth);
        _speed.RefreshMovementSpeedModifiers(ent.Owner);
    }

    public void EndStalk(Entity<ADTWendigoComponent> ent)
    {
        ent.Comp.StalkSequence++;
        ent.Comp.StalkUntil = TimeSpan.Zero;
        if (TryComp<StealthComponent>(ent, out var stealth))
            _stealth.SetEnabled(ent, false, stealth);

        _speed.RefreshMovementSpeedModifiers(ent.Owner);
    }

    public void RefreshVisuals(Entity<ADTWendigoComponent> ent)
    {
        var frenzied = ent.Comp.Enraged || _timing.CurTime < ent.Comp.BloodFrenzyUntil;
        _appearance.SetData(ent, ADTWendigoVisuals.Frenzied, frenzied);
    }

    private void OnRefreshSpeed(Entity<ADTWendigoComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        var now = _timing.CurTime;
        if (now < ent.Comp.ImmobilizedUntil)
        {
            args.ModifySpeed(0f, 0f);
            return;
        }

        var mult = 1f;
        if (ent.Comp.Enraged)
            mult *= ent.Comp.EnrageSpeedMultiplier;
        if (now < ent.Comp.StalkUntil)
            mult *= ent.Comp.StalkSpeedMultiplier;
        if (now < ent.Comp.BloodFrenzyUntil)
            mult *= ent.Comp.BloodFrenzySpeedMultiplier;

        if (MathF.Abs(mult - 1f) > 0.001f)
            args.ModifySpeed(mult, mult);
    }

    public void Immobilize(Entity<ADTWendigoComponent> ent, TimeSpan duration)
    {
        var until = _timing.CurTime + duration;
        if (until <= ent.Comp.ImmobilizedUntil)
            return;

        ent.Comp.ImmobilizedUntil = until;
        _speed.RefreshMovementSpeedModifiers(ent.Owner);
        _megafauna.Schedule(ent, duration, () => _speed.RefreshMovementSpeedModifiers(ent.Owner));
    }

    private void OnMobStateChanged(Entity<ADTWendigoComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState == MobState.Alive)
        {
            ent.Comp.ImmobilizedUntil = TimeSpan.Zero;
            ent.Comp.PounceUntil = TimeSpan.Zero;
            RefreshVisuals(ent);
            _speed.RefreshMovementSpeedModifiers(ent.Owner);
            return;
        }

        if (args.NewMobState != MobState.Dead)
            return;

        ent.Comp.ImmobilizedUntil = TimeSpan.Zero;
        ent.Comp.PounceUntil = TimeSpan.Zero;
        ent.Comp.BloodFrenzyUntil = TimeSpan.Zero;
        ent.Comp.PendingStomp = false;
        EndStalk(ent);
        RefreshVisuals(ent);

        var coords = _transform.GetMoverCoordinates(ent);
        _megafauna.ClearSchedule(ent);
        _popup.PopupCoordinates(Loc.GetString("adt-wendigo-death", ("wendigo", ent.Owner)), coords, PopupType.LargeCaution);
        _audio.PlayPvs(ent.Comp.DeathSound, coords);
        _portals.SpawnExitPortal(ent.Comp.ExitPortalProto, ent.Comp.StartingCoords ?? _transform.GetMapCoordinates(ent));
    }

    public bool IsSmashableTree(Entity<ADTWendigoComponent> ent, EntityUid target)
    {
        return !TerminatingOrDeleted(target)
               && HasComp<DestructibleComponent>(target)
               && _tag.HasTag(target, ent.Comp.TreeTag);
    }

    private void OnPreventCollide(Entity<ADTWendigoComponent> ent, ref PreventCollideEvent args)
    {
        if (args.Cancelled || _mobState.IsDead(ent) || _timing.CurTime >= ent.Comp.PounceUntil)
            return;

        if (!IsSmashableTree(ent, args.OtherEntity))
            return;

        TrySmashTree(ent, args.OtherEntity);
        args.Cancelled = true;
    }

    private void OnStartCollide(Entity<ADTWendigoComponent> ent, ref StartCollideEvent args)
    {
        var now = _timing.CurTime;
        if (_mobState.IsDead(ent) || now < ent.Comp.ImmobilizedUntil)
            return;

        if (!IsSmashableTree(ent, args.OtherEntity))
            return;

        if (now < ent.Comp.PounceUntil)
        {
            TrySmashTree(ent, args.OtherEntity);
            return;
        }

        if (ent.Comp.BlockedByTree != args.OtherEntity)
        {
            ent.Comp.BlockedByTree = args.OtherEntity;
            ent.Comp.BlockedByTreeAt = now;
        }
    }

    public void UpdateBlockedTrees(Entity<ADTWendigoComponent> ent, TimeSpan now)
    {
        if (_mobState.IsDead(ent) || now < ent.Comp.ImmobilizedUntil || now < ent.Comp.NextTreeSmashAt)
            return;

        var origin = _transform.GetMapCoordinates(ent);
        if (origin.MapId == MapId.Nullspace)
            return;

        if (!TryGetMoveDirection(ent, origin, out var wishDir))
        {
            ent.Comp.BlockedByTree = null;
            return;
        }

        EntityUid? blockingTree = null;
        var bestDistSq = float.MaxValue;

        _treeLookup.Clear();
        _lookup.GetEntitiesInRange(origin, ent.Comp.TreeSmashRange, _treeLookup);
        foreach (var candidate in _treeLookup)
        {
            if (!_tag.HasTag(candidate.Owner, ent.Comp.TreeTag))
                continue;

            var treeCoords = _transform.GetMapCoordinates(candidate.Owner);
            if (treeCoords.MapId != origin.MapId)
                continue;

            var diff = treeCoords.Position - origin.Position;
            var distSq = diff.LengthSquared();
            if (distSq < 0.0001f)
            {
                blockingTree = candidate.Owner;
                break;
            }

            var dirToTree = diff / MathF.Sqrt(distSq);
            if (Vector2.Dot(wishDir, dirToTree) <= 0.15f)
                continue;

            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                blockingTree = candidate.Owner;
            }
        }

        if (blockingTree is not { } tree)
        {
            ent.Comp.BlockedByTree = null;
            return;
        }

        if (ent.Comp.BlockedByTree != tree)
        {
            ent.Comp.BlockedByTree = tree;
            ent.Comp.BlockedByTreeAt = now;
            return;
        }

        if (now - ent.Comp.BlockedByTreeAt < ent.Comp.TreeSmashDelay)
            return;

        TrySmashTree(ent, tree);
        ent.Comp.BlockedByTree = null;
        ent.Comp.NextTreeSmashAt = now + ent.Comp.TreeSmashCooldown;
    }

    private bool TryGetMoveDirection(Entity<ADTWendigoComponent> ent, MapCoordinates origin, out Vector2 wishDir)
    {
        if (TryComp<InputMoverComponent>(ent, out var mover))
        {
            if (_timing.CurTick <= mover.LastInputTick && mover.CurTickSprintMovement.LengthSquared() > 0.01f)
            {
                wishDir = Vector2.Normalize(mover.CurTickSprintMovement);
                return true;
            }

            if ((mover.HeldMoveButtons & MoveButtons.AnyDirection) != MoveButtons.None)
            {
                var (walkDir, sprintDir) = _mover.GetVelocityInput(mover);
                var input = walkDir + sprintDir;
                if (input.LengthSquared() > 0.01f)
                {
                    wishDir = Vector2.Normalize(mover.RelativeRotation.RotateVec(input));
                    return true;
                }
            }
        }

        if (!HasComp<ActorComponent>(ent) &&
            HasComp<HTNComponent>(ent) &&
            TryComp<NPCSteeringComponent>(ent, out var steering) &&
            steering.Coordinates.IsValid(EntityManager))
        {
            var dest = _transform.ToMapCoordinates(steering.Coordinates);
            if (dest.MapId == origin.MapId)
            {
                var diff = dest.Position - origin.Position;
                if (diff.LengthSquared() > 0.01f)
                {
                    wishDir = Vector2.Normalize(diff);
                    return true;
                }
            }
        }

        wishDir = Vector2.Zero;
        return false;
    }

    public void TrySmashTree(Entity<ADTWendigoComponent> ent, EntityUid tree)
    {
        if (!IsSmashableTree(ent, tree))
            return;

        if (TryComp<MeleeWeaponComponent>(ent, out var melee))
        {
            var xform = Transform(ent);
            var treeCoords = _transform.GetMapCoordinates(tree);
            if (treeCoords.MapId == _transform.GetMapCoordinates(ent).MapId)
            {
                var localPos = Vector2.Transform(treeCoords.Position, _transform.GetInvWorldMatrix(xform));
                if (localPos.LengthSquared() > 0f)
                {
                    localPos = xform.LocalRotation.RotateVec(localPos);
                    _melee.DoLunge(ent, ent, melee.Angle, localPos, melee.Animation, false);
                }
            }

            _audio.PlayPvs(melee.HitSound, tree);
        }

        _damageable.TryChangeDamage(tree, ent.Comp.TreeSmashDamage, origin: ent.Owner);
    }
}
