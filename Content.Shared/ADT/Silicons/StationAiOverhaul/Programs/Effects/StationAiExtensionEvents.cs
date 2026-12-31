using System.Linq;
using Content.Shared.Actions;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared.ADT.Silicons.StationAiOverhaul;

public sealed partial class StationAiExtensionActionEvent : InstantActionEvent
{
    [DataField(required: true)] public AiProjectId Project;
}

public sealed partial class StationAiExtensionTargetEvent : EntityTargetActionEvent
{
    [DataField(required: true)] public AiProjectId Project;
}

public sealed partial class StationAiExtensionWorldEvent : WorldTargetActionEvent
{
    [DataField(required: true)] public AiProjectId Project;
    [DataField] public float Radius;
}

[Serializable, NetSerializable]
public enum StationAiExtensionUiKey : byte { Key }

[Serializable, NetSerializable]
public enum StationAiExtensionCommand : byte { Spend, Speak, Dispatch, Wake }

[Serializable, NetSerializable]
public sealed class StationAiMonitorWatchMessage(NetEntity target, bool medical) : BoundUserInterfaceMessage
{
    public readonly NetEntity Target = target;
    public readonly bool Medical = medical;
}

[Serializable, NetSerializable]
public sealed class StationAiExtensionMessage(StationAiExtensionCommand command, AiProjectId project = default,
    NetEntity? target = null, string text = "") : BoundUserInterfaceMessage
{
    public readonly StationAiExtensionCommand Command = command;
    public readonly AiProjectId Project = project;
    public readonly NetEntity? Target = target;
    public readonly string Text = text;
}

[Serializable, NetSerializable]
public sealed class StationAiExtensionState : BoundUserInterfaceState
{
    public AiProjectId RequestedPage;
    public int UiRevision;
    public float Reserve;
    public bool Dormant;
    public bool CanSpeak;
    public bool CanBank;
    public bool CanReadLaws;
    public bool SelectingBot;
    public List<string> Laws = new();
    public AiProjectId[] Jobs = [];
    public Dictionary<NetEntity, string> Bots = new();

    public override bool Equals(object? obj) => obj is StationAiExtensionState other &&
        RequestedPage == other.RequestedPage && UiRevision == other.UiRevision &&
        Reserve.Equals(other.Reserve) && Dormant == other.Dormant && CanSpeak == other.CanSpeak &&
        CanBank == other.CanBank && CanReadLaws == other.CanReadLaws && SelectingBot == other.SelectingBot &&
        Laws.SequenceEqual(other.Laws) && Jobs.SequenceEqual(other.Jobs) && Bots.DictionaryEquals(other.Bots);

    public override int GetHashCode() =>
        HashCode.Combine(RequestedPage, UiRevision, Reserve, Dormant, CanSpeak, CanBank, CanReadLaws, SelectingBot);
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(raiseAfterAutoHandleState: true)]
public sealed partial class StationAiSensorDisplayComponent : Component
{
    [AutoNetworkedField] public List<StationAiPowerReading> Cables = new();
    [AutoNetworkedField] public List<NetEntity> Threats = new();
    [AutoNetworkedField] public bool PowerVision;
    [AutoNetworkedField] public bool Dormant;
    [AutoNetworkedField] public string Atmosphere = "";
    [AutoNetworkedField] public bool CanTrack;
    [AutoNetworkedField] public bool CanWatchHealth;
    [AutoNetworkedField] public bool BorgTelemetry;
    [AutoNetworkedField] public List<NetEntity> Tracked = new();
    [AutoNetworkedField] public List<NetEntity> Patients = new();
}

[Serializable, NetSerializable]
public sealed record StationAiPowerReading(NetEntity Cable, bool Connected, float Supply, float Load, List<NetEntity> Neighbors)
{
    public bool Equals(StationAiPowerReading? other) =>
        other != null && Cable == other.Cable && Connected == other.Connected &&
        Supply.Equals(other.Supply) && Load.Equals(other.Load) && Neighbors.SequenceEqual(other.Neighbors);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Cable);
        hash.Add(Connected);
        hash.Add(Supply);
        hash.Add(Load);
        foreach (var neighbor in Neighbors)
            hash.Add(neighbor);
        return hash.ToHashCode();
    }
}
