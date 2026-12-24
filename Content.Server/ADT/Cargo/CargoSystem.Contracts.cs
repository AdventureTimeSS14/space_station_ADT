using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Server.ADT.Cargo;
using Content.Server.Cargo.Components;
using Content.Shared.ADT.Cargo;
using Content.Shared.ADT.Cargo.Components;
using Content.Shared.ADT.Cargo.Prototypes;
using Content.Shared.Cargo;
using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.Database;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.Cargo.Systems;

public sealed partial class CargoSystem
{
    private void AdtInitializeCargoContracts()
    {
        AdtInitializeBountyCartridge();
        SubscribeLocalEvent<ADTCargoBountyDatabaseComponent, MapInitEvent>(AdtOnBountyDatabaseMapInit);
        SubscribeLocalEvent<ADTCargoBountyConsoleComponent, BoundUIOpenedEvent>(AdtOnBountyConsoleOpened);
        SubscribeLocalEvent<ADTCargoBountyConsoleComponent, ADTBountyAcceptMessage>(AdtOnAcceptBountyMessage);
        SubscribeLocalEvent<ADTCargoBountyConsoleComponent, ADTBountyPrintLabelMessage>(AdtOnPrintBountyMessage);
        SubscribeLocalEvent<ADTCargoBountyConsoleComponent, ADTBountyFreezeMessage>(AdtOnFreezeBountyMessage);
        SubscribeLocalEvent<CargoOrderConsoleComponent, ADTBountyPrintLabelMessage>(AdtOnReprintSupplyBountyMessage);
        SubscribeLocalEvent<CargoOrderConsoleComponent, ADTBountyFreezeMessage>(AdtOnFreezeSupplyBountyMessage);
        SubscribeLocalEvent<ADTCargoBountyLabelComponent, PriceCalculationEvent>(AdtOnGetBountyPrice);
        SubscribeLocalEvent<ADTCargoBountyDatabaseComponent, EntityTerminatingEvent>(AdtOnBountyDatabaseTerminating);
        SubscribeLocalEvent<StationCargoBountyDatabaseComponent, EntityTerminatingEvent>(AdtOnStationBountyDatabaseTerminating);
    }

    private void AdtOnBountyDatabaseTerminating(EntityUid uid, ADTCargoBountyDatabaseComponent component, EntityTerminatingEvent args)
    {
        AdtReleaseBountyIdentifiers(component.Bounties);
    }

    private void AdtOnStationBountyDatabaseTerminating(EntityUid uid, StationCargoBountyDatabaseComponent component, EntityTerminatingEvent args)
    {
        AdtReleaseBountyIdentifiers(component.Bounties);
    }

    private void AdtReleaseBountyIdentifiers(IEnumerable<ADTCargoBountyData> bounties)
    {
        var released = false;
        foreach (var bounty in bounties)
        {
            if (!bounty.IsPromotion)
                released |= AdtTryReleaseBountyIdentifier(bounty.Bounty, bounty.Id);
        }
        if (released)
            AdtRefillVanillaBounties();
    }

    private void AdtReleaseBountyIdentifiers(IEnumerable<CargoBountyData> bounties)
    {
        var released = false;
        foreach (var bounty in bounties)
            released |= AdtTryReleaseBountyIdentifier(bounty.Bounty, bounty.Id);
        if (released)
            AdtRefillVanillaBounties();
    }

    private void AdtRefillVanillaBounties()
    {
        var query = EntityQueryEnumerator<StationCargoBountyDatabaseComponent>();
        while (query.MoveNext(out var station, out var database))
        {
            if (database.Bounties.Count >= database.MaxBounties || TerminatingOrDeleted(station))
                continue;

            FillBountyDatabase(station, database);
        }
    }

    private void AdtReleaseBountyIdentifier(ADTCargoBountyData bounty)
    {
        if (!bounty.IsPromotion)
            AdtReleaseBountyIdentifier(bounty.Bounty, bounty.Id);
    }

    private void AdtReleaseBountyIdentifier(CargoBountyData bounty)
    {
        AdtReleaseBountyIdentifier(bounty.Bounty, bounty.Id);
    }

    private void AdtReleaseBountyIdentifier(ProtoId<CargoBountyPrototype> prototypeId, string id)
    {
        if (AdtTryReleaseBountyIdentifier(prototypeId, id))
            AdtRefillVanillaBounties();
    }

