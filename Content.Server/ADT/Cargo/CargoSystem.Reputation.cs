using System.Linq;
using Content.Server.ADT.Cargo;
using Content.Shared.ADT.Cargo.Prototypes;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.Database;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.Cargo.Systems;

public sealed partial class CargoSystem
{
    private (int Reward, float RiskBonus) GetCargoBountyReward(EntityUid station,
        CargoBountyPrototype bounty,
        ProtoId<CargoCorporationPrototype> corporation)
    {
        var component = EnsureComp<StationCargoReputationComponent>(station);
        if (!component.CorporationSettings.TryGetValue(corporation, out var settings) ||
            !float.IsFinite(settings.MinRiskBonus) || !float.IsFinite(settings.MaxRiskBonus))
            return (bounty.Reward, 0f);

        var min = Math.Max(0f, settings.MinRiskBonus);
        var max = Math.Max(min, settings.MaxRiskBonus);
        var bonus = _random.NextFloat(min, max);
        var reward = (int) Math.Clamp(Math.Round((double) bounty.Reward * (1d + bonus)), 0d, int.MaxValue);
        return (reward, bonus);
    }

    private void ApplyContractReputationPenalties(EntityUid station,
        ProtoId<CargoCorporationPrototype> corporation,
        int reputationReward)
    {
        var component = EnsureComp<StationCargoReputationComponent>(station);
        if (!component.CorporationSettings.TryGetValue(corporation, out var settings) ||
            !float.IsFinite(settings.ReputationPenaltyMultiplier) || settings.ReputationPenaltyMultiplier <= 0f)
            return;

        var penalty = (int) Math.Clamp(Math.Round((double) reputationReward * settings.ReputationPenaltyMultiplier), 0d, int.MaxValue);
        if (penalty == 0)
            return;

        foreach (var prototype in ProtoMan.EnumeratePrototypes<CargoCorporationPrototype>())
        {
            ProtoId<CargoCorporationPrototype> target = prototype.ID;
            if (target == corporation || settings.PenaltyExemptCorporations.Contains(target) ||
                !settings.PenalizeOtherCorporations && !settings.PenalizedCorporations.Contains(target))
                continue;

            TryChangeCargoReputation(station, target, -penalty);
        }
    }

    public int GetCorporationReputation(EntityUid station, ProtoId<CargoCorporationPrototype> corporation)
    {
        if (TryComp<StationCargoReputationComponent>(station, out var reputation) &&
            reputation.Reputation.TryGetValue(corporation, out var value))
            return value;

        return ProtoMan.Resolve(corporation, out var prototype) ? prototype.InitialReputation : 0;
    }

    private Dictionary<ProtoId<CargoCorporationPrototype>, int> GetCargoReputation(EntityUid station)
    {
        var result = new Dictionary<ProtoId<CargoCorporationPrototype>, int>();
        foreach (var corporation in ProtoMan.EnumeratePrototypes<CargoCorporationPrototype>())
            result[corporation.ID] = GetCorporationReputation(station, corporation.ID);

        return result;
    }

    public bool TryAddCargoReputation(EntityUid station, ProtoId<CargoCorporationPrototype> corporation, int amount)
    {
        if (!TryChangeCargoReputation(station, corporation, amount))
            return false;

        AdtUpdateBountyConsoles(station);
        return true;
    }

    private bool TryChangeCargoReputation(EntityUid station, ProtoId<CargoCorporationPrototype> corporation, int amount)
    {
        if (amount == 0 || !HasComp<ADTCargoBountyDatabaseComponent>(station) ||
            !ProtoMan.Resolve(corporation, out var prototype))
            return false;

        var oldReputation = GetCorporationReputation(station, corporation);
        var component = EnsureComp<StationCargoReputationComponent>(station);
        var maximum = prototype.MaxReputation;
        if (amount > 0)
        {
            foreach (var promotion in prototype.Promotions)
            {
                if (!component.CompletedPromotions.Contains(promotion.Bounty.Id))
                    maximum = Math.Min(maximum, prototype.GetPromotionThreshold(promotion));
            }
        }

        var newReputation = (int) Math.Clamp((long) oldReputation + amount, prototype.MinReputation,
            amount > 0 ? Math.Max(oldReputation, maximum) : prototype.MaxReputation);
        if (oldReputation == newReputation)
            return false;

        component.Reputation[corporation] = newReputation;
        AdtActivatePromotions(station, corporation, prototype, component);
        _adminLogger.Add(LogType.Action,
            LogImpact.Low,
            $"Cargo reputation with {corporation} on {ToPrettyString(station)} changed from {oldReputation} to {newReputation}");
        return true;
    }

    public bool CanOrderCorporateProduct(EntityUid station, CargoProductPrototype product)
    {
        if (!HasComp<ADTCargoBountyDatabaseComponent>(station) || product.Corporation is not { } corporation)
            return true;

        return ProtoMan.Resolve(corporation, out var prototype) &&
               GetCorporationLevel(station, corporation, prototype) >= product.RequiredReputationLevel;
    }

    public int GetCorporationLevel(EntityUid station, ProtoId<CargoCorporationPrototype> corporation,
        CargoCorporationPrototype? prototype = null)
    {
        if (prototype == null && !ProtoMan.Resolve(corporation, out prototype))
            return 0;

        return prototype.GetEffectiveLevel(GetCorporationReputation(station, corporation),
            CompOrNull<StationCargoReputationComponent>(station)?.CompletedPromotions);
    }

    private string GetCorporateProductRequirement(CargoProductPrototype product)
    {
        if (!ProtoMan.Resolve(product.Corporation, out var corporation))
            return Loc.GetString("cargo-console-invalid-product");

        return Loc.GetString("adt-cargo-reputation-locked",
            ("corporation", Loc.GetString(corporation.Name)),
            ("level", product.RequiredReputationLevel),
            ("reputation", corporation.GetThreshold(product.RequiredReputationLevel)));
    }

    private CargoBountyPrototype PickCorporateBounty(List<CargoBountyPrototype> pool, ADTCargoBountyDatabaseComponent database)
    {
        var activeCorporations = database.Bounties.Select(bounty => bounty.Corporation).ToHashSet();
        var hasUnrepresentedCorporation = ProtoMan.EnumeratePrototypes<CargoCorporationPrototype>()
            .Any(corporation => !activeCorporations.Contains(corporation.ID));
        var unrepresented = pool.Where(bounty => bounty.Corporation is { } corporation
            ? !activeCorporations.Contains(corporation)
            : hasUnrepresentedCorporation).ToList();
        return _random.Pick(unrepresented.Count > 0 ? unrepresented : pool);
    }

    private bool TryPickBountyCorporation(CargoBountyPrototype bounty,
        ADTCargoBountyDatabaseComponent database,
        out ProtoId<CargoCorporationPrototype> corporation)
    {
        if (bounty.Corporation is { } fixedCorporation)
        {
            corporation = fixedCorporation;
            return ProtoMan.Resolve(corporation, out _);
        }

        corporation = default;
        var corporations = ProtoMan.EnumeratePrototypes<CargoCorporationPrototype>().ToList();
        if (corporations.Count == 0)
            return false;

        var activeCorporations = database.Bounties.Select(data => data.Corporation).ToHashSet();
        var unrepresented = corporations.Where(candidate => !activeCorporations.Contains(candidate.ID)).ToList();
        corporation = _random.Pick(unrepresented.Count > 0 ? unrepresented : corporations).ID;
        return true;
    }
}
