using System.Numerics;
using Content.Server.Projectiles;
using Content.Shared.ActionBlocker;
using Content.Shared.ADT.Heretic.Components.Moon;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Doors.Components;
using Content.Shared.Mindshield.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Events;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Projectiles;
using Content.Shared.Wall;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;

namespace Content.Server.ADT.Heretic.Systems.Moon;

public sealed partial class HereticMoonSystem
{
    [Dependency] private readonly ActionBlockerSystem _blocker = default!;
    [Dependency] private readonly PullingSystem _pulling = default!;
    [Dependency] private readonly SharedPhysicsSystem _physics = default!;

    private const string ProjectileFixture = "projectile";

    private readonly List<EntityUid> _released = new();

    private void InitializeParade()
    {
        SubscribeLocalEvent<MoonParadeStatusComponent, DamageChangedEvent>(OnParadeDamage);
        SubscribeLocalEvent<MoonParadeStatusComponent, UpdateCanMoveEvent>(OnParadeCanMove);
        SubscribeLocalEvent<MoonParadeStatusComponent, ComponentRemove>(OnParadeRemove);

        SubscribeLocalEvent<LunarParadeProjectileComponent, ProjectileHitEvent>(OnParadeHit);
        SubscribeLocalEvent<LunarParadeProjectileComponent, EntityTerminatingEvent>(OnParadeTerminating);
        SubscribeLocalEvent<LunarParadeProjectileComponent, StartCollideEvent>(OnParadeCollide, after: [typeof(ProjectileSystem)]);
        SubscribeLocalEvent<LunarParadeProjectileComponent, PreventCollideEvent>(OnParadePreventCollide);
    }

    private void OnParadeDamage(Entity<MoonParadeStatusComponent> ent, ref DamageChangedEvent args)
    {
        OnReleaseDamage(ent, ref args);
    }

    private void OnParadeCanMove(Entity<MoonParadeStatusComponent> ent, ref UpdateCanMoveEvent args)
    {
        args.Cancel();
    }

    private void OnParadeRemove(Entity<MoonParadeStatusComponent> ent, ref ComponentRemove args)
    {
        if (TerminatingOrDeleted(ent))
            return;

        if (TryComp<PullableComponent>(ent, out var pullable))
            _pulling.TryStopPull(ent, pullable);

        _blocker.UpdateCanMove(ent);
    }

    private bool IsParadeObstacle(EntityUid uid)
    {
        return HasComp<WallComponent>(uid) || TryComp<DoorComponent>(uid, out var door) && door.State != DoorState.Open;
    }

    private void OnParadePreventCollide(Entity<LunarParadeProjectileComponent> ent, ref PreventCollideEvent args)
    {
        var other = args.OtherEntity;
        if (IsParadeObstacle(other) || HasComp<MobStateComponent>(other) && !_mobState.IsDead(other))
            return;

        args.Cancelled = true;
    }

    private void OnParadeHit(Entity<LunarParadeProjectileComponent> ent, ref ProjectileHitEvent args)
    {
        KeepProjectileAlive(ent);

        var target = args.Target;
        if (target == args.Shooter ||
            !HasComp<MobStateComponent>(target) ||
            _mobState.IsDead(target) ||
            IsHereticOrLunatic(target) ||
            HasComp<MindShieldComponent>(target) ||
            !ent.Comp.Hit.Add(target))
            return;

        Status.TryAddStatusEffectDuration(target, ent.Comp.Status, ent.Comp.StatusTime);

        var parade = EnsureComp<MoonParadeStatusComponent>(target);
        parade.Parade = ent;

        _blocker.UpdateCanMove(target);
        CauseHallucinations(target, 1, 15f, false);
        AdjustSanity(target, -ent.Comp.SanityDamage);
    }

    private void KeepProjectileAlive(EntityUid uid)
    {
        if (!TryComp<ProjectileComponent>(uid, out var projectile))
            return;

        projectile.ProjectileSpent = false;
        Dirty(uid, projectile);
    }

    private void OnParadeTerminating(Entity<LunarParadeProjectileComponent> ent, ref EntityTerminatingEvent args)
    {
        foreach (var victim in ent.Comp.Hit)
        {
            if (TryComp<MoonParadeStatusComponent>(victim, out var parade) && parade.Parade == ent.Owner)
                Status.TryRemoveStatusEffect(victim, parade.Status);
        }
    }

    private void OnParadeCollide(Entity<LunarParadeProjectileComponent> ent, ref StartCollideEvent args)
    {
        if (args.OurFixtureId != ProjectileFixture)
            return;

        KeepProjectileAlive(ent);

        if (ent.Comp.Bounces >= ent.Comp.MaxBounces)
        {
            QueueDel(ent);
            return;
        }

        if (!args.OtherFixture.Hard || !IsParadeObstacle(args.OtherEntity))
            return;

        var velocity = args.OurBody.LinearVelocity;
        if (velocity == Vector2.Zero)
            return;

        var normal = args.WorldNormal;
        if (normal == Vector2.Zero)
            normal = GetFallbackNormal(ent, args.OtherEntity, velocity);

        var reflected = velocity - 2f * Vector2.Dot(velocity, normal) * normal;
        if (reflected.LengthSquared() < 0.01f)
            reflected = -velocity;

        _physics.SetLinearVelocity(ent, reflected, body: args.OurBody);
        _physics.SetAngularVelocity(ent, 0f, body: args.OurBody);
        Xform.SetWorldRotation(ent, reflected.ToWorldAngle());
        ent.Comp.Bounces++;
    }

    private Vector2 GetFallbackNormal(EntityUid projectile, EntityUid other, Vector2 velocity)
    {
        var diff = Xform.GetWorldPosition(projectile) - Xform.GetWorldPosition(other);
        if (MathF.Abs(diff.X) > MathF.Abs(diff.Y))
            return new Vector2(MathF.Sign(diff.X), 0);

        if (MathF.Abs(diff.Y) > 0.001f)
            return new Vector2(0, MathF.Sign(diff.Y));

        return -Vector2.Normalize(velocity);
    }

    private void UpdateParade()
    {
        _released.Clear();

        var query = EntityQueryEnumerator<MoonParadeStatusComponent, TransformComponent, PhysicsComponent>();
        while (query.MoveNext(out var uid, out var parade, out var xform, out var physics))
        {
            if (parade.Parade is not { } paradeEnt ||
                TerminatingOrDeleted(paradeEnt) ||
                !TryComp<LunarParadeProjectileComponent>(paradeEnt, out var projectile))
            {
                _released.Add(uid);
                continue;
            }

            var paradeXform = Transform(paradeEnt);
            if (xform.MapID != paradeXform.MapID)
                continue;

            var diff = Xform.GetWorldPosition(paradeXform) - Xform.GetWorldPosition(xform);
            var dist = diff.Length();
            if (dist > projectile.LeashDistance)
            {
                var speed = Math.Min(dist * projectile.PullSpeedPerTile, projectile.MaxPullSpeed);
                _physics.SetLinearVelocity(uid, diff / dist * speed, body: physics);
                continue;
            }

            var velocity = TryComp(paradeEnt, out PhysicsComponent? paradePhysics) ? paradePhysics.LinearVelocity : Vector2.Zero;
            _physics.SetLinearVelocity(uid, velocity, body: physics);
        }

        foreach (var uid in _released)
        {
            if (TryComp<MoonParadeStatusComponent>(uid, out var parade))
                Status.TryRemoveStatusEffect(uid, parade.Status);
        }
    }
}
