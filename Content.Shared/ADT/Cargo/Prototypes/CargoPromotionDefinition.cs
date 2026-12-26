using Content.Shared.Cargo.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Cargo.Prototypes;

[DataDefinition]
public sealed partial class CargoPromotionDefinition
{
    [DataField(required: true)]
    public int FromLevel;

    [DataField(required: true)]
    public int ToLevel;

    [DataField(required: true)]
    public ProtoId<CargoBountyPrototype> Bounty;
}
