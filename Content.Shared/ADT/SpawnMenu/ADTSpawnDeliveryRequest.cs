using Content.Shared.ADT.DeliveryPortal;
using Content.Shared.ADT.Droppods.Components;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.SpawnMenu;

public static class ADTSpawnDeliveryPrototypes
{
    public static readonly EntProtoId<DroppodComponent> Droppod = "ADTSpawnDroppod";
    public static readonly EntProtoId<ADTDeliveryPortalComponent> Portal = "ADTDeliveryPortal";
}

[Serializable, NetSerializable]
public sealed class ADTSpawnDeliveryRequest(NetCoordinates target, ADTSpawnDeliveryKind kind, EntProtoId[] items)
    : EntityEventArgs
{
    public readonly NetCoordinates Target = target;
    public readonly ADTSpawnDeliveryKind Kind = kind;
    public readonly EntProtoId[] Items = items;
}

[Serializable, NetSerializable]
public enum ADTSpawnDeliveryKind : byte
{
    Droppod,
    Portal,
}
