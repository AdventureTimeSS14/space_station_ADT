using Content.Shared.ADT.Cargo.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared.Cargo.Prototypes;

public sealed partial class CargoProductPrototype
{
    [DataField]
    public ProtoId<CargoCorporationPrototype>? Corporation;

    [DataField]
    public int RequiredReputationLevel;
}
