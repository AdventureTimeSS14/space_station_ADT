using System.Numerics;
using Content.Server.Shuttles.Components;
using Content.Shared.Station.Components;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;

namespace Content.Server.ADT.SpaceWhale;

public sealed class ADTShuttleShoveSystem : EntitySystem
{
    [Dependency] private SharedPhysicsSystem _physics = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<ADTShuttleShoveComponent, PhysicsComponent>();
        while (query.MoveNext(out var uid, out var shove, out var body))
        {
            shove.Velocity *= Math.Max(0f, 1f - body.LinearDamping * frameTime);

            var fraction = shove.TimeLeft <= frameTime ? 1f : frameTime / shove.TimeLeft;
            var step = shove.Velocity * fraction;

            _physics.SetLinearVelocity(uid, body.LinearVelocity - step, body: body);

            shove.Velocity -= step;
            shove.TimeLeft -= frameTime;

            if (shove.TimeLeft <= 0f)
                RemCompDeferred<ADTShuttleShoveComponent>(uid);
        }
    }

    public void Shove(EntityUid grid, Vector2 velocity, float duration)
    {
        if (!HasComp<ShuttleComponent>(grid)
            || HasComp<BecomesStationComponent>(grid)
            || !TryComp<PhysicsComponent>(grid, out var body)
            || body.BodyType == BodyType.Static)
        {
            return;
        }

        var shove = EnsureComp<ADTShuttleShoveComponent>(grid);
        shove.Velocity += velocity;
        shove.TimeLeft = duration;

        _physics.SetLinearVelocity(grid, body.LinearVelocity + velocity, body: body);
    }
}
