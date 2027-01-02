using System.Numerics;
using Content.Shared.ADT.Weapons.Ranged.Prediction;
using Content.Shared.Projectiles;
using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Timing;
using PhysicsTransform = Robust.Shared.Physics.Transform;

namespace Content.Server.ADT.Weapons.Ranged.Prediction;

public sealed partial class ADTGunLagCompensationSystem
{
    private const float MinSweepLength = 0.001f;
    private const float MaxSweepLength = 10f;
    private const float MinVelocity = 0.1f;
    private const float SameDirection = 0.99f;

    private readonly List<EntityUid> _placed = new();

    private EntityUid _sweptProjectile;
    private HashSet<EntityUid> _sweptHits = new();
    private GameTick _substepTick;
    private float _substepTime;
    private bool _checkingCollision;

    private void InitializeProjectiles()
    {
        SubscribeLocalEvent<PhysicsUpdateBeforeSolveEvent>(OnBeforeSolve);
        SubscribeLocalEvent<PhysicsUpdateAfterSolveEvent>(OnAfterSolve);
        SubscribeLocalEvent<ADTCompensatedProjectileComponent, PreventCollideEvent>(OnPreventCollide);
        SubscribeLocalEvent<ADTCompensatedProjectileComponent, StartCollideEvent>(OnStartCollide);
    }

    private void StartCompensation(Entity<ProjectileComponent> projectile, int lag)
    {
        if (!TryComp<FixturesComponent>(projectile, out var fixtures)
            || !fixtures.Fixtures.TryGetValue(SharedProjectileSystem.ProjectileFixture, out var fixture))
        {
            return;
        }

        RemComp<ADTCompensatedProjectileComponent>(projectile);

        var origin = projectile.Comp.Shooter is { } shooter
            ? Transform(shooter).Coordinates
            : Transform(projectile).Coordinates;

        var comp = AddComp<ADTCompensatedProjectileComponent>(projectile);
        comp.Fixture = fixture;
        comp.Shooter = projectile.Comp.Shooter;
        comp.Lag = lag;
        comp.Radius = _sweep.GetRadius(fixture);
        comp.Origin = _transform.ToCoordinates(Transform(projectile).ParentUid, _transform.ToMapCoordinates(origin));
        comp.LastPosition = comp.Origin;
    }

    private void OnPreventCollide(Entity<ADTCompensatedProjectileComponent> ent, ref PreventCollideEvent args)
    {
        if (args.Cancelled
            || _checkingCollision
            || ent.Comp.Finished
            || args.OurFixture != ent.Comp.Fixture
            || !args.OtherFixture.Hard)
        {
            return;
        }

        args.Cancelled = args.OtherEntity != ent.Comp.Placed;
    }

    private void OnStartCollide(Entity<ADTCompensatedProjectileComponent> ent, ref StartCollideEvent args)
    {
        if (args.OurFixture == ent.Comp.Fixture && args.OtherFixture.Hard)
            ent.Comp.Hit.Add(args.OtherEntity);
    }

