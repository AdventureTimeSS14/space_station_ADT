using Content.Shared.ADT.Vampire.Prototypes;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Vampire;

[ByRefEvent]
public readonly record struct VampireCreatedEvent(bool Inferior);

[ByRefEvent]
public readonly record struct VampireVitaeGainedEvent(FixedPoint2 Amount);

[ByRefEvent]
public readonly record struct VampireClassSelectedEvent(ProtoId<VampireClassPrototype> Class);

[ByRefEvent]
public readonly record struct VampireThrallEnslavedEvent(EntityUid Thrall);
