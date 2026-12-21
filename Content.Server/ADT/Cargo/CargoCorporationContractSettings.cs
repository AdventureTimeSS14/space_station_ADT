using Content.Shared.ADT.Cargo.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Cargo;

[DataDefinition]
public sealed partial class CargoCorporationContractSettings
{
    [DataField]
    public float MinRiskBonus;

    [DataField]
    public float MaxRiskBonus;

    [DataField]
    public float ReputationPenaltyMultiplier = 1f;

    [DataField]
    public bool PenalizeOtherCorporations;

    [DataField]
    public HashSet<ProtoId<CargoCorporationPrototype>> PenalizedCorporations = new();

    [DataField]
    public HashSet<ProtoId<CargoCorporationPrototype>> PenaltyExemptCorporations = new();
}