    private bool AdtTryReleaseBountyIdentifier(ProtoId<CargoBountyPrototype> prototypeId, string id)
    {
        if (!ProtoMan.TryIndex(prototypeId, out var prototype))
            return false;

        var prefix = prototype.IdPrefix;
        if (!id.StartsWith(prefix, StringComparison.Ordinal) ||
            !int.TryParse(id.AsSpan(prefix.Length), out var identifier) ||
            !_nameIdentifier.CurrentIds.TryGetValue(BountyNameIdentifierGroup.Id, out var available) ||
            !ProtoMan.TryIndex(BountyNameIdentifierGroup, out var group) ||
            identifier < group.MinValue || identifier > group.MaxValue ||
            available.Contains(identifier))
            return false;

        available.Insert(0, identifier);
        return true;
    }

    private void AdtOnBountyDatabaseMapInit(EntityUid uid, ADTCargoBountyDatabaseComponent component, MapInitEvent args)
    {
        AdtFillBountyDatabase(uid, component);
    }

    public void AdtFillBountyDatabase(EntityUid station, ADTCargoBountyDatabaseComponent? database = null)
    {
        if (!Resolve(station, ref database))
            return;

        AdtFillBounties((station, database));
        AdtUpdateBountyConsoles(station);
    }

    private void AdtFillBounties(Entity<ADTCargoBountyDatabaseComponent> station)
    {
        AdtRestorePromotions(station);
        if (station.Comp.Bounties.Count(bounty => !bounty.IsPromotion) >= station.Comp.MaxBounties)
            return;

        var allBounties = AdtGetBountyPool(station.Comp);
        while (station.Comp.Bounties.Count(bounty => !bounty.IsPromotion) < station.Comp.MaxBounties && AdtTryAddBounty(station, allBounties))
        {
        }
    }

    private List<CargoBountyPrototype> AdtGetBountyPool(ADTCargoBountyDatabaseComponent database)
    {
        return ProtoMan.EnumeratePrototypes<CargoBountyPrototype>()
            .Where(prototype => prototype.Group == database.Group && prototype.PromotionRequirement == null).ToList();
    }

    public void AdtRerollBountyDatabase(Entity<ADTCargoBountyDatabaseComponent?> station)
    {
        if (!Resolve(station, ref station.Comp))
            return;

        var removed = new List<ADTCargoBountyData>();
        for (var i = station.Comp.Bounties.Count - 1; i >= 0; i--)
        {
            var bounty = station.Comp.Bounties[i];
            if (bounty.IsPromotion)
                continue;

            station.Comp.Bounties.RemoveAt(i);
            removed.Add(bounty);
        }
        AdtReleaseBountyIdentifiers(removed);

        AdtFillBountyDatabase(station, station.Comp);
    }

    public bool AdtTryAddBounty(EntityUid station, ADTCargoBountyDatabaseComponent? database = null)
    {
        if (!Resolve(station, ref database) || database.Bounties.Count(bounty => !bounty.IsPromotion) >= database.MaxBounties ||
            !AdtTryAddBounty((station, database), AdtGetBountyPool(database)))
            return false;

        AdtUpdateBountyConsoles(station);
        return true;
    }

    private bool AdtTryAddBounty(Entity<ADTCargoBountyDatabaseComponent> station, List<CargoBountyPrototype> allBounties)
    {
        var available = allBounties.Where(prototype => station.Comp.Bounties.All(bounty => bounty.Bounty != prototype.ID)).ToList();
        var pool = available.Count > 0 ? available : allBounties;
        return pool.Count > 0 && AdtTryAddBounty(station, PickCorporateBounty(pool, station.Comp));
    }

    public bool AdtTryAddBounty(EntityUid station, string bountyId, ADTCargoBountyDatabaseComponent? database = null)
    {
        return ProtoMan.TryIndex<CargoBountyPrototype>(bountyId, out var bounty) && AdtTryAddBounty(station, bounty, database);
    }

    public bool AdtTryAddBounty(EntityUid station, CargoBountyPrototype prototype, ADTCargoBountyDatabaseComponent? database = null)
    {
        if (!Resolve(station, ref database) || !AdtTryAddBounty((station, database), prototype))
            return false;

        AdtUpdateBountyConsoles(station);
        return true;
    }

