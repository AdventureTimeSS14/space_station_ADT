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

[Serializable, NetSerializable]
public enum StationAiProgramUiKey : byte
{
    Projects = 1,
}

public static class StationAiProgramInput
{
    public const int MaxAnnouncementLength = 256;

    public static bool IsValidInput(string value) =>
        value.Length <= MaxAnnouncementLength && !value.Any(char.IsControl);
}
