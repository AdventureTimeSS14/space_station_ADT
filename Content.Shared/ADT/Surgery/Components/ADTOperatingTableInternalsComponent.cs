using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Surgery.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ADTOperatingTableInternalsComponent : Component
{
    [DataField]
    public string TankSlot = "tank";

    [DataField]
    public Dictionary<EntProtoId, string> TankStates = new();

    [DataField]
    public string MaskSlot = "mask";

    [DataField]
    public string PatientMaskSlot = "mask";

    [DataField, AutoNetworkedField]
    public EntityUid? Patient;

    [DataField, AutoNetworkedField]
    public EntityUid? Mask;
}

[Serializable, NetSerializable]
public enum ADTOperatingTableVisuals : byte
{
    Tank,
}
