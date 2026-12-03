using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Heretic.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class SandDroughtComponent : Component
{
    [DataField]
    public TimeSpan TripReady;
}