using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Telecommunications;

/// <summary>Server-side service query; non-PDA cartridge loaders keep working normally.</summary>
[ByRefEvent]
public record struct PdaServiceAvailabilityEvent(EntityUid Device, bool Available = true);

[ByRefEvent]
public readonly record struct PdaServicesRefreshEvent;

[Serializable, NetSerializable]
public enum MessageServerUiKey : byte { Key }

[Serializable, NetSerializable, DataDefinition]
public sealed partial class PdaMessageLogEntry
{
    [DataField] public TimeSpan Time;
    [DataField] public uint Sender;
    [DataField] public uint Recipient;
    [DataField] public string SenderName = "";
    [DataField] public string RecipientName = "";
    [DataField] public string Content = "";
}

[Serializable, NetSerializable]
public sealed class MessageServerUiState(bool online, int revision, List<PdaMessageLogEntry> messages) : BoundUserInterfaceState
{
    public readonly bool Online = online;
    public readonly int Revision = revision;
    public readonly List<PdaMessageLogEntry> Messages = messages;
}
