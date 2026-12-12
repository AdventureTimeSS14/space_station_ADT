using Content.Shared.ADT.Cargo.Prototypes;
using Content.Shared.Cargo.Prototypes;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Cargo;

[DataDefinition, NetSerializable, Serializable]
public readonly partial record struct ADTCargoBountyHistoryData
{
    [DataField]
    public string Id { get; init; } = string.Empty;

    [DataField]
    public BountyResult Result { get; init; } = BountyResult.Completed;

    [DataField]
    public string? ActorName { get; init; }

    [DataField]
    public TimeSpan Timestamp { get; init; } = TimeSpan.MinValue;

    [DataField(required: true)]
    public ProtoId<CargoBountyPrototype> Bounty { get; init; } = string.Empty;

    [DataField(required: true)]
    public ProtoId<CargoCorporationPrototype> Corporation { get; init; } = string.Empty;

    [DataField]
    public int ReputationChange { get; init; }

    [DataField]
    public int Reward { get; init; }

    [DataField]
    public float RiskBonus { get; init; }

    [DataField]
    public string? PromotionId { get; init; }

    public ADTCargoBountyHistoryData(ADTCargoBountyData bounty, BountyResult result, TimeSpan timestamp, string? actorName)
    {
        Bounty = bounty.Bounty;
        Corporation = bounty.Corporation;
        Reward = bounty.Reward;
        RiskBonus = bounty.RiskBonus;
        PromotionId = bounty.PromotionId;
        Result = result;
        Id = bounty.Id;
        ActorName = actorName;
        Timestamp = timestamp;
    }

    public enum BountyResult : byte
    {
        Completed,
        Skipped,
        Failed,
    }
}
