using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Telecommunications;

[Serializable, NetSerializable]
public enum TelecomUiKey : byte { Key }

[Serializable, NetSerializable]
public enum TelecomAction : byte
{
    Power, Rename, ShowJobIcons, NameColor = 4, CommandBold, JobIconAtEnd, Language,
    Password, Import, AddFilter, RemoveFilter, Link, Unlink, HideLink
}

/// <summary>Only these NTTC fields participate in configuration import/export.</summary>
[Serializable, NetSerializable, DataDefinition]
public sealed partial class TelecomSettings
{
    [DataField] public bool ShowJobIcons;
    [DataField] public bool NameColor;
    [DataField] public bool CommandBold;
    [DataField] public bool JobIconAtEnd;
    [DataField] public string? Language;

    public TelecomSettings Copy() => (TelecomSettings) MemberwiseClone();
}

[Serializable, NetSerializable]
public sealed class TelecomActionMessage(TelecomAction action, string value = "", NetEntity? target = null)
    : BoundUserInterfaceMessage
{
    public readonly TelecomAction Action = action;
    public readonly string Value = value;
    public readonly NetEntity Target = target ?? NetEntity.Invalid;
}

[Serializable, NetSerializable]
public readonly record struct TelecomDeviceEntry(NetEntity Address, string NetworkId, int Map, bool Online);

[Serializable, NetSerializable]
public readonly record struct TelecomLanguageEntry(string Id, string Name);

[Serializable, NetSerializable]
public sealed class TelecomUiState : BoundUserInterfaceState
{
    public bool IsCore;
    public bool UnrestrictedLanguages;
    public bool Enabled;
    public bool Online;
    public string NetworkId = "";
    public string Address = "";
    public TelecomSettings Settings = new();
    public List<int> Maps = new();
    public List<TelecomDeviceEntry> Devices = new();
    public List<TelecomLanguageEntry> Languages = new();
    public List<string> BlockedSenders = new();
    public string LinkPassword = "";
    public NetEntity LinkedCore = NetEntity.Invalid;
    public string CoreNetworkId = "";
    public bool HiddenLink;
    public string ExportedSettings = "";
    public string Feedback = "";
}

[Serializable, NetSerializable]
public enum TelecomVisuals : byte { Online }
