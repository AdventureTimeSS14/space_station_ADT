using Content.Shared.Chemistry.Reagent;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Research;

[RegisterComponent]
public sealed partial class ExperimentorRelicComponent : Component
{
    [DataField]
    public ExperimentorRelicKind Kind;

    [DataField]
    public EntProtoId[] Animals = [];

    [DataField]
    public EntProtoId? Grenade;

    [DataField]
    public ProtoId<ReagentPrototype>? Reagent;
}

public enum ExperimentorRelicKind : byte
{
    Unknown,
    Teleporter,
    PerfectMix,
    PetSpray,
    PetSprayWild,
    RapidDupe,
    FloofCannon,
    Grenade,
    Replica,
    Explosive,
    Temporary,
}
