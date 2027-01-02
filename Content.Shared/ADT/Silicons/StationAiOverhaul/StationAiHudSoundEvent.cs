using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Silicons.StationAiOverhaul;

[Serializable, NetSerializable]
public enum StationAiHudSoundKind : byte
{
    Send = 1,
    Alert,
}

[Serializable, NetSerializable]
public sealed class StationAiHudSoundEvent(NetEntity brain, StationAiHudSoundKind kind) : EntityEventArgs
{
    public readonly NetEntity Brain = brain;
    public readonly StationAiHudSoundKind Kind = kind;
}
