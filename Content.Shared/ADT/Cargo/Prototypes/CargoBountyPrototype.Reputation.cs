using Content.Shared.ADT.Cargo.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared.Cargo.Prototypes;

public sealed partial class CargoBountyPrototype
{
    [DataField]
    public ProtoId<CargoCorporationPrototype>? Corporation;

    [DataField]
    public CargoPromotionRequirement? PromotionRequirement;
}