    private void OnBeforeSolve(ref PhysicsUpdateBeforeSolveEvent args)
    {
        if (_substepTick != _timing.CurTick)
        {
            _substepTick = _timing.CurTick;
            _substepTime = 0f;
        }

        var fraction = Math.Clamp(_substepTime / (float) _timing.TickPeriod.TotalSeconds, 0f, 1f);
        var step = Math.Clamp(args.DeltaTime / (float) _timing.TickPeriod.TotalSeconds, 0f, 1f);
        _substepTime += args.DeltaTime;

        var query = EntityQueryEnumerator<ADTCompensatedProjectileComponent, ProjectileComponent, PhysicsComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var comp, out var projectile, out var body, out var xform))
        {
            if (comp.Finished || IsExpended(uid, projectile))
                continue;

            if (HasStopped(comp, projectile, body))
            {
                FinishCompensation((uid, comp, body));
                continue;
            }

            Sweep((uid, comp, body, xform), fraction, step);
        }
    }

    private void OnAfterSolve(ref PhysicsUpdateAfterSolveEvent args)
    {
        foreach (var uid in _placed)
        {
            ResumeFlight(uid, args.DeltaTime);
        }

        _placed.Clear();
    }

    private bool IsExpended(EntityUid uid, ProjectileComponent projectile)
    {
        return projectile.ProjectileSpent && EntityManager.IsQueuedForDeletion(uid);
    }

    private static bool HasStopped(ADTCompensatedProjectileComponent comp, ProjectileComponent projectile, PhysicsComponent body)
    {
        return projectile.ProjectileSpent
               || projectile.Shooter != comp.Shooter
               || body.BodyType == BodyType.Static
               || body.LinearVelocity.LengthSquared() < MinVelocity * MinVelocity;
    }

    private void FinishCompensation(Entity<ADTCompensatedProjectileComponent, PhysicsComponent> ent)
    {
        ent.Comp1.Finished = true;
        RemCompDeferred<ADTCompensatedProjectileComponent>(ent);

        if (ent.Comp2.CanCollide && ent.Comp2.BodyType != BodyType.Static)
            _physics.RegenerateContacts((ent.Owner, ent.Comp2));
    }

    private void Sweep(Entity<ADTCompensatedProjectileComponent, PhysicsComponent, TransformComponent> ent, float fraction, float step)
    {
        var comp = ent.Comp1;
        var current = _transform.GetMapCoordinates(ent.Owner, ent.Comp3);
        var previous = GetValidMapCoordinates(comp.LastPosition);
        comp.LastPosition = ent.Comp3.Coordinates;

        if (current.MapId == MapId.Nullspace || previous.MapId != current.MapId)
            return;

        var delta = current.Position - previous.Position;
        var length = delta.Length();
        if (length is < MinSweepLength or > MaxSweepLength)
            return;

        var direction = delta / length;
        var shotOrigin = GetValidMapCoordinates(comp.Origin);
        if (shotOrigin.MapId != current.MapId)
            shotOrigin = previous;

        _hits.Clear();
        CollectRewound(
            shotOrigin,
            previous,
            direction,
            length,
            comp.Radius,
            comp.Fixture.CollisionMask,
            comp.Fixture.CollisionLayer,
            comp.Lag,
            fraction,
            step,
            _hits);

        _sweptProjectile = ent.Owner;
        _sweptHits = comp.Hit;
        _sweep.AddObstacles(current.MapId, previous.Position, direction, length, comp.Radius, comp.Fixture, IsIgnoredObstacle, _hits);
        _hits.Sort(static (a, b) => a.Distance.CompareTo(b.Distance));

        foreach (var hit in _hits)
        {
            if (comp.Hit.Contains(hit.Target) || !CanCollide((ent.Owner, comp, ent.Comp2), hit))
                continue;

            Place(ent, hit, new MapCoordinates(previous.Position + direction * hit.Distance, current.MapId));
            return;
        }
    }

    private bool IsIgnoredObstacle(EntityUid uid)
    {
        return uid == _sweptProjectile || _lagQuery.HasComp(uid) || _sweptHits.Contains(uid);
    }

    private bool CanCollide(Entity<ADTCompensatedProjectileComponent, PhysicsComponent> ent, ADTSweepHit hit)
    {
        _checkingCollision = true;
        try
        {
            return _sweep.CanCollide((ent.Owner, ent.Comp2), ent.Comp1.Fixture, hit);
        }
        finally
        {
            _checkingCollision = false;
        }
    }

    private void Place(Entity<ADTCompensatedProjectileComponent, PhysicsComponent, TransformComponent> ent, ADTSweepHit hit, MapCoordinates entry)
    {
        var comp = ent.Comp1;
        comp.Placed = hit.Target;
        comp.Resume = ent.Comp3.Coordinates;
        comp.LastPosition = _transform.ToCoordinates(ent.Comp3.ParentUid, entry);
        comp.PlacedVelocity = _physics.GetMapLinearVelocity(ent.Owner, ent.Comp2, ent.Comp3);

        var position = PhysicsTransform.Mul(_physics.GetPhysicsTransform(hit.Target), hit.LocalPoint);
        _transform.SetWorldPosition((ent.Owner, ent.Comp3), position);
        _physics.RegenerateContacts((ent.Owner, ent.Comp2));
        _placed.Add(ent.Owner);
    }

    private void ResumeFlight(EntityUid uid, float frameTime)
    {
        if (TerminatingOrDeleted(uid)
            || !TryComp<ADTCompensatedProjectileComponent>(uid, out var comp)
            || comp.Placed is not { } target
            || !_projectileQuery.TryComp(uid, out var projectile)
            || IsExpended(uid, projectile)
            || !_physicsQuery.TryComp(uid, out var body))
        {
            return;
        }

        comp.Placed = null;

        if (!comp.Hit.Contains(target))
        {
            FinishCompensation((uid, comp, body));
            return;
        }

        var xform = Transform(uid);
        var velocity = _physics.GetMapLinearVelocity(uid, body, xform);
        var resume = GetValidMapCoordinates(comp.Resume);

        if (HasStopped(comp, projectile, body) || HasTurned(comp.PlacedVelocity, velocity) || resume.MapId != xform.MapID)
        {
            FinishCompensation((uid, comp, body));
            return;
        }

        _transform.SetWorldPosition((uid, xform), resume.Position + body.LinearVelocity * frameTime);
        _physics.RegenerateContacts((uid, body));
    }

    private static bool HasTurned(Vector2 before, Vector2 after)
    {
        var product = before.Length() * after.Length();
        return product < MinVelocity || Vector2.Dot(before, after) / product < SameDirection;
    }

    private MapCoordinates GetValidMapCoordinates(EntityCoordinates coordinates)
    {
        return coordinates.IsValid(EntityManager)
            ? _transform.ToMapCoordinates(coordinates)
            : MapCoordinates.Nullspace;
    }
}
