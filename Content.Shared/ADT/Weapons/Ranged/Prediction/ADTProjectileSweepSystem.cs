using System.Numerics;
using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Dynamics;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;
using PhysicsTransform = Robust.Shared.Physics.Transform;

namespace Content.Shared.ADT.Weapons.Ranged.Prediction;

public sealed partial class ADTProjectileSweepSystem : EntitySystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private RayCastSystem _rayCast = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private EntityQuery<FixturesComponent> _fixturesQuery = default!;
    [Dependency] private EntityQuery<PhysicsComponent> _physicsQuery = default!;

    private const float MaxProjectileRadius = 0.5f;
    private const float ObstacleDepth = 0.05f;
    private const float ObstacleMargin = 0.1f;
    private const float MinLength = 0.0001f;

    private readonly HashSet<Entity<FixturesComponent>> _obstacles = new();

    public float GetRadius(Fixture projectile)
    {
        var bounds = projectile.Shape.ComputeAABB(PhysicsTransform.Empty, 0);
        return Math.Clamp(MathF.Min(bounds.Width, bounds.Height) / 2f, 0f, MaxProjectileRadius);
    }

    public bool TryGetHit(
        EntityUid target,
        PhysicsTransform transform,
        Vector2 motion,
        Vector2 origin,
        Vector2 direction,
        float length,
        float radius,
        int mask,
        int layer,
        out ADTSweepHit hit)
    {
        hit = default;

        if (!_physicsQuery.TryComp(target, out var body) || !body.CanCollide || !_fixturesQuery.TryComp(target, out var fixtures))
            return false;

        var relative = direction * length - motion;
        var relativeLength = relative.Length();
        if (relativeLength < MinLength)
            return false;

        var localOrigin = PhysicsTransform.InvTransformPoint(transform, origin);
        var localDirection = Quaternion2D.InvRotateVector(transform.Quaternion2D, relative / relativeLength);
        var found = false;

        foreach (var fixture in fixtures.Fixtures.Values)
        {
            if (!fixture.Hard || !ShouldCollide(fixture, mask, layer))
                continue;

            if (!ADTSweepGeometry.TryEnter(fixture.Shape, localOrigin, localDirection, relativeLength, radius, out var entry, out var center))
                continue;

            var distance = entry / relativeLength * length;
            if (found && distance >= hit.Distance)
                continue;

            var point = localOrigin + localDirection * entry;
            var inward = center - point;
            var depth = radius + ObstacleDepth;
            if (inward.LengthSquared() > depth * depth)
                inward = inward.Normalized() * depth;

            hit = new ADTSweepHit(target, distance, point + inward, fixture);
            found = true;
        }

        return found;
    }

    public bool TryGetRayHit(
        EntityUid target,
        PhysicsTransform transform,
        Vector2 origin,
        Vector2 direction,
        float length,
        int mask,
        out ADTSweepHit hit)
    {
        hit = default;

        if (!_physicsQuery.TryComp(target, out var body) || !body.CanCollide || !_fixturesQuery.TryComp(target, out var fixtures))
            return false;

        var found = false;

        foreach (var fixture in fixtures.Fixtures.Values)
        {
            if (!fixture.Hard || !ShouldCollide(fixture, mask, 0))
                continue;

            var bounds = fixture.Shape.ComputeAABB(transform, 0);
            if (!ADTSweepGeometry.TryEnterBox(bounds, origin, direction, length, 0f, out var distance) || found && distance >= hit.Distance)
                continue;

            hit = new ADTSweepHit(target, distance, Vector2.Zero, fixture);
            found = true;
        }

        return found;
    }

    public void AddObstacles(
        MapId map,
        Vector2 origin,
        Vector2 direction,
        float length,
        float radius,
        Fixture projectile,
        Func<EntityUid, bool> ignored,
        List<ADTSweepHit> hits)
    {
        var end = origin + direction * length;
        var bounds = new Box2(Vector2.Min(origin, end), Vector2.Max(origin, end)).Enlarged(radius + ObstacleMargin);

        _obstacles.Clear();
        _lookup.GetEntitiesIntersecting(map, bounds, _obstacles, LookupFlags.Dynamic | LookupFlags.Static | LookupFlags.Approximate);

        foreach (var obstacle in _obstacles)
        {
            if (ignored(obstacle))
                continue;

            var transform = _physics.GetPhysicsTransform(obstacle);
            if (TryGetHit(
                    obstacle,
                    transform,
                    Vector2.Zero,
                    origin,
                    direction,
                    length,
                    radius,
                    projectile.CollisionMask,
                    projectile.CollisionLayer,
                    out var hit))
            {
                hits.Add(hit);
            }
        }
    }

    public bool IsBlocked(MapId map, Vector2 from, Vector2 to, int mask, Func<EntityUid, bool> ignored)
    {
        var translation = to - from;
        if (translation.LengthSquared() < 0.0001f)
            return false;

        return _rayCast.CastRayClosest(map, from, translation, GetFilter(mask, ignored)).Hit;
    }

    public bool CanCollide(Entity<PhysicsComponent> projectile, Fixture projectileFixture, ADTSweepHit hit)
    {
        if (TerminatingOrDeleted(hit.Target) || !_physicsQuery.TryComp(hit.Target, out var body) || !body.CanCollide)
            return false;

        var projectileEvent = new PreventCollideEvent(projectile, hit.Target, projectile.Comp, body, projectileFixture, hit.Fixture);
        RaiseLocalEvent(projectile, ref projectileEvent);
        if (projectileEvent.Cancelled)
            return false;

        var targetEvent = new PreventCollideEvent(hit.Target, projectile, body, projectile.Comp, hit.Fixture, projectileFixture);
        RaiseLocalEvent(hit.Target, ref targetEvent);
        return !targetEvent.Cancelled;
    }

    private static bool ShouldCollide(Fixture fixture, int mask, int layer)
    {
        return (fixture.CollisionLayer & mask) != 0 || (fixture.CollisionMask & layer) != 0;
    }

    private static QueryFilter GetFilter(int mask, Func<EntityUid, bool> ignored)
    {
        return new QueryFilter
        {
            MaskBits = mask,
            IsIgnored = ignored,
        };
    }
}
