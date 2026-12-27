using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Server.ADT.Cargo;
using Content.Server.Cargo.Components;
using Content.Shared.ADT.Cargo;
using Content.Shared.Cargo;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.Database;
using Content.Shared.Labels.EntitySystems;
using Content.Shared.Paper;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server.Cargo.Systems;

public sealed partial class CargoSystem
{
    private bool AdtTryPrintBountyLabel(EntityUid console, EntityUid station, ADTCargoBountyData bounty, EntProtoId labelPrototype)
    {
        if (!ProtoMan.Resolve(bounty.Bounty, out _) || !ProtoMan.Resolve(labelPrototype, out _))
            return false;

        var label = Spawn(labelPrototype, Transform(console).Coordinates);
        if (!TryComp<PaperComponent>(label, out var paper) ||
            !HasComp<CargoBountyLabelComponent>(label) && !HasComp<ADTCargoBountyLabelComponent>(label))
        {
            QueueDel(label);
            return false;
        }

        AdtSetupBountyLabel(label, station, bounty, paper);
        return true;
    }

    public void AdtSetupBountyLabel(EntityUid uid, EntityUid station, ADTCargoBountyData bounty,
        PaperComponent? paper = null, ADTCargoBountyLabelComponent? label = null)
    {
        if (!Resolve(uid, ref paper) || !ProtoMan.Resolve(bounty.Bounty, out var prototype))
            return;

        RemComp<CargoBountyLabelComponent>(uid);
        label ??= EnsureComp<ADTCargoBountyLabelComponent>(uid);
        label.Id = bounty.Id;
        label.InstanceId = bounty.InstanceId;
        label.AssociatedStationId = station;

        var message = new FormattedMessage();
        message.AddMarkupOrThrow(Loc.GetString("bounty-manifest-header", ("id", bounty.Id)));
        message.PushNewline();
        message.AddMarkupOrThrow(Loc.GetString("bounty-manifest-list-start"));
        message.PushNewline();
        if (bounty.IsPromotion)
        {
            message.AddMarkupOrThrow(Loc.GetString(prototype.Description));
            message.PushNewline();
        }
        foreach (var entry in prototype.Entries)
        {
            message.AddMarkupOrThrow($"- {Loc.GetString("bounty-console-manifest-entry",
                ("amount", entry.Amount), ("item", Loc.GetString(entry.Name)))}");
            message.PushNewline();
        }
        message.AddMarkupOrThrow(Loc.GetString("bounty-console-manifest-reward", ("reward", bounty.Reward)));
        _paperSystem.SetContent((uid, paper), message.ToMarkup());
    }

    private bool AdtTryGetBountyLabel(EntityUid container,
        [NotNullWhen(true)] out ADTCargoBountyLabelComponent? label)
    {
        label = null;
        if (!_container.TryGetContainer(container, LabelSystem.ContainerName, out var labelContainer) ||
            labelContainer.ContainedEntities.FirstOrNull() is not { } labelUid)
            return false;

        return TryComp(labelUid, out label);
    }

    private bool AdtIsBountyLabel(EntityUid uid)
    {
        return HasComp<ADTCargoBountyLabelComponent>(uid);
    }

    private static bool AdtLabelMatchesBounty(ADTCargoBountyLabelComponent label, ADTCargoBountyData bounty)
    {
        return label.Id == bounty.Id && label.InstanceId == bounty.InstanceId;
    }

    private bool AdtTryGetBountyForLabel(EntityUid station,
        ADTCargoBountyLabelComponent label,
        [NotNullWhen(true)] out ADTCargoBountyData? bounty,
        ADTCargoBountyDatabaseComponent? database = null)
    {
        bounty = null;
        if (label.AssociatedStationId != station ||
            !AdtTryGetBountyFromId(station, label.Id, out bounty, database) ||
            bounty.Value.InstanceId != label.InstanceId)
        {
            bounty = null;
            return false;
        }

        return true;
    }

    public bool AdtIsBountyComplete(EntityUid container, out HashSet<EntityUid> bountyEntities)
    {
        bountyEntities = new();
        return AdtTryGetBountyLabel(container, out var label) && label.AssociatedStationId is { } station &&
               AdtTryGetBountyForLabel(station, label, out var bounty) &&
               AdtIsBountyComplete(container, bounty.Value, out bountyEntities);
    }

    public bool AdtIsBountyComplete(EntityUid container, ADTCargoBountyData bounty)
    {
        return AdtIsBountyComplete(container, bounty, out _);
    }

    public bool AdtIsBountyComplete(EntityUid container, ADTCargoBountyData bounty, out HashSet<EntityUid> bountyEntities)
    {
        bountyEntities = new();
        if (bounty.IsPromotion)
        {
            if (!AdtTryGetBountyLabel(container, out var label) || !AdtLabelMatchesBounty(label, bounty) ||
                label.AssociatedStationId is not { } station || AdtContainsMechPilot(container))
                return false;

            var entities = _adtPalletStation == station && _adtPromotionDeliveries.TryGetValue(bounty.Id, out var delivery) &&
                delivery.Contains(container)
                ? AdtGetPromotionEntities(delivery)
                : GetBountyEntities(container);
            return AdtCheckPromotionRequirements(station, bounty, entities, out bountyEntities);
        }

        if (!bounty.Accepted ||
            AdtTryGetBountyLabel(container, out var attachedLabel) && !AdtLabelMatchesBounty(attachedLabel, bounty))
            return false;

        return !AdtIsBountyExpired(bounty) && ProtoMan.Resolve(bounty.Bounty, out var prototype) &&
               IsBountyComplete(container, prototype.Entries, out bountyEntities);
    }

    private void AdtOnGetBountyPrice(EntityUid uid, ADTCargoBountyLabelComponent component, ref PriceCalculationEvent args)
    {
        if (args.Handled || component.Calculating ||
            !_container.TryGetContainingContainer((uid, null, null), out var container) || container.ID != LabelSystem.ContainerName ||
            component.AssociatedStationId is not { } station ||
            !TryComp<ADTCargoBountyDatabaseComponent>(station, out var database) ||
            database.CheckedBounties.Contains(component.Id) ||
            !AdtTryGetBountyForLabel(station, component, out var bounty, database) ||
            bounty.Value.IsPromotion ||
            !AdtIsBountyComplete(container.Owner, bounty.Value))
            return;

        database.CheckedBounties.Add(component.Id);
        args.Handled = true;
        component.Calculating = true;
        args.Price = bounty.Value.Reward - _pricing.GetPrice(container.Owner) + _pricing.GetPrice(uid);
        component.Calculating = false;
    }

    private void AdtResetBountyPricing()
    {
        var query = EntityQueryEnumerator<ADTCargoBountyDatabaseComponent>();
        while (query.MoveNext(out var database))
        {
            database.CheckedBounties.Clear();
        }
    }

    private void AdtOnBountySold(ref EntitySoldEvent args)
    {
        var soldStation = args.Station;
        var changedStations = new HashSet<EntityUid>();

        var deliveries = new Dictionary<string, HashSet<EntityUid>>();
        foreach (var sold in args.Sold)
        {
            if (!AdtTryGetBountyLabel(sold, out var label) || label.AssociatedStationId != args.Station ||
                !AdtTryGetBountyForLabel(args.Station, label, out var bounty) || !bounty.Value.IsPromotion)
                continue;

            if (!deliveries.TryGetValue(label.Id, out var delivery))
                deliveries[label.Id] = delivery = new();
            delivery.Add(sold);
        }

        foreach (var (id, delivery) in deliveries)
        {
            if (!AdtTryGetBountyFromId(args.Station, id, out var bounty) || !bounty.Value.IsPromotion ||
                delivery.Any(entity => AdtContainsMechPilot(entity) || AdtContainsInvalidMechManifest(entity, soldStation)) ||
                !AdtCheckPromotionRequirements(args.Station, bounty.Value, AdtGetPromotionEntities(delivery), out _) ||
                !AdtTryRemoveBounty(args.Station, bounty.Value, false, null, false, true))
                continue;

            changedStations.Add(args.Station);
        }

        foreach (var sold in args.Sold)
        {
            if (!AdtTryGetBountyLabel(sold, out var label) || label.AssociatedStationId is not { } station ||
                station != args.Station || !AdtTryGetBountyForLabel(station, label, out var bounty) ||
                bounty.Value.IsPromotion || AdtContainsMechPilot(sold) || AdtContainsInvalidMechManifest(sold, station) ||
                !AdtIsBountyComplete(sold, bounty.Value) ||
                !AdtTryRemoveBounty(station, bounty.Value, false, null, false))
                continue;

            changedStations.Add(station);
            _adminLogger.Add(LogType.Action, LogImpact.Low,
                $"Corporate bounty \"{bounty.Value.Bounty}\" (id:{bounty.Value.Id}) was fulfilled");
        }

        foreach (var station in changedStations)
        {
            AdtFillBountyDatabase(station);
        }
    }
}
