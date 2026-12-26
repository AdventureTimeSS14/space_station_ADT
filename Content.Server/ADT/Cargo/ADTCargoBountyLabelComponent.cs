namespace Content.Server.ADT.Cargo;

[RegisterComponent]
public sealed partial class ADTCargoBountyLabelComponent : Component
{
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public string Id = string.Empty;

    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public string InstanceId = string.Empty;

    public bool Calculating;

    [DataField]
    public EntityUid? AssociatedStationId;
}
