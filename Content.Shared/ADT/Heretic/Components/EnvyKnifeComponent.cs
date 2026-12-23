using Content.Shared.FixedPoint;

namespace Content.Shared.ADT.Heretic.Components;

[RegisterComponent]
public sealed partial class EnvyKnifeComponent : Component
{
    [DataField]
    public FixedPoint2 DrainAmount = FixedPoint2.New(1);
}
