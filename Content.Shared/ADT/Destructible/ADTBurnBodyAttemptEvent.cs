namespace Content.Shared.ADT.Destructible;

[ByRefEvent]
public record struct ADTBurnBodyAttemptEvent(bool Cancelled = false);
