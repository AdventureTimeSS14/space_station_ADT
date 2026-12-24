using System.Linq;
using Content.Server.ADT.Cargo;
using Content.Shared.Access.Components;
using Content.Shared.ADT.Cargo;
using Content.Shared.ADT.Cargo.Components;
using Content.Shared.Cargo.Components;
using Robust.Shared.Prototypes;

namespace Content.Server.Cargo.Systems;

public sealed partial class CargoSystem
{
    private static readonly EntProtoId AdtBountyManifestPrototype = "PaperCargoBountyManifest";

    private ADTCargoBountyConsoleState AdtGetBountyConsoleState(EntityUid station, ADTCargoBountyDatabaseComponent database)
    {
        return new ADTCargoBountyConsoleState(GetNetEntity(station), database.Bounties.ToList(),
            database.History.ToList(), database.NextFreezeTime);
    }

    private void AdtOnBountyConsoleOpened(EntityUid uid, ADTCargoBountyConsoleComponent component, BoundUIOpenedEvent args)
    {
        if (args.UiKey is not ADTCargoBountyConsoleUiKey.Key || _station.GetOwningStation(uid) is not { } station ||
            !TryComp<ADTCargoBountyDatabaseComponent>(station, out var database))
            return;

        _uiSystem.SetUiState(uid, ADTCargoBountyConsoleUiKey.Key, AdtGetBountyConsoleState(station, database));
    }

    private void AdtOnAcceptBountyMessage(EntityUid uid, ADTCargoBountyConsoleComponent component, ADTBountyAcceptMessage args)
    {
        if (args.UiKey is not ADTCargoBountyConsoleUiKey.Key || !AdtCanUseBountyConsole(uid, args.Actor) ||
            Timing.CurTime < component.NextPrintTime || _station.GetOwningStation(uid) is not { } station ||
            !TryComp<ADTCargoBountyDatabaseComponent>(station, out var database))
            return;

        var index = database.Bounties.FindIndex(bounty => bounty.Id == args.BountyId &&
            bounty.InstanceId == args.InstanceId && !bounty.Accepted);
        if (index < 0)
            return;

        var bounty = database.Bounties[index];
        if (AdtIsBountyExpired(bounty))
            return;

        var accepted = bounty with
        {
            Accepted = true,
            CompletionDeadline = bounty.IsPromotion ? null : bounty.CompletionDeadline ?? Timing.CurTime + bounty.TimeLimit,
        };
        if (!AdtTryPrintBountyLabel(uid, station, accepted, component.BountyLabelId))
            return;

        database.Bounties[index] = accepted;
        AdtAcceptPromotion(station, accepted);
        component.NextPrintTime = Timing.CurTime + component.PrintDelay;
        _audio.PlayPvs(component.PrintSound, uid);
        AdtUpdateBountyConsoles(station);
    }

    private void AdtOnPrintBountyMessage(EntityUid uid, ADTCargoBountyConsoleComponent component, ADTBountyPrintLabelMessage args)
    {
        if (args.UiKey is not ADTCargoBountyConsoleUiKey.Key || !AdtCanUseBountyConsole(uid, args.Actor) ||
            Timing.CurTime < component.NextPrintTime || _station.GetOwningStation(uid) is not { } station ||
            args.Station != GetNetEntity(station) ||
            !AdtTryGetBountyFromId(station, args.BountyId, out var bounty) ||
            bounty.Value.InstanceId != args.InstanceId || !bounty.Value.Accepted ||
            bounty.Value.PromotionId != args.PromotionId ||
            AdtIsBountyExpired(bounty.Value) || !AdtTryPrintBountyLabel(uid, station, bounty.Value, component.BountyLabelId))
            return;

        component.NextPrintTime = Timing.CurTime + component.PrintDelay;
        _audio.PlayPvs(component.PrintSound, uid);
    }

    private void AdtOnFreezeBountyMessage(EntityUid uid, ADTCargoBountyConsoleComponent component, ADTBountyFreezeMessage args)
    {
        if (args.UiKey is not ADTCargoBountyConsoleUiKey.Key || !AdtCanUseBountyConsole(uid, args.Actor) ||
            _station.GetOwningStation(uid) is not { } station ||
            !TryComp<ADTCargoBountyDatabaseComponent>(station, out var database) || Timing.CurTime < database.NextFreezeTime ||
            args.Station != GetNetEntity(station) ||
            !AdtTryGetBountyFromId(station, args.BountyId, out var bounty, database) ||
            bounty.Value.InstanceId != args.InstanceId ||
            !AdtTryFreezeBounty((station, database), bounty.Value))
            return;

        database.NextFreezeTime = Timing.CurTime + database.FreezeDelay;
        AdtUpdateBountyConsoles(station);
        _audio.PlayPvs(component.FreezeSound, uid);
    }

