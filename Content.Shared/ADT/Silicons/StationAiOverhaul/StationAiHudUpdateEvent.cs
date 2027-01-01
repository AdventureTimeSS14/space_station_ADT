using Content.Shared.AlertLevel;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Silicons.StationAiOverhaul;

[Serializable, NetSerializable]
public sealed class StationAiHudRequestEvent : EntityEventArgs;

[Serializable, NetSerializable]
public sealed class StationAiHudUpdateEvent(
    NetEntity brain,
    string station,
    AiProjectResources? resources,
    List<AiProjectView>? research = null,
    ProtoId<AlertLevelPrototype>? alertLevel = null,
    List<AiProjectId>? researched = null,
    Dictionary<AiProjectId, int>? charges = null) : EntityEventArgs
{
    public readonly NetEntity Brain = brain;
    public readonly string Station = station;
    public readonly AiProjectResources? Resources = resources;
    public readonly List<AiProjectView> Research = research ?? [];
    public readonly ProtoId<AlertLevelPrototype>? AlertLevel = alertLevel;
    public readonly List<AiProjectId> Researched = researched ?? [];
    public readonly Dictionary<AiProjectId, int> Charges = charges ?? [];
}
