using System.Linq;
using Content.Shared.ADT.Heretic.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Projectiles;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Maths;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;

namespace Content.Server.ADT.Heretic.Systems;

public sealed partial class SandSystem
{
    [Dependency] private readonly SharedPhysicsSystem _physics = default!;
    [Dependency] private readonly MovementSpeedModifierSystem _movement = default!;

    private readonly HashSet<Entity<MovementSpeedModifierComponent>> _slowCandidates = new();
    private readonly List<EntityUid> _stale = new();

    private void InitializeSlowtime()
    {
        SubscribeLocalEvent<SandSlowtimeComponent, BeforeDamageChangedEvent>(OnSlowtimeBeforeDamage);
        SubscribeLocalEvent<SandSlowtimeComponent, ComponentShutdown>(OnSlowtimeShutdown);
    }

    private void UpdateSlowtime()
    {
        var now = Timing.CurTime;
        var auras = EntityQueryEnumerator<SandSlowtimeComponent, TransformComponent>();
        while (auras.MoveNext(out var uid, out var aura, out var xform))
        {
            SlowProjectiles((uid, aura), xform);

            if (now < aura.NextMobSlow)
                continue;

            aura.NextMobSlow = now + aura.MobSlowInterval;
            SlowMobs((uid, aura), xform);
        }
    }

    private void SlowProjectiles(Entity<SandSlowtimeComponent> aura, TransformComponent xform)
    {
        var origin = Xform.GetWorldPosition(xform);
        var projectiles = EntityQueryEnumerator<ProjectileComponent, PhysicsComponent, TransformComponent>();
        while (projectiles.MoveNext(out var uid, out var projectile, out var physics, out var projXform))
        {
            if (projXform.MapID != xform.MapID ||
                projectile.Shooter == aura.Owner ||
                aura.Comp.SlowedProjectiles.Contains(uid) ||
                HasComp<ThrownItemComponent>(uid))
                continue;

            if ((Xform.GetWorldPosition(projXform) - origin).Length() > aura.Comp.Range)
                continue;

            if (projectile.Shooter is { } shooter && Heretic.TryGetHereticComponent(shooter, out _, out _))
                continue;

            aura.Comp.SlowedProjectiles.Add(uid);
            _physics.SetLinearVelocity(uid, physics.LinearVelocity / aura.Comp.SlowFactor, body: physics);
        }
    }

    private void SlowMobs(Entity<SandSlowtimeComponent> aura, TransformComponent xform)
    {
        aura.Comp.SlowedProjectiles.RemoveWhere(uid => TerminatingOrDeleted(uid));

        var origin = Xform.GetWorldPosition(xform);
        _slowCandidates.Clear();
        _lookup.GetEntitiesInRange(xform.Coordinates, aura.Comp.Range, _slowCandidates, LookupFlags.Dynamic);

        _stale.Clear();
        _stale.AddRange(aura.Comp.Slowed);

        foreach (var mob in _slowCandidates)
        {
            if (mob.Owner == aura.Owner || Heretic.TryGetHereticComponent(mob.Owner, out _, out _))
                continue;

            _stale.Remove(mob.Owner);
            aura.Comp.Slowed.Add(mob.Owner);

            var factor = GetMobSlowMultiplier(aura.Comp, (Xform.GetWorldPosition(mob.Owner) - origin).Length());
            var affected = EnsureComp<SandSlowtimeAffectedComponent>(mob.Owner);
            if (MathHelper.CloseTo(affected.Multiplier, factor))
                continue;

            affected.Multiplier = factor;
            Dirty(mob.Owner, affected);
            _movement.RefreshMovementSpeedModifiers(mob.Owner);
        }

        foreach (var uid in _stale)
        {
            ReleaseSlowed(aura.Comp, uid);
        }
    }

    private void ReleaseSlowed(SandSlowtimeComponent aura, EntityUid uid)
    {
        aura.Slowed.Remove(uid);

        if (TerminatingOrDeleted(uid) || !RemComp<SandSlowtimeAffectedComponent>(uid))
            return;

        _movement.RefreshMovementSpeedModifiers(uid);
    }

    private void OnSlowtimeShutdown(Entity<SandSlowtimeComponent> ent, ref ComponentShutdown args)
    {
        foreach (var uid in ent.Comp.Slowed)
        {
            if (!TerminatingOrDeleted(uid) && RemComp<SandSlowtimeAffectedComponent>(uid))
                _movement.RefreshMovementSpeedModifiers(uid);
        }

        ent.Comp.Slowed.Clear();
    }

    private void OnSlowtimeBeforeDamage(Entity<SandSlowtimeComponent> ent, ref BeforeDamageChangedEvent args)
    {
        if (args.Cancelled || args.Origin is not { } origin || !HasComp<GunComponent>(origin))
            return;

        foreach (var type in args.Damage.DamageDict.Keys.ToList())
        {
            args.Damage.DamageDict[type] *= ent.Comp.GunDamageMultiplier;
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