    private bool AdtTryAddBounty(Entity<ADTCargoBountyDatabaseComponent> station, CargoBountyPrototype prototype)
    {
        var database = station.Comp;
        if (prototype.PromotionRequirement != null || database.Bounties.Count(bounty => !bounty.IsPromotion) >= database.MaxBounties ||
            !TryPickBountyCorporation(prototype, database, out var corporation) ||
            !AdtTryCreateBounty(station, prototype, corporation, database, out var bounty))
            return false;

        database.Bounties.Add(bounty);
        database.TotalBounties++;
        _adminLogger.Add(LogType.Action, LogImpact.Low,
            $"Added corporate bounty \"{prototype.ID}\" (id:{bounty.Id}) to station {ToPrettyString(station)}");
        return true;
    }

    private bool AdtTryCreateBounty(EntityUid station,
        CargoBountyPrototype prototype,
        ProtoId<CargoCorporationPrototype> corporation,
        ADTCargoBountyDatabaseComponent database,
        out ADTCargoBountyData bounty)
    {
        _nameIdentifier.GenerateUniqueNameModifier(BountyNameIdentifierGroup, out var randomVal);
        if (randomVal < 0)
        {
            bounty = default;
            Log.Warning("Failed to create corporate bounty because the {Group} identifier pool is exhausted.",
                BountyNameIdentifierGroup.Id);
            return false;
        }

        var timeMinutes = _random.Next(BountyMinTimeMinutes, BountyMaxTimeMinutes + 1);
        var timeLimit = TimeSpan.FromMinutes(timeMinutes);
        var (reward, riskBonus) = GetCargoBountyReward(prototype, timeMinutes);
        var (reputationMin, reputationMax) = GetCargoBountyReputationRange(timeMinutes);
        bounty = new ADTCargoBountyData(prototype, randomVal, corporation)
        {
            Reward = reward,
            RiskBonus = riskBonus,
            ReputationReward = _random.Next(reputationMin, reputationMax + 1),
            TimeLimit = timeLimit,
            CompletionDeadline = Timing.CurTime + timeLimit,
        };
        var id = bounty.Id;
        if (database.Bounties.All(existing => existing.Id != id))
            return true;

        AdtReleaseBountyIdentifier(bounty);
        Log.Error("Failed to add corporate bounty {ID} because another one with the same ID already existed!", bounty.Id);
        return false;
    }

    public bool AdtTryGetBountyFromId(EntityUid station,
        string id,
        [NotNullWhen(true)] out ADTCargoBountyData? bounty,
        ADTCargoBountyDatabaseComponent? database = null)
    {
        bounty = null;
        if (!Resolve(station, ref database))
            return false;

        foreach (var candidate in database.Bounties)
        {
            if (candidate.Id != id)
                continue;

            bounty = candidate;
            return true;
        }

        return false;
    }

    public bool AdtTryRemoveBounty(Entity<ADTCargoBountyDatabaseComponent?> station,
        string bountyId,
        bool skipped,
        EntityUid? actor = null)
    {
        return AdtTryGetBountyFromId(station, bountyId, out var bounty, station.Comp) &&
               AdtTryRemoveBounty(station, bounty.Value, skipped, actor);
    }

    public bool AdtTryRemoveBounty(Entity<ADTCargoBountyDatabaseComponent?> station,
        ADTCargoBountyData data,
        bool skipped,
        EntityUid? actor = null)
    {
        return AdtTryRemoveBounty(station, data, skipped, actor, true);
    }

    private bool AdtTryRemoveBounty(Entity<ADTCargoBountyDatabaseComponent?> station,
        ADTCargoBountyData data,
        bool skipped,
        EntityUid? actor,
        bool updateConsoles,
        bool promotionValidated = false)
    {
        if (!Resolve(station, ref station.Comp) || !AdtTryGetBountyFromId(station, data.Id, out var active, station.Comp) ||
            active.Value.InstanceId != data.InstanceId)
            return false;

        if (active.Value.IsPromotion && (skipped || !promotionValidated))
            return false;

        var expired = AdtIsBountyExpired(active.Value);
        if (expired && !active.Value.Accepted)
        {
            if (!AdtRemoveExpiredUnacceptedBounty((station.Owner, station.Comp), active.Value))
                return false;

            AdtFillBounties((station.Owner, station.Comp));
            if (updateConsoles)
                AdtUpdateBountyConsoles(station);
            return false;
        }

        var result = expired
            ? ADTCargoBountyHistoryData.BountyResult.Failed
            : skipped ? ADTCargoBountyHistoryData.BountyResult.Skipped : ADTCargoBountyHistoryData.BountyResult.Completed;
        if (!AdtTryFinishBounty((station.Owner, station.Comp), active.Value, result, actor))
            return false;

        if (expired)
            AdtFillBounties((station.Owner, station.Comp));
        if (updateConsoles || expired)
            AdtUpdateBountyConsoles(station);

        return !expired;
    }