    private void AdtOnReprintSupplyBountyMessage(EntityUid uid, CargoOrderConsoleComponent component, ADTBountyPrintLabelMessage args)
    {
        if (args.UiKey is not ADTCargoOrderConsoleUiKey.Key || !HasComp<ADTCargoOrderConsoleComponent>(uid) ||
            component.Mode != CargoOrderConsoleMode.DirectOrder || !AdtCanUseBountyConsole(uid, args.Actor) ||
            Timing.CurTime < component.NextPrintTime || _station.GetOwningStation(uid) is not { } station ||
            args.Station != GetNetEntity(station) ||
            !AdtTryGetBountyFromId(station, args.BountyId, out var bounty) ||
            bounty.Value.InstanceId != args.InstanceId || !bounty.Value.Accepted ||
            bounty.Value.PromotionId != args.PromotionId ||
            AdtIsBountyExpired(bounty.Value) || !AdtTryPrintBountyLabel(uid, station, bounty.Value, AdtBountyManifestPrototype))
            return;

        component.NextPrintTime = Timing.CurTime + component.PrintDelay;
        _audio.PlayPvs(component.PrintSound, uid);
    }

    private void AdtOnFreezeSupplyBountyMessage(EntityUid uid, CargoOrderConsoleComponent component, ADTBountyFreezeMessage args)
    {
        if (args.UiKey is not ADTCargoOrderConsoleUiKey.Key || !HasComp<ADTCargoOrderConsoleComponent>(uid) ||
            component.Mode != CargoOrderConsoleMode.DirectOrder || !AdtCanUseBountyConsole(uid, args.Actor) ||
            _station.GetOwningStation(uid) is not { } station ||
            !TryComp<ADTCargoBountyDatabaseComponent>(station, out var database) || Timing.CurTime < database.NextFreezeTime ||
            args.Station != GetNetEntity(station) ||
            !AdtTryGetBountyFromId(station, args.BountyId, out var bounty, database) ||
            bounty.Value.InstanceId != args.InstanceId || !bounty.Value.Accepted ||
            !AdtTryFreezeBounty((station, database), bounty.Value))
            return;

        database.NextFreezeTime = Timing.CurTime + database.FreezeDelay;
        AdtUpdateBountyConsoles(station);
        _audio.PlayPvs(component.ScanSound, uid);
    }

    private bool AdtCanUseBountyConsole(EntityUid uid, EntityUid? actor)
    {
        if (actor is not { Valid: true } user)
            return false;

        if (!TryComp<AccessReaderComponent>(uid, out var access) || _accessReaderSystem.IsAllowed(user, uid, access))
            return true;

        if (TryComp<ADTCargoBountyConsoleComponent>(uid, out var bountyConsole))
        {
            if (Timing.CurTime >= bountyConsole.NextDenySoundTime)
            {
                bountyConsole.NextDenySoundTime = Timing.CurTime + bountyConsole.DenySoundDelay;
                _audio.PlayPvs(bountyConsole.DenySound, uid);
            }
        }
        else if (TryComp<CargoOrderConsoleComponent>(uid, out var orderConsole))
        {
            PlayDenySound(uid, orderConsole);
        }

        return false;
    }

    private void AdtUpdateBountyConsoles(EntityUid station)
    {
        if (!TryComp<ADTCargoBountyDatabaseComponent>(station, out var database))
            return;

        ADTCargoBountyConsoleState? state = null;
        var query = EntityQueryEnumerator<ADTCargoBountyConsoleComponent, UserInterfaceComponent>();
        while (query.MoveNext(out var uid, out _, out var ui))
        {
            if (_station.GetOwningStation(uid) != station || !_uiSystem.HasUi(uid, ADTCargoBountyConsoleUiKey.Key))
                continue;

            state ??= AdtGetBountyConsoleState(station, database);
            _uiSystem.SetUiState((uid, ui), ADTCargoBountyConsoleUiKey.Key, state);
        }

        AdtUpdateBountyCartridges(station, database, state);
        UpdateOrders(station);
    }
}
