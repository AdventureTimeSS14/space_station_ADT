using Content.Server.ADT.Salvage.Systems;
using Content.Shared.ADT.Wendigo;
using Content.Shared.Body.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stealth;
using Content.Shared.Stealth.Components;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Wendigo;

public sealed partial class ADTWendigoSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ADTMegafaunaChargeSystem _charge = default!;
    [Dependency] private ADTWendigoAttacksSystem _attacks = default!;
    [Dependency] private ADTWendigoPortalSystem _portals = default!;
    [Dependency] private MegafaunaSystem _megafauna = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MovementSpeedModifierSystem _speed = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStealthSystem _stealth = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StatusEffectsSystem _status = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTWendigoComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<ADTWendigoComponent, MoveEvent>(OnMove);
        SubscribeLocalEvent<ADTWendigoComponent, DamageChangedEvent>(OnDamageChanged);
        SubscribeLocalEvent<ADTWendigoComponent, MeleeHitEvent>(OnMeleeHit);
        SubscribeLocalEvent<ADTWendigoComponent, MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<ADTWendigoComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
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

        if (!HasComp<ActorComponent>(ent) && !_megafauna.TryGetTarget(ent, out _))
            return;

        _megafauna.Schedule(ent, TimeSpan.Zero, () => _attacks.Stomp(ent));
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

            Spawn(ent.Comp.ClawSlashProto, Transform(target).Coordinates);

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
        var now = _timing.CurTime;
        var active = now < ent.Comp.BloodFrenzyUntil;
        ent.Comp.BloodFrenzyUntil = now + ent.Comp.BloodFrenzyDuration;

        if (active)
            return;

        RefreshVisuals(ent);
        _speed.RefreshMovementSpeedModifiers(ent.Owner);
        _megafauna.ScheduleAt(ent, ent.Comp.BloodFrenzyUntil, () => TryEndBloodFrenzy(ent));
    }

    private void TryEndBloodFrenzy(Entity<ADTWendigoComponent> ent)
    {
        if (_timing.CurTime < ent.Comp.BloodFrenzyUntil)
        {
            _megafauna.ScheduleAt(ent, ent.Comp.BloodFrenzyUntil, () => TryEndBloodFrenzy(ent));
            return;
        }

        RefreshVisuals(ent);
        _speed.RefreshMovementSpeedModifiers(ent.Owner);
    }

    public void StartStalk(Entity<ADTWendigoComponent> ent)
    {
        var sequence = ++ent.Comp.StalkSequence;
        ent.Comp.StalkUntil = _timing.CurTime + ent.Comp.StalkDuration;

        var stealth = EnsureComp<StealthComponent>(ent);
        stealth.EnabledOnDeath = false;
        stealth.ExamineThreshold = 1f;
        _stealth.SetEnabled(ent, true, stealth);
        _stealth.SetVisibility(ent, ent.Comp.StalkVisibility, stealth);
        _speed.RefreshMovementSpeedModifiers(ent.Owner);

        _megafauna.ScheduleAt(ent, ent.Comp.StalkUntil, () =>
        {
            if (ent.Comp.StalkSequence == sequence)
                EndStalk(ent);
        });
    }

    public void EndStalk(Entity<ADTWendigoComponent> ent)
    {
        if (ent.Comp.StalkUntil == TimeSpan.Zero)
            return;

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
            UpdateEnraged(ent);
            return;
        }

        if (args.NewMobState != MobState.Dead)
            return;

        ent.Comp.ImmobilizedUntil = TimeSpan.Zero;
        ent.Comp.BloodFrenzyUntil = TimeSpan.Zero;
        EndStalk(ent);
        RefreshVisuals(ent);
        _speed.RefreshMovementSpeedModifiers(ent.Owner);

        var coords = _transform.GetMoverCoordinates(ent);
        _megafauna.ClearSchedule(ent);
        _charge.CancelCharges(ent);
        _popup.PopupCoordinates(Loc.GetString("adt-wendigo-death", ("wendigo", ent.Owner)), coords, PopupType.LargeCaution);
        _audio.PlayPvs(ent.Comp.DeathSound, coords);
        _portals.SpawnExitPortal(ent.Comp.ExitPortalProto, ent.Comp.StartingCoords ?? _transform.GetMapCoordinates(ent));
    }
}
