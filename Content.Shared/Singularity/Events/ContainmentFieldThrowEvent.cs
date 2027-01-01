namespace Content.Shared.Singularity.Events;

[ByRefEvent]
public record struct ContainmentFieldThrowEvent(EntityUid Entity, EntityUid Field, bool Cancelled = false);
