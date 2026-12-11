using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Telecommunications;

[Serializable, NetSerializable]
public enum HeadsetLogUiKey : byte { Key }

[Serializable, NetSerializable]
public readonly record struct HeadsetLogEntry(TimeSpan Time, string Channel, Color ChannelColor, string Speaker, string Text);

[Serializable, NetSerializable]
public readonly record struct HeadsetLogServerEntry(NetEntity Address, string Name);

[Serializable, NetSerializable]
public sealed class HeadsetLogSelectMessage(NetEntity server) : BoundUserInterfaceMessage
{
    public readonly NetEntity Server = server;
}

[Serializable, NetSerializable]
public sealed class HeadsetLogUiState(
    HeadsetLogServerEntry[] servers, NetEntity selected, bool connected, HeadsetLogEntry[] entries) : BoundUserInterfaceState
{
    public readonly HeadsetLogServerEntry[] Servers = servers;
    public readonly NetEntity Selected = selected;
    public readonly bool Connected = connected;
    public readonly HeadsetLogEntry[] Entries = entries;
}
