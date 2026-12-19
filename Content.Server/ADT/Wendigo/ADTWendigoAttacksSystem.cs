using System.Numerics;
using Content.Server.ADT.Salvage.Systems;
using Content.Shared.ADT.Explosion;
using Content.Shared.ADT.Salvage.Components;
using Content.Shared.ADT.Wendigo;
using Content.Shared.Body.Systems;
using Content.Shared.Damage.Systems;
using Content.Shared.Jittering;
using Content.Shared.Light;
using Content.Shared.Light.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Physics;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Spawners;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Wendigo;

public sealed partial class ADTWendigoAttacksSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ADTWendigoSystem _wendigo = default!;
    [Dependency] private BloodstreamSystem _blood = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private MegafaunaSystem _megafauna = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MovementSpeedModifierSystem _speed = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedJitteringSystem _jitter = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StatusEffectsSystem _status = default!;
    [Dependency] private ThrowingSystem _throwing = default!;

    private readonly HashSet<Entity<MobStateComponent>> _hitMobs = new();
    private readonly HashSet<EntityUid> _pounceHit = new();
    private readonly List<MapCoordinates> _candidates = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTWendigoComponent, ADTMegafaunaOpenFireEvent>(OnOpenFire);
        SubscribeLocalEvent<ADTWendigoComponent, ADTWendigoWhiteoutStalkActionEvent>(OnStalkAction);
        SubscribeLocalEvent<ADTWendigoComponent, ADTWendigoPounceActionEvent>(OnPounceAction);
        SubscribeLocalEvent<ADTWendigoComponent, ADTWendigoFrostRuptureActionEvent>(OnFrostRuptureAction);
        SubscribeLocalEvent<ADTWendigoComponent, ADTWendigoHowlActionEvent>(OnHowlAction);
        SubscribeLocalEvent<ADTWendigoComponent, ADTWendigoFeastActionEvent>(OnFeastAction);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<ADTWendigoComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.StalkUntil > TimeSpan.Zero && now >= comp.StalkUntil)
                _wendigo.EndStalk((uid, comp));

            if (comp.BloodFrenzyUntil > TimeSpan.Zero && now >= comp.BloodFrenzyUntil)
            {
                comp.BloodFrenzyUntil = TimeSpan.Zero;
                _wendigo.RefreshVisuals((uid, comp));
                _speed.RefreshMovementSpeedModifiers(uid);
            }

            if (comp.PounceUntil > TimeSpan.Zero)
            {
                if (now >= comp.PounceUntil || _mobState.IsDead(uid))
                {
                    comp.PounceUntil = TimeSpan.Zero;
                }
                else
                {
                    CheckPounceImpact((uid, comp));
                }
            }

            if (comp.PendingStomp)
            {
                comp.PendingStomp = false;
                if (!_mobState.IsDead(uid))
                    Stomp((uid, comp));
            }

            _wendigo.UpdateBlockedTrees((uid, comp), now);
        }
    }

    private void OnStalkAction(Entity<ADTWendigoComponent> ent, ref ADTWendigoWhiteoutStalkActionEvent args)
    {
        if (args.Handled || _mobState.IsDead(ent))
            return;

        args.Handled = true;
        ExecuteStalk(ent, null);
    }

    private void OnPounceAction(Entity<ADTWendigoComponent> ent, ref ADTWendigoPounceActionEvent args)
    {
        if (args.Handled || _mobState.IsDead(ent))
            return;

        var dest = _transform.ToMapCoordinates(args.Target);
        if (!TryPounce(ent, dest))
            return;

        args.Handled = true;
    }

    private void OnFrostRuptureAction(Entity<ADTWendigoComponent> ent, ref ADTWendigoFrostRuptureActionEvent args)
    {
        if (args.Handled || _mobState.IsDead(ent))
            return;

        var target = _transform.ToMapCoordinates(args.Target);
        if (target.MapId == MapId.Nullspace)
            return;

        args.Handled = true;
        _wendigo.UpdateEnraged(ent);
        var count = ent.Comp.Enraged ? ent.Comp.FrostEnragedTrapCount : ent.Comp.FrostTrapCount;
        SpawnFrostRuptures(ent, target, count);
    }

    private void OnHowlAction(Entity<ADTWendigoComponent> ent, ref ADTWendigoHowlActionEvent args)
    {
        if (args.Handled || _mobState.IsDead(ent))
            return;

        args.Handled = true;
        ExecuteHowl(ent);
    }

    private void OnFeastAction(Entity<ADTWendigoComponent> ent, ref ADTWendigoFeastActionEvent args)
    {
        if (args.Handled || _mobState.IsDead(ent))
            return;

        if (!TryFeast(ent, args.Target))
            return;

        args.Handled = true;
    }

    private void OnOpenFire(Entity<ADTWendigoComponent> ent, ref ADTMegafaunaOpenFireEvent args)
    {
        if (!TryComp<ADTMegafaunaAIComponent>(ent, out var ai) || _mobState.IsDead(args.Target))
            return;

        _wendigo.UpdateEnraged(ent);
        var now = _timing.CurTime;
        var origin = _transform.GetMapCoordinates(ent);
        var targetCoords = _transform.GetMapCoordinates(args.Target);

        if (origin.MapId == MapId.Nullspace || origin.MapId != targetCoords.MapId)
            return;

        _megafauna.SetRangedCooldown((ent.Owner, ai), ent.Comp.OpenFireCooldown);
        var distance = (targetCoords.Position - origin.Position).Length();

        if (distance <= ent.Comp.FeastRange && now >= ent.Comp.NextFeastAt && TryFeast(ent, args.Target))
        {
            ent.Comp.NextFeastAt = now + ent.Comp.FeastCooldown;
            return;
        }

        if (now >= ent.Comp.NextHowlAt)
        {
            ent.Comp.NextHowlAt = now + ent.Comp.HowlCooldown;
            ExecuteHowl(ent);
            return;
        }

        if (now >= ent.Comp.NextStalkAt && (distance >= ent.Comp.PounceMinRange || ent.Comp.Enraged))
        {
            ent.Comp.NextStalkAt = now + ent.Comp.StalkCooldown;
            ExecuteStalk(ent, args.Target);
            return;
        }

        if (now >= ent.Comp.NextFrostAt)
        {
            ent.Comp.NextFrostAt = now + ent.Comp.FrostRuptureCooldown;
            var count = ent.Comp.Enraged ? ent.Comp.FrostEnragedTrapCount : ent.Comp.FrostTrapCount;
            SpawnFrostRuptures(ent, targetCoords, count);
            return;
        }

        if (now >= ent.Comp.NextPounceAt && distance >= ent.Comp.PounceMinRange && distance <= ent.Comp.PounceRange)
        {
            if (TryPounce(ent, targetCoords))
                ent.Comp.NextPounceAt = now + ent.Comp.PounceCooldown;
        }
    }

    public void Stomp(Entity<ADTWendigoComponent> ent)
    {
        var origin = _transform.GetMapCoordinates(ent);
        if (origin.MapId == MapId.Nullspace)
            return;

        _audio.PlayPvs(ent.Comp.SlamSound, _transform.ToCoordinates(origin));

        foreach (var tile in ADTMegafaunaGeometry.RingTiles(origin, ent.Comp.StompRange))
        {
            Spawn(ent.Comp.SlamSmokeProto, tile);
        }

        _hitMobs.Clear();
        _lookup.GetEntitiesInRange(origin, ent.Comp.StompRange * MathF.Sqrt(2f) + 0.5f, _hitMobs);

        foreach (var mob in _hitMobs)
        {
            if (mob.Owner == ent.Owner || HasComp<MegafaunaComponent>(mob.Owner) || _mobState.IsDead(mob.Owner))
                continue;

            var mobCoords = _transform.GetMapCoordinates(mob.Owner);
            if (ADTMegafaunaGeometry.ChebyshevDistance(origin, mobCoords) > ent.Comp.StompRange + 0.5f)
                continue;

            var dir = mobCoords.Position - origin.Position;
            dir = dir.LengthSquared() < 0.001f ? _random.NextAngle().ToVec() : Vector2.Normalize(dir);

            _damageable.TryChangeDamage(mob.Owner, ent.Comp.StompDamage, origin: ent.Owner);
            _throwing.TryThrow(mob.Owner, dir * ent.Comp.StompThrowDistance, ent.Comp.StompThrowSpeed, ent.Owner);

            if (TryComp<ActorComponent>(mob.Owner, out var actor))
            {
                RaiseNetworkEvent(
                    new ADTScreenShakeEvent(mobCoords, ent.Comp.SlamShakeRange, ent.Comp.SlamShakeDuration, ent.Comp.SlamShakeStrength),
                    actor.PlayerSession);
            }
        }
    }

    private void ExecuteStalk(Entity<ADTWendigoComponent> ent, EntityUid? ambushTarget)
    {
        var origin = _transform.GetMapCoordinates(ent);
        if (origin.MapId == MapId.Nullspace)
            return;

        SpawnBlizzardBurst(ent, origin);
        _audio.PlayPvs(ent.Comp.StalkSound, ent);
        _wendigo.StartStalk(ent);
        var stalkSequence = ent.Comp.StalkSequence;

        if (ambushTarget == null)
            return;

        var target = ambushTarget.Value;
        var targetCoords = _transform.GetMapCoordinates(target);
        if (targetCoords.MapId == origin.MapId)
            TryRepositionInArena(ent, targetCoords);

        _megafauna.Schedule(ent, ent.Comp.StalkAmbushDelay, () =>
        {
            if (_mobState.IsDead(ent) ||
                ent.Comp.StalkUntil <= TimeSpan.Zero ||
                ent.Comp.StalkSequence != stalkSequence ||
                TerminatingOrDeleted(target) ||
                _mobState.IsDead(target))
                return;

            TryPounce(ent, _transform.GetMapCoordinates(target));
        });
    }

    private void TryRepositionInArena(Entity<ADTWendigoComponent> ent, MapCoordinates focus)
    {
        _candidates.Clear();
        foreach (var tile in ADTMegafaunaGeometry.RingTiles(focus, ent.Comp.StalkRepositionRadius))
        {
            if (IsInsideArena(ent, tile) && IsSpotClear(ent, tile))
                _candidates.Add(tile);
        }

        if (_candidates.Count == 0)
            return;

        var dest = _random.Pick(_candidates);
        _transform.SetMapCoordinates(ent.Owner, dest);
        SpawnBlizzardBurst(ent, dest);
    }

    private bool IsSpotClear(Entity<ADTWendigoComponent> ent, MapCoordinates spot)
    {
        foreach (var entity in _lookup.GetEntitiesInRange<PhysicsComponent>(spot, 0.45f))
        {
            if (entity.Owner == ent.Owner || !entity.Comp.CanCollide || entity.Comp.BodyType != BodyType.Static)
                continue;

            if ((entity.Comp.CollisionLayer & (int) CollisionGroup.Impassable) != 0)
                return false;
        }

        return true;
    }

    private void SpawnBlizzardBurst(Entity<ADTWendigoComponent> ent, MapCoordinates center)
    {
        for (var i = 0; i < ent.Comp.StalkSnowBurstCount; i++)
        {
            var offset = _random.NextAngle().ToVec() * _random.NextFloat(0f, ent.Comp.StalkSnowSpread);
            Spawn(ent.Comp.BlizzardBurstProto, new MapCoordinates(center.Position + offset, center.MapId));
        }
    }

    private bool TryPounce(Entity<ADTWendigoComponent> ent, MapCoordinates target)
    {
        var origin = _transform.GetMapCoordinates(ent);
        if (origin.MapId == MapId.Nullspace || origin.MapId != target.MapId)
            return false;

        var diff = target.Position - origin.Position;
        var dist = diff.Length();
        if (dist < 0.2f)
            return false;

        var dir = diff / dist;
        var dashDist = MathF.Min(dist, ent.Comp.PounceRange);

        var ray = new CollisionRay(origin.Position, dir, (int) CollisionGroup.Impassable);
        foreach (var hit in _physics.IntersectRay(origin.MapId, ray, dashDist, ent.Owner, false))
        {
            if (_wendigo.IsSmashableTree(ent, hit.HitEntity))
                continue;

            dashDist = MathF.Min(dashDist, hit.Distance - 0.6f);
        }

        if (dashDist < 0.5f)
            return false;

        if (!_throwing.TryThrow(ent.Owner, dir * dashDist, ent.Comp.PounceSpeed, animated: false, playSound: false, doSpin: false, compensateFriction: true))
            return false;

        _wendigo.EndStalk(ent);
        _pounceHit.Clear();
        ent.Comp.PounceUntil = _timing.CurTime + ent.Comp.PounceMaxDuration;

        _audio.PlayPvs(ent.Comp.PounceSound, ent);
        return true;
    }

    private void CheckPounceImpact(Entity<ADTWendigoComponent> ent)
    {
        var origin = _transform.GetMapCoordinates(ent);
        if (origin.MapId == MapId.Nullspace)
            return;

        _hitMobs.Clear();
        _lookup.GetEntitiesInRange(origin, ent.Comp.PounceCollisionRadius, _hitMobs);

        var impacted = false;
        foreach (var mob in _hitMobs)
        {
            if (mob.Owner == ent.Owner || HasComp<MegafaunaComponent>(mob.Owner) || _mobState.IsDead(mob.Owner))
                continue;

            if (!_pounceHit.Add(mob.Owner))
                continue;

            impacted = true;
            _damageable.TryChangeDamage(mob.Owner, ent.Comp.PounceDamage, origin: ent.Owner);
            _blood.TryModifyBleedAmount(mob.Owner, ent.Comp.PounceBleed);
            _stun.TryKnockdown(mob.Owner, ent.Comp.PounceKnockdown, autoStand: true);

            if (TryComp<TransformComponent>(mob.Owner, out var mobXform))
                Spawn(ent.Comp.ClawSlashProto, mobXform.Coordinates);
        }

        if (!impacted)
            return;

        ent.Comp.PounceUntil = TimeSpan.Zero;
        _wendigo.ActivateBloodFrenzy(ent);

        if (ent.Comp.Enraged)
            SpawnFrostRuptures(ent, origin, ent.Comp.EnragedPounceFrostCount);
    }

    private void SpawnFrostRuptures(Entity<ADTWendigoComponent> ent, MapCoordinates center, int count)
    {
        if (center.MapId == MapId.Nullspace)
            return;

        _candidates.Clear();
        foreach (var tile in ADTMegafaunaGeometry.RangeTiles(center, (int) MathF.Ceiling(ent.Comp.FrostSpreadRadius)))
        {
            if ((tile.Position - center.Position).Length() > ent.Comp.FrostSpreadRadius)
                continue;

            if (!IsInsideArena(ent, tile))
                continue;

            _candidates.Add(tile);
        }

        if (_candidates.Count == 0)
            return;

        _audio.PlayPvs(ent.Comp.FrostCrackSound, _transform.ToCoordinates(center));

        var chosen = new List<MapCoordinates>();
        for (var i = 0; i < count && _candidates.Count > 0; i++)
        {
            var idx = _random.Next(_candidates.Count);
            var spot = _candidates[idx];
            _candidates.RemoveAt(idx);
            chosen.Add(spot);

            var telegraph = Spawn(ent.Comp.FrostTelegraphProto, spot);
            if (TryComp<TimedDespawnComponent>(telegraph, out var despawn))
                despawn.Lifetime = (float) ent.Comp.FrostTelegraphDelay.TotalSeconds;
        }

        _megafauna.Schedule(ent, ent.Comp.FrostTelegraphDelay, () =>
        {
            if (_mobState.IsDead(ent))
                return;

            foreach (var spot in chosen)
            {
                var trap = Spawn(ent.Comp.FrostTrapProto, spot);
                if (TryComp<TimedDespawnComponent>(trap, out var despawn))
                    despawn.Lifetime = (float) ent.Comp.FrostTrapLifetime.TotalSeconds;
            }
        });
    }

    private void ExecuteHowl(Entity<ADTWendigoComponent> ent)
    {
        _wendigo.EndStalk(ent);
        _wendigo.Immobilize(ent, ent.Comp.HowlWindupDuration);

        _megafauna.Say(ent, ent.Comp.HowlSpeech, force: true);
        _audio.PlayPvs(ent.Comp.StalkSound, ent);

        _megafauna.Schedule(ent, ent.Comp.HowlWindupDuration, () =>
        {
            if (_mobState.IsDead(ent))
                return;

            var origin = _transform.GetMapCoordinates(ent);
            if (origin.MapId == MapId.Nullspace)
                return;

            _audio.PlayPvs(ent.Comp.HowlSound, ent);
            _megafauna.FlashAndShakeScreens(ent, ent.Comp.HowlEffectRange, ent.Comp.HowlFlashColor, ent.Comp.HowlFlashDuration, 0f);
            RaiseNetworkEvent(new ADTScreenShakeEvent(origin, ent.Comp.HowlEffectRange, ent.Comp.HowlShakeDuration, ent.Comp.HowlShakeStrength));

            foreach (var light in _lookup.GetEntitiesInRange<PoweredLightComponent>(origin, ent.Comp.HowlRange))
            {
                var stopTime = _timing.CurTime + TimeSpan.FromSeconds(_random.NextFloat(ent.Comp.HowlLightFlickerMin, ent.Comp.HowlLightFlickerMax));
                if (!TryComp<BlinkingPoweredLightComponent>(light, out var blink))
                {
                    blink = AddComp<BlinkingPoweredLightComponent>(light);
                    blink.StopBlinkingTime = stopTime;
                    Dirty(light, blink);
                    _appearance.SetData(light, PoweredLightVisuals.Blinking, true);
                    continue;
                }

                if (blink.StopBlinkingTime is { } existing && existing < stopTime)
                {
                    blink.StopBlinkingTime = stopTime;
                    Dirty(light, blink);
                }
            }

            _hitMobs.Clear();
            _lookup.GetEntitiesInRange(origin, ent.Comp.HowlRange, _hitMobs);

            foreach (var mob in _hitMobs)
            {
                if (mob.Owner == ent.Owner || HasComp<MegafaunaComponent>(mob.Owner) || _mobState.IsDead(mob.Owner))
                    continue;

                _status.TryUpdateStatusEffectDuration(mob.Owner, ent.Comp.FrostbiteEffect, ent.Comp.HowlFrostDuration);
                _jitter.DoJitter(mob.Owner, ent.Comp.HowlJitterDuration, true, ent.Comp.HowlJitterAmplitude, ent.Comp.HowlJitterFrequency);
            }
        });
    }

    private bool TryFeast(Entity<ADTWendigoComponent> ent, EntityUid target)
    {
        if (target == ent.Owner || TerminatingOrDeleted(target) || !HasComp<MobStateComponent>(target))
            return false;

        var origin = _transform.GetMapCoordinates(ent);
        var targetCoords = _transform.GetMapCoordinates(target);
        if (origin.MapId == MapId.Nullspace || origin.MapId != targetCoords.MapId)
            return false;

        var diff = targetCoords.Position - origin.Position;
        var dist = diff.Length();
        if (dist > ent.Comp.FeastRange * 1.4f)
            return false;

        if (dist > 0.05f)
        {
            var ray = new CollisionRay(origin.Position, diff / dist, (int) CollisionGroup.Impassable);
            foreach (var hit in _physics.IntersectRay(origin.MapId, ray, dist, ent.Owner, false))
            {
                if (hit.HitEntity != target)
                    return false;
            }
        }

        _wendigo.EndStalk(ent);
        _audio.PlayPvs(ent.Comp.FeastSound, ent);
        _damageable.TryChangeDamage(target, ent.Comp.FeastDamage, origin: ent.Owner);
        _blood.TryModifyBleedAmount(target, ent.Comp.FeastBleed);
        _damageable.TryChangeDamage(ent.Owner, ent.Comp.FeastHeal, true);

        if (TryComp<TransformComponent>(target, out var xform))
        {
            Spawn(ent.Comp.ClawSlashProto, xform.Coordinates);
            Spawn(ent.Comp.BloodPuddleProto, xform.Coordinates);
        }

        _wendigo.ActivateBloodFrenzy(ent);
        return true;
    }

    private bool IsInsideArena(Entity<ADTWendigoComponent> ent, MapCoordinates destination)
    {
        if (destination.MapId == MapId.Nullspace)
            return false;

        if (ent.Comp.StartingCoords is not { } home || home.MapId != destination.MapId)
            return false;

        var delta = destination.Position - home.Position;
        var dist = delta.Length();
        if (dist > ent.Comp.ArenaRadius)
            return false;

        if (dist > 0.05f)
        {
            var ray = new CollisionRay(home.Position, delta / dist, (int) CollisionGroup.Impassable);
            foreach (var _ in _physics.IntersectRay(home.MapId, ray, dist + 0.4f, ent.Owner, false))
            {
                return false;
            }
        }

        return true;
    }
}
