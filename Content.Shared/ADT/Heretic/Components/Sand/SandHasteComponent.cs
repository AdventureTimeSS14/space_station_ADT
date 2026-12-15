using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Heretic.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class SandHasteComponent : Component
{
    [DataField]
    public float Range = 5f;

    [DataField]
    public float Multiplier = 0.5f;
}
