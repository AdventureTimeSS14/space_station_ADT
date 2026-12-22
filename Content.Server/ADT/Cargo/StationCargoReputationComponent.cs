using Content.Shared.ADT.Cargo.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Cargo;

[RegisterComponent]
public sealed partial class StationCargoReputationComponent : Component
{
    [DataField]
    public Dictionary<ProtoId<CargoCorporationPrototype>, int> Reputation = new();

    [DataField]
    public HashSet<string> CompletedPromotions = new();

    [DataField]
    public HashSet<string> ActivatedPromotions = new();

    [DataField]
    public Dictionary<ProtoId<CargoCorporationPrototype>, int> CompletedContracts = new();

    [DataField]
    public Dictionary<string, Dictionary<ProtoId<CargoCorporationPrototype>, int>> PromotionContractBaselines = new();

    [DataField]
    public Dictionary<ProtoId<CargoCorporationPrototype>, CargoCorporationContractSettings> CorporationSettings = new()
    {
        ["ADTSyndicate"] = new()
        {
            MinRiskBonus = 0.1f,
            MaxRiskBonus = 0.5f,
            PenalizeOtherCorporations = true,
            PenaltyExemptCorporations = new() { "ADTCybersun" },
        },
        ["ADTNanotrasen"] = new()
        {
            PenalizedCorporations = new() { "ADTSyndicate" },
        },
    };
}
