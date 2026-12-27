using System.Numerics;
using Content.Shared._Mono.SpaceArtillery;
using Content.Shared._Mono.Weapons.Ranged.Components;
using Content.Shared.Projectiles;
using Content.Shared._Mono.Weapons.Ranged.Systems;
using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;

namespace Content.Server._Mono.Projectiles;

/// <summary>
/// Ship shells can travel several tiles in a single physics substep. Keep them at the
/// first solid contact so normal projectile, penetration and trigger handlers run once.
/// </summary>
public sealed partial class ShipProjectileSystem : EntitySystem
{
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private ProjectileGridPhaseSystem _phase = default!;
    [Dependency] private RayCastSystem _rays = default!;

    private readonly List<(EntityUid Shell, MapCoordinates Start)> _paths = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PhysicsUpdateBeforeSolveEvent>(BeforeSolve);
        SubscribeLocalEvent<PhysicsUpdateAfterSolveEvent>(AfterSolve);
    }

    private void BeforeSolve(ref PhysicsUpdateBeforeSolveEvent args)
    {
        _paths.Clear();
        var query = EntityQueryEnumerator<ShipWeaponProjectileComponent, PhysicsComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var body, out var transform))
        {
            if (body.CanCollide && body.Awake)
                _paths.Add((uid, _transform.GetMapCoordinates(transform)));
        }
    }

    private void AfterSolve(ref PhysicsUpdateAfterSolveEvent args)
    {
        foreach (var (uid, start) in _paths)
        {
            if (TerminatingOrDeleted(uid) || !TryComp<ProjectileComponent>(uid, out var projectile) ||
                projectile.ProjectileSpent || Transform(uid).MapID != start.MapId)
                continue;

            var delta = _transform.GetWorldPosition(uid) - start.Position;
            if (delta.LengthSquared() < 0.25f || !TryComp<FixturesComponent>(uid, out var fixtures) ||
                !fixtures.Fixtures.TryGetValue(SharedProjectileSystem.ProjectileFixture, out var fixture))
                continue;

            var source = CompOrNull<ProjectileGridPhaseComponent>(uid)?.SourceGrid;
            var hit = _rays.CastRayClosest(start.MapId, start.Position, delta, new QueryFilter
            {
                MaskBits = fixture.CollisionMask,
                IsIgnored = other => other == uid || other == projectile.Weapon ||
                    _phase.ShouldPhase(source, other),
            });

            if (!hit.Hit)
                continue;

            // Cross the surface slightly. Robust evaluates contacts at the start of the next substep.
            var point = hit.Results[0].Point;
            _transform.SetWorldPosition(uid, point + Vector2.Normalize(delta) * 0.01f);
        }
    }
}
