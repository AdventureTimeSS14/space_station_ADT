using System.Linq;
using Content.Server.ADT.Cargo;
using Content.Server.Cargo.Components;
using Content.Server.Mech.Systems;
using Content.Shared.ADT.Cargo;
using Content.Shared.Cargo;
using Content.Shared.Cargo.Components;
using Content.Shared.Labels.EntitySystems;
using Content.Shared.Mech.Components;
using Content.Shared.Vehicle.Systems;
using Robust.Shared.GameObjects;

namespace Content.Server.Cargo.Systems;

public sealed partial class CargoSystem
{
    [Dependency] private VehicleSystem _cargoVehicles = default!;

    private EntityUid? _adtPalletStation;
    private readonly Dictionary<string, HashSet<EntityUid>> _adtPromotionDeliveries = new();
    private readonly Dictionary<string, (bool Complete, HashSet<EntityUid> Used)> _adtPromotionChecks = new();

    private bool AdtHasMechPilot(EntityUid uid)
    {
        if (!HasComp<MechComponent>(uid))
            return false;

        return _cargoVehicles.GetOperatorOrNull(uid) != null ||
            _container.TryGetContainer(uid, "mech-pilot-slot", out var pilots) && pilots.ContainedEntities.Count > 0 ||
            _container.TryGetContainer(uid, MechCockpitSystem.SeatSlotId, out var passengers) && passengers.ContainedEntities.Count > 0;
    }

    private bool AdtContainsMechPilot(EntityUid uid)
    {
        if (AdtHasMechPilot(uid))
            return true;

        var children = Transform(uid).ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            if (AdtContainsMechPilot(child))
                return true;
        }

        return false;
    }

    private bool AdtCanSellMech(EntityUid uid)
    {
        if (!HasComp<MechComponent>(uid))
            return true;

        return !AdtHasMechPilot(uid) && AdtHasMechManifest(uid, _adtPalletStation) && AdtIsBountyComplete(uid, out _);
    }

    private bool AdtCanSellBounty(EntityUid uid)
    {
        if (!AdtTryGetBountyLabel(uid, out var label))
            return !TryGetBountyLabel(uid, out _, out _) || IsBountyComplete(uid, out _);

        if (_adtPalletStation is not { } station || label.AssociatedStationId != station ||
            !AdtTryGetBountyForLabel(station, label, out var bounty))
            return false;

        if (!bounty.Value.IsPromotion)
            return AdtIsBountyComplete(uid, bounty.Value);

        if (_adtPromotionDeliveries.TryGetValue(label.Id, out var delivery) && delivery.Contains(uid))
            return AdtCheckPromotionDelivery(station, label.Id, delivery, out _);

        return AdtIsBountyComplete(uid, bounty.Value);
    }

    private bool AdtHasMechManifest(EntityUid uid, EntityUid? station)
    {
        return station is { } owningStation && AdtTryGetBountyLabel(uid, out var label) &&
            AdtTryGetBountyForLabel(owningStation, label, out _) &&
            _container.TryGetContainer(uid, LabelSystem.ContainerName, out var container) &&
            container.ContainedEntities.Any(paper => AdtHasPrototype(paper, AdtBountyManifestPrototype));
    }

    private bool AdtContainsInvalidMechManifest(EntityUid uid, EntityUid station)
    {
        if (HasComp<MechComponent>(uid) && !AdtHasMechManifest(uid, station))
            return true;

        var children = Transform(uid).ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            if (AdtContainsInvalidMechManifest(child, station))
                return true;
        }

        return false;
    }

    private void AdtPreparePromotionDeliveries(EntityUid gridUid)
    {
        _adtPromotionDeliveries.Clear();
        _adtPromotionChecks.Clear();
        _adtPalletStation = _station.GetOwningStation(gridUid);
        if (_adtPalletStation is not { } station)
            return;

        var entities = new HashSet<EntityUid>();
        foreach (var (pallet, _, _) in GetCargoPallets(gridUid, BuySellType.Sell))
            _lookup.GetEntitiesIntersecting(pallet, entities, LookupFlags.Dynamic | LookupFlags.Sundries);

        foreach (var entity in entities)
        {
            if (Transform(entity).Anchored || _cargoSellBlacklistQuery.HasComponent(entity) ||
                AdtContainsMechPilot(entity) || !AdtTryGetBountyLabel(entity, out var label) ||
                !AdtTryGetBountyForLabel(station, label, out var bounty) ||
                !bounty.Value.IsPromotion || !bounty.Value.Accepted)
                continue;

            if (!_adtPromotionDeliveries.TryGetValue(label.Id, out var delivery))
                _adtPromotionDeliveries[label.Id] = delivery = new();
            delivery.Add(entity);
        }

        bool removed;
        do
        {
            removed = false;
            foreach (var (id, delivery) in _adtPromotionDeliveries)
            {
                foreach (var entity in delivery.ToArray())
                {
                    if (CanSell(entity))
                        continue;

                    removed |= delivery.Remove(entity);
                    _adtPromotionChecks.Remove(id);
                }
            }
        } while (removed);

        foreach (var (id, delivery) in _adtPromotionDeliveries)
            AdtCheckPromotionDelivery(station, id, delivery, out _);
    }

    private HashSet<EntityUid> AdtGetPromotionEntities(IEnumerable<EntityUid> delivery)
    {
        var entities = new HashSet<EntityUid>();
        foreach (var entity in delivery)
            entities.UnionWith(GetBountyEntities(entity));
        return entities;
    }

    private bool AdtCheckPromotionDelivery(EntityUid station, string id, HashSet<EntityUid> delivery,
        out HashSet<EntityUid> used)
    {
        if (_adtPromotionChecks.TryGetValue(id, out var cached))
        {
            used = cached.Used;
            return cached.Complete;
        }

        used = new();
        var complete = AdtTryGetBountyFromId(station, id, out var bounty) &&
            bounty.Value.IsPromotion &&
            AdtCheckPromotionRequirements(station, bounty.Value, AdtGetPromotionEntities(delivery), out used);
        _adtPromotionChecks[id] = (complete, used);
        return complete;
    }

    private bool AdtIsPromotionDelivery(EntityUid uid)
    {
        return _adtPalletStation is { } station && AdtTryGetBountyLabel(uid, out var label) &&
            label.AssociatedStationId == station && _adtPromotionDeliveries.TryGetValue(label.Id, out var delivery) &&
            delivery.Contains(uid) && AdtCheckPromotionDelivery(station, label.Id, delivery, out _);
    }

    private void AdtPricePromotionDeliveries(List<(EntityUid Ent, OverrideSellComponent? Sell, double Price)> pending)
    {
        if (_adtPalletStation is not { } station)
            return;

        foreach (var (id, delivery) in _adtPromotionDeliveries)
        {
            var indices = Enumerable.Range(0, pending.Count).Where(i => delivery.Contains(pending[i].Ent)).ToList();
            if (indices.Count == 0 || !AdtCheckPromotionDelivery(station, id, delivery, out _))
                continue;

            if (!AdtTryGetBountyFromId(station, id, out var bounty))
                continue;

            var share = bounty.Value.Reward / indices.Count;
            for (var i = 0; i < indices.Count; i++)
            {
                var index = indices[i];
                var (entity, sell, _) = pending[index];
                pending[index] = (entity, sell, share + (i == 0 ? bounty.Value.Reward % indices.Count : 0));
            }
        }
    }

    private void AdtClearPromotionDeliveries()
    {
        _adtPromotionDeliveries.Clear();
        _adtPromotionChecks.Clear();
        _adtPalletStation = null;
    }
}
