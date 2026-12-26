using System.Linq;
using Content.Server.ADT.Cargo;
using Content.Server.Cargo.Components;
using Content.Shared.ADT.Cargo;
using Content.Shared.ADT.Cargo.Components;
using Content.Shared.Cargo;
using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Prototypes;

namespace Content.Server.Cargo.Systems;

public sealed partial class CargoSystem
{
    private bool AdtIsOrderConsoleMessage(EntityUid console, Enum uiKey)
    {
        return HasComp<ADTCargoOrderConsoleComponent>(console)
            ? uiKey is ADTCargoOrderConsoleUiKey.Key
            : uiKey is CargoConsoleUiKey.Orders;
    }

    private bool AdtCanOrderFromConsole(Entity<CargoOrderConsoleComponent> console, EntityUid station,
        CargoProductPrototype product, EntityUid actor)
    {
        if (!HasComp<ADTCargoOrderConsoleComponent>(console))
            return true;

        if (TryComp<StationCargoOrderDatabaseComponent>(station, out var database) &&
            console.Comp.AllowedGroups.Contains(product.Group) && database.Markets.Contains(product.Group) &&
            CanOrderCorporateProduct(station, product))
            return true;

        _popup.PopupCursor(GetCorporateProductRequirement(product), actor);
        PlayDenySound(console, console.Comp);
        return false;
    }

    private bool AdtTryUpdateOrderState(Entity<CargoOrderConsoleComponent> console,
        Entity<StationCargoOrderDatabaseComponent> station)
    {
        if (!HasComp<ADTCargoOrderConsoleComponent>(console))
            return false;

        if (!_uiSystem.HasUi(console, ADTCargoOrderConsoleUiKey.Key))
            return true;

        var acceptedBounties = new List<ADTCargoBountyData>();
        var nextFreezeTime = TimeSpan.Zero;
        if (TryComp<ADTCargoBountyDatabaseComponent>(station, out var database))
        {
            acceptedBounties = database.Bounties.Where(bounty => bounty.Accepted).ToList();
            nextFreezeTime = database.NextFreezeTime;
        }

        var products = GetAvailableProducts(console);
        _uiSystem.SetUiState(console.Owner, ADTCargoOrderConsoleUiKey.Key,
            new ADTCargoConsoleInterfaceState(
                MetaData(station).EntityName,
                GetOutstandingOrderCount(station, console.Comp.Account),
                station.Comp.Capacity,
                GetNetEntity(station),
                RelevantOrders(station, console),
                products,
                AdtProductCosts(station, products),
                GetCargoReputation(station),
                acceptedBounties,
                nextFreezeTime,
                CompOrNull<StationCargoReputationComponent>(station)?.CompletedPromotions.ToHashSet()));
        return true;
    }
}
