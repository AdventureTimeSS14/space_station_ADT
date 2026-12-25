using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Surgery.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ADTOperatingTableInternalsComponent : Component
{
    [DataField]
    public string TankSlot = "tank";

    [DataField]
    public string MaskSlot = "mask";

    [DataField]
    public string PatientMaskSlot = "mask";

    [DataField, AutoNetworkedField]
    public EntityUid? Patient;

    [DataField, AutoNetworkedField]
    public EntityUid? Mask;
}
