namespace Content.Shared.ADT.Holopad;

[ByRefEvent]
public record struct HolopadBroadcastStartedEvent(TimeSpan Cooldown, TimeSpan ControlLockout, int Receivers);
