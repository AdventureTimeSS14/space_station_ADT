using System.Linq;
using Content.Server.ADT.Cargo;
using Content.Shared.ADT.Cargo;
using Content.Shared.ADT.Cargo.Prototypes;
using Content.Shared.Body;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Contraband;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server.Cargo.Systems;

public sealed partial class CargoSystem
{
    [Dependency] private SharedSolutionContainerSystem _promotionSolutions = default!;

    private void AdtRestorePromotions(Entity<ADTCargoBountyDatabaseComponent> station)
    {
        if (!TryComp<StationCargoReputationComponent>(station, out var reputation))
            return;

        foreach (var corporation in ProtoMan.EnumeratePrototypes<CargoCorporationPrototype>())
            AdtActivatePromotions(station, corporation.ID, corporation, reputation);
    }

    private void AdtActivatePromotions(EntityUid station, ProtoId<CargoCorporationPrototype> corporationId,
        CargoCorporationPrototype corporation, StationCargoReputationComponent reputation)
    {
        if (!TryComp<ADTCargoBountyDatabaseComponent>(station, out var database))
            return;

        foreach (var promotion in corporation.Promotions.OrderBy(promotion => promotion.ToLevel))
        {
            var id = promotion.Bounty.Id;
            if (reputation.CompletedPromotions.Contains(id))
                continue;

            if (!reputation.ActivatedPromotions.Contains(id) &&
                GetCorporationReputation(station, corporationId) < corporation.GetPromotionThreshold(promotion))
                break;

            if (!ProtoMan.Resolve(promotion.Bounty, out var prototype))
                break;

            reputation.ActivatedPromotions.Add(id);
            if (database.Bounties.All(bounty => bounty.PromotionId != id))
            {
                var corporationName = corporationId.Id.StartsWith("ADT", StringComparison.Ordinal)
                    ? corporationId.Id["ADT".Length..]
                    : corporationId.Id;
                database.Bounties.Add(new ADTCargoBountyData(prototype, 0, corporationId)
                {
                    Id = $"PROMO-{corporationName}",
                    PromotionId = id,
                    ReputationReward = 0,
                    TimeLimit = TimeSpan.Zero,
                });
            }

            break;
        }
    }

    public bool AdtCheckPromotionRequirements(EntityUid station, ADTCargoBountyData bounty,
        HashSet<EntityUid> entities, out HashSet<EntityUid> used)
    {
        used = new();
        if (!bounty.IsPromotion || !bounty.Accepted || !ProtoMan.Resolve(bounty.Bounty, out var prototype) ||
            prototype.PromotionRequirement is not { } requirement)
            return false;

        var remaining = new HashSet<EntityUid>(entities);
        if (!AdtCheckPromotionRequirement(requirement, remaining))
            return false;

        used.UnionWith(entities.Except(remaining));
        return true;
    }

    private bool AdtCheckPromotionRequirement(CargoPromotionRequirement requirement, HashSet<EntityUid> remaining)
    {
        switch (requirement)
        {
            case CargoPromotionAll all:
                return all.Requirements.Count > 0 && all.Requirements.All(child =>
                    AdtCheckPromotionRequirement(child, remaining));
            case CargoPromotionItems items:
                return AdtMatchPromotionItems(remaining, items.Amount, uid =>
                    (items.Prototypes.Count > 0 || items.Whitelist != null) &&
                    (items.Prototypes.Count == 0 || items.Prototypes.Any(id => AdtHasPrototype(uid, id))) &&
                    (items.Whitelist == null || _whitelistSys.IsValid(items.Whitelist, uid)) &&
                    (items.Blacklist == null || !_whitelistSys.IsValid(items.Blacklist, uid)));
            case CargoPromotionReagent reagent:
                var vessel = remaining.Where(uid => HasComp<DrainableSolutionComponent>(uid) &&
                    _promotionSolutions.GetTotalPrototypeQuantity(uid, reagent.Reagent.Id) >= reagent.Amount).FirstOrNull();
                if (vessel is not { } beaker)
                    return false;

                remaining.Remove(beaker);
                return true;
            case CargoPromotionContraband contraband:
                return AdtMatchPromotionItems(remaining, contraband.Amount, uid =>
                    TryComp<ContrabandComponent>(uid, out var component) && contraband.Severities.Contains(component.Severity));
            case CargoPromotionOrgans organs:
                return AdtMatchPromotionItems(remaining, organs.Amount, uid =>
                    TryComp<OrganComponent>(uid, out var organ) && organ.Body == null &&
                    organ.Category is { } category && organs.Categories.Contains(category) &&
                    AdtHasPrototype(uid, organs.OrganicPrototype) &&
                    !organs.ExcludedPrototypes.Any(id => AdtHasPrototype(uid, id)));
            default:
                return false;
        }
    }

    private bool AdtHasPrototype(EntityUid uid, EntProtoId prototype)
    {
        if (MetaData(uid).EntityPrototype is not { } entity)
            return false;

        return ProtoMan.EnumerateAllParents<EntityPrototype>(entity.ID, includeSelf: true)
            .Any(parent => parent.id == prototype.Id);
    }

    private bool AdtMatchPromotionItems(HashSet<EntityUid> remaining, int amount, Func<EntityUid, bool> matches)
    {
        var selected = new HashSet<EntityUid>();
        long count = 0;
        foreach (var entity in remaining)
        {
            if (!matches(entity))
                continue;

            selected.Add(entity);
            count += _stackQuery.CompOrNull(entity)?.Count ?? 1;
            if (count >= amount)
                break;
        }

        if (count < amount)
            return false;

        remaining.ExceptWith(selected);
        return true;
    }
}
