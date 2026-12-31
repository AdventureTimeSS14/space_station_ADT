namespace Content.Shared.ADT.Surgery.Events;

[ByRefEvent]
public readonly record struct SurgeryStepFinishedEvent(EntityUid Surgeon, bool Closing);

[ByRefEvent]
public readonly record struct SurgeryClosedEvent;
