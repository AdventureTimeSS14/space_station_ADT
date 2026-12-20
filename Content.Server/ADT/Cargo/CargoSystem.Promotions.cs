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

    private void AdtAcceptPromotion(EntityUid station, ADTCargoBountyData bounty)
    {
        if (bounty.PromotionId is not { } id)
            return;

        var reputation = EnsureComp<StationCargoReputationComponent>(station);
        reputation.PromotionContractBaselines.TryAdd(id, new(reputation.CompletedContracts));
    }

    private int AdtGetContractProgress(EntityUid station, ADTCargoBountyData bounty, CargoPromotionContracts requirement)
    {
        if (!bounty.Accepted || bounty.PromotionId is not { } id ||
            !TryComp<StationCargoReputationComponent>(station, out var reputation) ||
            !reputation.PromotionContractBaselines.TryGetValue(id, out var baseline))
            return 0;

        long progress = 0;
        foreach (var (corporation, completed) in reputation.CompletedContracts)
        {
            if (!requirement.ExcludedCorporations.Contains(corporation))
                progress += Math.Max(0, completed - baseline.GetValueOrDefault(corporation));
        }

        return (int) Math.Min(progress, int.MaxValue);
    }

    private void AdtRecordCompletedContract(EntityUid station, ADTCargoBountyData bounty)
    {
        if (!bounty.Accepted || bounty.IsPromotion)
            return;

        var reputation = EnsureComp<StationCargoReputationComponent>(station);
        var previous = reputation.CompletedContracts.GetValueOrDefault(bounty.Corporation);
        reputation.CompletedContracts[bounty.Corporation] = (int) Math.Min((long) previous + 1, int.MaxValue);
        var database = Comp<ADTCargoBountyDatabaseComponent>(station);
        for (var i = 0; i < database.Bounties.Count; i++)
        {
            var promotion = database.Bounties[i];
            if (!promotion.IsPromotion || !promotion.Accepted || !ProtoMan.Resolve(promotion.Bounty, out var prototype))
                continue;

            var progress = AdtGetContractRequirements(prototype.PromotionRequirement)
                .Select(requirement => AdtGetContractProgress(station, promotion, requirement)).DefaultIfEmpty().Max();
            if (promotion.ContractProgress == progress)
                continue;

            database.Bounties[i] = promotion with { ContractProgress = progress };
        }
    }

    private IEnumerable<CargoPromotionContracts> AdtGetContractRequirements(CargoPromotionRequirement? requirement)
    {
        if (requirement is CargoPromotionContracts contracts)
            yield return contracts;

        var children = requirement switch
        {
            CargoPromotionAll all => all.Requirements,
            CargoPromotionAny any => any.Requirements,
            _ => new List<CargoPromotionRequirement>(),
        };
        foreach (var child in children)
        foreach (var entry in AdtGetContractRequirements(child))
            yield return entry;
    }

    public bool AdtCheckPromotionRequirements(EntityUid station, ADTCargoBountyData bounty,
        HashSet<EntityUid> entities, out HashSet<EntityUid> used)
    {
        used = new();
        if (!bounty.IsPromotion || !bounty.Accepted || !ProtoMan.Resolve(bounty.Bounty, out var prototype) ||
            prototype.PromotionRequirement is not { } requirement)
            return false;

        var remaining = new HashSet<EntityUid>(entities);
        if (!AdtCheckPromotionRequirement(station, bounty, requirement, remaining))
            return false;

        used.UnionWith(entities.Except(remaining));
        return true;
    }

    private bool AdtCheckPromotionRequirement(EntityUid station, ADTCargoBountyData bounty,
        CargoPromotionRequirement requirement, HashSet<EntityUid> remaining)
    {
        switch (requirement)
        {
            case CargoPromotionAll all:
                return all.Requirements.Count > 0 && all.Requirements.All(child =>
                    AdtCheckPromotionRequirement(station, bounty, child, remaining));
            case CargoPromotionAny any:
                foreach (var child in any.Requirements)
                {
                    var branch = new HashSet<EntityUid>(remaining);
                    if (!AdtCheckPromotionRequirement(station, bounty, child, branch))
                        continue;

                    remaining.IntersectWith(branch);
                    return true;
                }

                return false;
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
            case CargoPromotionContracts contracts:
                return AdtGetContractProgress(station, bounty, contracts) >= contracts.Amount;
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
