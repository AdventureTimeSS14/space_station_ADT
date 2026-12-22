using Robust.Shared.Prototypes;

namespace Content.Server.ADT.DeliveryPortal;

[RegisterComponent]
public sealed partial class SuitStorageDeliveryComponent : Component
{
    [DataField]
    public EntProtoId? StorageModule;
}
