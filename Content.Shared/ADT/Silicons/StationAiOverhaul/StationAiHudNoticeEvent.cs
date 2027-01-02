using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Silicons.StationAiOverhaul;

[Serializable, NetSerializable]
public sealed class StationAiHudNoticeEvent(NetEntity brain, string message, bool warning = false) : EntityEventArgs
{
    public readonly NetEntity Brain = brain;
    public readonly string Message = message;
    public readonly bool Warning = warning;
}
