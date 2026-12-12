using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared.ADT.Cargo.Prototypes;

[Prototype]
public sealed partial class CargoCorporationPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField]
    public LocId? Abbreviation;

    [DataField(required: true)]
    public LocId Description;

    [DataField(required: true)]
    public LocId Contracts;

    [DataField(required: true)]
    public SpriteSpecifier Icon = default!;

    [DataField]
    public int InitialReputation;

    [DataField]
    public List<int> ReputationThresholds = new() { -500, -250, -125, 0, 250, 500, 1000 };

    [DataField]
    public List<CargoPromotionDefinition> Promotions = new();

    [DataField]
    public List<LocId> RelationshipNames = new()
    {
        "adt-cargo-reputation-relationship-negative-3",
        "adt-cargo-reputation-relationship-negative-2",
        "adt-cargo-reputation-relationship-negative-1",
        "adt-cargo-reputation-relationship-0",
        "adt-cargo-reputation-relationship-1",
        "adt-cargo-reputation-relationship-2",
        "adt-cargo-reputation-relationship-3",
    };

    public int MinLevel => -3;
    public int MaxLevel => MinLevel + ReputationThresholds.Count - 1;
    public int MinReputation => ReputationThresholds[0];
    public int MaxReputation => ReputationThresholds[^1];

    public int GetLevel(int reputation)
    {
        if (reputation < 0)
        {
            for (var level = MinLevel; level < 0; level++)
            {
                if (reputation <= GetThreshold(level))
                    return level;
            }
        }
        else
        {
            for (var level = MaxLevel; level > 0; level--)
            {
                if (reputation >= GetThreshold(level))
                    return level;
            }
        }

        return 0;
    }

    public int GetThreshold(int level)
    {
        return ReputationThresholds[Math.Clamp(level, MinLevel, MaxLevel) - MinLevel];
    }

    public int GetPromotionThreshold(CargoPromotionDefinition promotion)
    {
        return promotion.ToLevel <= 0 ? GetThreshold(promotion.FromLevel) + 1 : GetThreshold(promotion.ToLevel);
    }

    public int GetEffectiveLevel(int reputation, IReadOnlySet<string>? completedPromotions = null)
    {
        var level = GetLevel(reputation);
        foreach (var promotion in Promotions)
        {
            if (level >= promotion.ToLevel && completedPromotions?.Contains(promotion.Bounty.Id) != true)
                level = Math.Min(level, promotion.FromLevel);
        }

        return level;
    }

    public LocId GetLevelRelationship(int level)
    {
        return RelationshipNames[Math.Clamp(level - MinLevel, 0, RelationshipNames.Count - 1)];
    }

    public LocId GetRelationship(int reputation)
    {
        return RelationshipNames[Math.Min(GetLevel(reputation) - MinLevel, RelationshipNames.Count - 1)];
    }
}
