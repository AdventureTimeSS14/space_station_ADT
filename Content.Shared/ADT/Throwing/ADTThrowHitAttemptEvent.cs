using Content.Shared.Throwing;

namespace Content.Shared.ADT.Throwing;

[ByRefEvent]
public record struct ADTThrowHitAttemptEvent(EntityUid Thrown, ThrownItemComponent Component, bool Cancelled = false);
