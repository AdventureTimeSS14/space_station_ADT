using Robust.Shared.Map;

namespace Content.Server.ADT.Devil;

[RegisterComponent]
public sealed partial class ADTDevilPhaseComponent : Component
{
    public EntityCoordinates Origin;
    public bool Rebirth;
}
