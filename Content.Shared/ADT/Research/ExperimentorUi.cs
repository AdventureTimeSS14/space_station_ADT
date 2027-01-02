using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Research;

[Serializable, NetSerializable]
public enum ExperimentType : byte
{
    Poke,
    Irradiate,
    Gas,
    Heat,
    Freeze,
    Obliterate,
    Discover,
}

[Serializable, NetSerializable]
public enum ExperimentorVisuals : byte
{
    Status,
}

[Serializable, NetSerializable]
public enum ExperimentorStatus : byte
{
    Idle,
    Loading,
    Working,
    Unloading,
}

[Serializable, NetSerializable]
public enum ExperimentorUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class ExperimentorMessage(ExperimentType type, NetEntity item) : BoundUserInterfaceMessage
{
    public readonly ExperimentType Type = type;
    public readonly NetEntity Item = item;
}

[Serializable, NetSerializable]
public sealed class ExperimentorTakeCopyMessage(NetEntity item) : BoundUserInterfaceMessage
{
    public readonly NetEntity Item = item;
}

[Serializable, NetSerializable]
public sealed class ExperimentorEjectMessage(NetEntity item) : BoundUserInterfaceMessage
{
    public readonly NetEntity Item = item;
}

[Serializable, NetSerializable]
public sealed class ExperimentorState(
    NetEntity? item,
    bool connected,
    TimeSpan readyAt,
    bool cloneNext,
    int copies,
    int reduction,
    int points,
    string? discipline,
    int tier,
    bool relic) : BoundUserInterfaceState
{
    public readonly NetEntity? Item = item;
    public readonly bool Connected = connected;
    public readonly TimeSpan ReadyAt = readyAt;
    public readonly bool CloneNext = cloneNext;
    public readonly int Copies = copies;
    public readonly int Reduction = reduction;
    public readonly int Points = points;
    public readonly string? Discipline = discipline;
    public readonly int Tier = tier;
    public readonly bool Relic = relic;
}
