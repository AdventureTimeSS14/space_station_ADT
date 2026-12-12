using System.Linq;
using System.Numerics;
using Content.Shared.ADT.Heretic.Components;
using Content.Shared.ADT.Heretic.Systems;
using Content.Shared.Damage.Systems;
using Content.Shared.Heretic;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Projectiles;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Heretic.Systems;

public sealed class SandSlowtimeSystem : EntitySystem
{
    [Dependency] private readonly EntityLookupSystem _lookup = default!;
    [Dependency] private readonly SharedPhysicsSystem _physics = default!;
    [Dependency] private readonly SharedHereticSystem _heretic = default!;
    [Dependency] private readonly MovementSpeedModifierSystem _movement = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly IGameTiming _timing = default!;

    private static readonly TimeSpan MobSlowInterval = TimeSpan.FromSeconds(0.25);

    private readonly HashSet<EntityUid> _slowed = new();
    private readonly List<EntityUid> _stale = new();
    private readonly List<(EntityUid Uid, SandSlowtimeComponent Slowtime, Vector2 Position, MapId Map)> _auras = new();
    private TimeSpan _nextMobSlow;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SandSlowtimeAffectedComponent, RefreshMovementSpeedModifiersEvent>(OnAffectedRefresh);
        SubscribeLocalEvent<SandSlowtimeComponent, BeforeDamageChangedEvent>(OnBeforeDamage);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime >= _nextMobSlow)
        {
            _nextMobSlow = _timing.CurTime + MobSlowInterval;
            UpdateMobSlow();
        }

        _auras.Clear();
        var auraQuery = EntityQueryEnumerator<SandSlowtimeComponent, TransformComponent>();
        while (auraQuery.MoveNext(out var uid, out var slowtime, out var xform))
            _auras.Add((uid, slowtime, _transform.GetWorldPosition(xform), xform.MapID));

        if (_auras.Count == 0)
            return;

        var projectiles = EntityQueryEnumerator<ProjectileComponent, PhysicsComponent, TransformComponent>();
        while (projectiles.MoveNext(out var uid, out var projectile, out var physics, out var xform))
        {
            if (HasComp<SandSlowedComponent>(uid) || HasComp<ThrownItemComponent>(uid))
                continue;

            var shooter = projectile.Shooter;
            if (shooter is { } shooterUid && _heretic.TryGetHereticComponent(shooterUid, out _, out _))
                continue;

            var position = _transform.GetWorldPosition(xform);
            foreach (var aura in _auras)
            {
                if (aura.Map != xform.MapID || shooter == aura.Uid)
                    continue;

                if ((position - aura.Position).Length() > aura.Slowtime.Range)
                    continue;

                EnsureComp<SandSlowedComponent>(uid);
                _physics.SetLinearVelocity(uid, physics.LinearVelocity / aura.Slowtime.SlowFactor, body: physics);
                break;
            }
        }
    }

    private void OnAffectedRefresh(Entity<SandSlowtimeAffectedComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        args.ModifySpeed(ent.Comp.Multiplier);
    }

    private void OnBeforeDamage(Entity<SandSlowtimeComponent> ent, ref BeforeDamageChangedEvent args)
    {
        if (args.Cancelled || args.Origin is not { } origin || !HasComp<GunComponent>(origin))
            return;

        var keys = args.Damage.DamageDict.Keys.ToList();
        foreach (var type in keys)
            args.Damage.DamageDict[type] *= ent.Comp.HitscanDamageMultiplier;
    }

    private void UpdateMobSlow()
    {
        _slowed.Clear();

        var auras = EntityQueryEnumerator<SandSlowtimeComponent, TransformComponent>();
        while (auras.MoveNext(out var uid, out var slowtime, out var xform))
        {
            var origin = _transform.GetWorldPosition(xform);
            foreach (var mob in _lookup.GetEntitiesInRange<MovementSpeedModifierComponent>(xform.Coordinates, slowtime.Range, LookupFlags.Dynamic))
            {
                if (mob.Owner == uid || _heretic.TryGetHereticComponent(mob.Owner, out _, out _))
                    continue;

                var distance = (_transform.GetWorldPosition(mob.Owner) - origin).Length();
                var factor = GetMobSlowMultiplier(slowtime, distance);

                var affectedComp = EnsureComp<SandSlowtimeAffectedComponent>(mob.Owner);
                _slowed.Add(mob.Owner);

                if (MathHelper.CloseTo(affectedComp.Multiplier, factor))
                    continue;

                affectedComp.Multiplier = factor;
                _movement.RefreshMovementSpeedModifiers(mob.Owner);
            }
        }

        _stale.Clear();
        var affected = EntityQueryEnumerator<SandSlowtimeAffectedComponent>();
        while (affected.MoveNext(out var uid, out _))
        {
            if (!_slowed.Contains(uid))
                _stale.Add(uid);
        }

        foreach (var uid in _stale)
        {
            RemComp<SandSlowtimeAffectedComponent>(uid);
            _movement.RefreshMovementSpeedModifiers(uid);
        }
    }

    private static float GetMobSlowMultiplier(SandSlowtimeComponent slowtime, float distance)
    {
        var curve = slowtime.MobSlowCurve;
        if (curve.Count == 0)
            return 1f;

        if (distance <= curve[0].Distance)
            return curve[0].Multiplier;

        for (var i = 1; i < curve.Count; i++)
        {
            var next = curve[i];
            if (distance > next.Distance)
                continue;

            var prev = curve[i - 1];
            var span = next.Distance - prev.Distance;
            var t = span <= 0f ? 1f : (distance - prev.Distance) / span;
            return MathHelper.Lerp(prev.Multiplier, next.Multiplier, t);
        }

        return curve[^1].Multiplier;
    }
}
