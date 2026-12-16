using System.Numerics;
using Content.Shared.ADT.Posing;
using Content.Shared.Physics;
using Robust.Shared.GameObjects;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Collision.Shapes;
using Robust.Shared.Physics.Dynamics;
using Robust.Shared.Physics.Systems;

namespace Content.Server.ADT.Posing;

public sealed partial class PosingSystem : SharedPosingSystem
{
    private const string PosingHitboxFixture = "posing_hitbox";

    [Dependency] private FixtureSystem _fixtures = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;

    private readonly Dictionary<EntityUid, HitboxState> _hitboxes = new();

    protected override void OnPosingChanged(EntityUid uid, PosingComponent component)
    {
        var offset = component.DefaultOffset + component.CurrentOffset;
        if (offset == Vector2.Zero)
        {
            RestoreHitbox(uid);
            return;
        }

        UpdateHitbox(uid, offset);
    }

    protected override void OnPosingRemoved(EntityUid uid, PosingComponent component)
    {
        RestoreHitbox(uid);
    }

    private void UpdateHitbox(EntityUid uid, Vector2 localOffset)
    {
        if (!TryComp<FixturesComponent>(uid, out var fixtures))
            return;

        if (!_hitboxes.TryGetValue(uid, out var state))
        {
            string? sourceId = null;
            var sourceLayer = 0;
            var radius = 0f;
            var sourcePosition = Vector2.Zero;

            foreach (var (id, fixture) in fixtures.Fixtures)
            {
                if (id == PosingHitboxFixture)
                    continue;

                if ((fixture.CollisionLayer & (int) (CollisionGroup.Opaque | CollisionGroup.BulletImpassable)) == 0)
                    continue;

                if (fixture.Shape is not PhysShapeCircle circle)
                    continue;

                sourceId = id;
                sourceLayer = fixture.CollisionLayer;
                radius = circle.Radius;
                sourcePosition = circle.Position;
                break;
            }

            if (sourceId == null)
                return;

            var shape = new PhysShapeCircle(radius, sourcePosition + localOffset);
            if (!_fixtures.TryCreateFixture(
                    uid,
                    shape,
                    PosingHitboxFixture,
                    density: 0f,
                    hard: true,
                    collisionLayer: sourceLayer,
                    collisionMask: 0,
                    manager: fixtures))
            {
                return;
            }

            if (fixtures.Fixtures.TryGetValue(sourceId, out var sourceFixture))
                _physics.SetCollisionLayer(uid, sourceId, sourceFixture, 0, manager: fixtures);

            _hitboxes[uid] = new HitboxState(sourceId, sourceLayer, sourcePosition);
            return;
        }

        if (!fixtures.Fixtures.TryGetValue(PosingHitboxFixture, out var hitbox) ||
            hitbox.Shape is not PhysShapeCircle hitboxCircle)
        {
            return;
        }

        _physics.SetPosition(uid, PosingHitboxFixture, hitbox, hitboxCircle, state.SourcePosition + localOffset, manager: fixtures);
    }

    private void RestoreHitbox(EntityUid uid)
    {
        if (!_hitboxes.Remove(uid, out var state))
            return;

        if (!TryComp<FixturesComponent>(uid, out var fixtures))
            return;

        if (fixtures.Fixtures.TryGetValue(state.SourceId, out var sourceFixture))
            _physics.SetCollisionLayer(uid, state.SourceId, sourceFixture, state.SourceLayer, manager: fixtures);

        _fixtures.DestroyFixture(uid, PosingHitboxFixture, manager: fixtures);
    }

    private readonly record struct HitboxState(string SourceId, int SourceLayer, Vector2 SourcePosition);
}
