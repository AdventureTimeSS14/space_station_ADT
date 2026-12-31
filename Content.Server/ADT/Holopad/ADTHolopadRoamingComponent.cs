using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Holopad;

[RegisterComponent]
public sealed partial class ADTHolopadRoamingComponent : Component
{
    [DataField]
    public float Range = 5f;

    [DataField]
    public ComponentRegistry HologramComponents = new();

    [ViewVariables]
    public float? PreviousVisionRange;
}
