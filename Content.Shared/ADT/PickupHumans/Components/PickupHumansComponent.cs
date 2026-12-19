using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Components.PickupHumans;

[RegisterComponent, NetworkedComponent]
public sealed partial class PickupHumansComponent : Component
{
    [DataField]
    public TimeSpan PickupTime = TimeSpan.FromSeconds(5);

    [DataField]
    public TimeSpan EscapeTime = TimeSpan.FromSeconds(2);

    [DataField]
    public int HandsRequired = 2;
}
