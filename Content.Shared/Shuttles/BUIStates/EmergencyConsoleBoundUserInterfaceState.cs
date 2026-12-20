using Robust.Shared.Serialization;

namespace Content.Shared.Shuttles.BUIStates;

[Serializable, NetSerializable]
public sealed class EmergencyConsoleBoundUserInterfaceState : BoundUserInterfaceState
{
    /// <summary>
    /// null if we're not early launching.
    /// </summary>
    public TimeSpan? EarlyLaunchTime;
    public List<string> Authorizations = new();
    public int AuthorizationsRequired;

    // ADT-Tweak-Start
    public int HijackStage;
    public int HijackStagesRequired;
    public TimeSpan? ArrivalTime;
    // ADT-Tweak-End

    public TimeSpan? TimeToLaunch;
}
