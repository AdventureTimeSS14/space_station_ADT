using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Devil;

[RegisterComponent, NetworkedComponent]
public sealed partial class ADTDevilSoulSoldComponent : Component
{
    // Server-side reference to the signed contract.
    public EntityUid Contract;
}
