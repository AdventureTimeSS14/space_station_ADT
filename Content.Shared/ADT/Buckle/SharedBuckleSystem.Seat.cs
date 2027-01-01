using Content.Shared.Buckle.Components;
using Content.Shared.Throwing;
using Robust.Shared.Physics.Components;

namespace Content.Shared.Buckle;

public abstract partial class SharedBuckleSystem
{
    private bool TryKeepSeat(Entity<BuckleComponent> buckle, StrapComponent strap, TransformComponent xform)
    {
        if (HasComp<ThrownItemComponent>(buckle))
            return false;

        _transform.SetLocalPositionNoLerp(buckle.Owner, strap.BuckleOffset, xform);

        if (TryComp<PhysicsComponent>(buckle, out var body))
            _physics.ResetDynamics(buckle, body);

        return true;
    }
}
