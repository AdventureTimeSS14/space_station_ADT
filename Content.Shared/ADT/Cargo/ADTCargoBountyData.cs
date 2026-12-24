using Content.Shared.ADT.Cargo.Prototypes;
using Content.Shared.Cargo.Prototypes;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Cargo;

[DataDefinition, NetSerializable, Serializable]
public readonly partial record struct ADTCargoBountyData
{
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public string Id { get; init; } = string.Empty;

    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public string InstanceId { get; init; } = string.Empty;

    [DataField(required: true), ViewVariables(VVAccess.ReadWrite)]
    public ProtoId<CargoBountyPrototype> Bounty { get; init; } = string.Empty;

    [DataField(required: true)]
    public ProtoId<CargoCorporationPrototype> Corporation { get; init; } = string.Empty;

    [DataField]
    public bool Accepted { get; init; }

    [DataField]
    public string? PromotionId { get; init; }

    public bool IsPromotion => PromotionId != null;

    [DataField]
    public int ContractProgress { get; init; }

    [DataField]
    public TimeSpan? CompletionDeadline { get; init; }

    [DataField]
    public int Reward { get; init; }

    [DataField]
    public float RiskBonus { get; init; }

    [DataField]
    public int ReputationReward { get; init; } = 120;

    [DataField]
    public TimeSpan TimeLimit { get; init; } = TimeSpan.FromMinutes(10);

    public ADTCargoBountyData(CargoBountyPrototype bounty, int uniqueIdentifier, ProtoId<CargoCorporationPrototype> corporation)
    {
        Bounty = bounty.ID;
        Id = $"{bounty.IdPrefix}{uniqueIdentifier:D3}";
        InstanceId = Guid.NewGuid().ToString("N");
        Corporation = corporation;
        Reward = bounty.Reward;
    }
}