    private bool AdtIsBountyExpired(ADTCargoBountyData bounty)
    {
        return !bounty.IsPromotion && bounty.CompletionDeadline is { } deadline && Timing.CurTime >= deadline;
    }

    private bool AdtRemoveExpiredUnacceptedBounty(Entity<ADTCargoBountyDatabaseComponent> station, ADTCargoBountyData data)
    {
        var index = station.Comp.Bounties.FindIndex(bounty => bounty.Id == data.Id && bounty.InstanceId == data.InstanceId);
        if (index < 0)
            return false;

        var bounty = station.Comp.Bounties[index];
        station.Comp.Bounties.RemoveAt(index);
        AdtReleaseBountyIdentifier(bounty);
        return true;
    }

    private bool AdtTryFreezeBounty(Entity<ADTCargoBountyDatabaseComponent> station, ADTCargoBountyData data)
    {
        var index = station.Comp.Bounties.FindIndex(bounty => bounty.Id == data.Id && bounty.InstanceId == data.InstanceId);
        if (index < 0)
            return false;

        var bounty = station.Comp.Bounties[index];
        if (bounty.IsPromotion || AdtIsBountyExpired(bounty))
            return false;

        var deadline = bounty.CompletionDeadline ?? Timing.CurTime;
        station.Comp.Bounties[index] = bounty with { CompletionDeadline = deadline + station.Comp.FreezeDuration };
        return true;
    }

    private bool AdtTryFinishBounty(Entity<ADTCargoBountyDatabaseComponent> station,
        ADTCargoBountyData data,
        ADTCargoBountyHistoryData.BountyResult result,
        EntityUid? actor = null)
    {
        var index = station.Comp.Bounties.FindIndex(bounty => bounty.Id == data.Id && bounty.InstanceId == data.InstanceId);
        if (index < 0)
            return false;

        var bounty = station.Comp.Bounties[index];
        if (result == ADTCargoBountyHistoryData.BountyResult.Completed && !bounty.Accepted)
            return false;

        if (bounty.PromotionId is { } promotionId)
        {
            if (result != ADTCargoBountyHistoryData.BountyResult.Completed || !bounty.Accepted)
                return false;

            var reputation = EnsureComp<StationCargoReputationComponent>(station);
            if (!reputation.CompletedPromotions.Add(promotionId))
                return false;

            reputation.ActivatedPromotions.Remove(promotionId);
            reputation.PromotionContractBaselines.Remove(promotionId);
        }

        var oldReputation = GetCorporationReputation(station.Owner, bounty.Corporation);
        station.Comp.Bounties.RemoveAt(index);
        AdtReleaseBountyIdentifier(bounty);
        var reward = Math.Max(0, bounty.ReputationReward);
        var change = result == ADTCargoBountyHistoryData.BountyResult.Completed ? reward : bounty.Accepted ? -reward : 0;
        TryChangeCargoReputation(station.Owner, bounty.Corporation, change);
        if (result == ADTCargoBountyHistoryData.BountyResult.Completed && !bounty.IsPromotion)
        {
            ApplyContractReputationPenalties(station.Owner, bounty.Corporation, reward);
            AdtRecordCompletedContract(station.Owner, bounty);
        }

        var actorName = actor is { } user ? _identity.GetIdentityShortInfo(user, station.Owner) : null;
        station.Comp.History.Add(new ADTCargoBountyHistoryData(bounty, result, Timing.CurTime, actorName)
        {
            ReputationChange = GetCorporationReputation(station.Owner, bounty.Corporation) - oldReputation,
        });
        return true;
    }

    private void AdtUpdateCargoContracts()
    {
        var query = EntityQueryEnumerator<ADTCargoBountyDatabaseComponent>();
        while (query.MoveNext(out var station, out var database))
        {
            database.CheckedBounties.Clear();
            var expiredAny = false;
            for (var i = database.Bounties.Count - 1; i >= 0; i--)
            {
                var bounty = database.Bounties[i];
                if (!AdtIsBountyExpired(bounty))
                    continue;

                if (bounty.Accepted)
                {
                    if (AdtTryFinishBounty((station, database), bounty, ADTCargoBountyHistoryData.BountyResult.Failed))
                        expiredAny = true;
                }
                else if (AdtRemoveExpiredUnacceptedBounty((station, database), bounty))
                    expiredAny = true;
            }

            if (expiredAny)
                AdtFillBountyDatabase(station, database);
        }
    }
}
