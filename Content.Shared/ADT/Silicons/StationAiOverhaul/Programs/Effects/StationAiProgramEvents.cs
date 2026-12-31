using System.Linq;
using Content.Shared.Actions;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Silicons.StationAiOverhaul;

[RegisterComponent, NetworkedComponent]
public sealed partial class StationAiFirewallComponent : Component
{
    public const int DownloadMultiplier = 2;
}

public sealed partial class StationAiInductionEvent : EntityTargetActionEvent;
public sealed partial class StationAiUnlockBorgEvent : EntityTargetActionEvent;
public sealed partial class StationAiResetBorgEvent : EntityTargetActionEvent;
public sealed partial class StationAiShockEvent : InstantActionEvent;
public sealed partial class StationAiBroadcastEvent : InstantActionEvent;

[Serializable, NetSerializable]
public enum StationAiProgramUiKey : byte
{
    Broadcast,
    Projects,
}

[Serializable, NetSerializable]
public sealed class StationAiProgramInputMessage(string text) : BoundUserInterfaceMessage
{
    public const int MaxAnnouncementLength = 256;

    public readonly string Text = text;

    public static bool IsValidInput(string value) =>
        value.Length <= MaxAnnouncementLength && !value.Any(char.IsControl);
}
