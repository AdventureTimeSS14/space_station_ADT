using Content.Server.ADT.Cargo;
using Content.Shared.ADT.Cargo.Components;
using Content.Shared.CartridgeLoader;

namespace Content.Server.Cargo.Systems;

public sealed partial class CargoSystem
{
    [Dependency] private CartridgeLoaderSystem _cartridgeLoader = default!;

    private void AdtInitializeBountyCartridge()
    {
        SubscribeLocalEvent<ADTCargoBountyCartridgeComponent, CartridgeUiReadyEvent>(AdtOnBountyCartridgeUiReady);
    }

    private void AdtOnBountyCartridgeUiReady(EntityUid uid, ADTCargoBountyCartridgeComponent component,
        CartridgeUiReadyEvent args)
    {
        _cartridgeLoader.UpdateCartridgeUiState(args.Loader.Owner, AdtGetBountyCartridgeState(args.Loader.Owner));
    }

    private ADTCargoBountyConsoleState AdtGetBountyCartridgeState(EntityUid loader)
    {
        if (_station.GetOwningStation(loader) is { } station &&
            TryComp<ADTCargoBountyDatabaseComponent>(station, out var database))
            return AdtGetBountyConsoleState(station, database);

        return new ADTCargoBountyConsoleState(default, new(), new(), TimeSpan.Zero);
    }

    private void AdtUpdateBountyCartridges(EntityUid station, ADTCargoBountyDatabaseComponent database,
        ADTCargoBountyConsoleState? state)
    {
        var query = EntityQueryEnumerator<ADTCargoBountyCartridgeComponent, CartridgeComponent>();
        while (query.MoveNext(out var uid, out _, out var cartridge))
        {
            if (cartridge.LoaderUid is not { } loader ||
                !TryComp<CartridgeLoaderComponent>(loader, out var loaderComp) ||
                loaderComp.ActiveProgram != uid ||
                _station.GetOwningStation(loader) != station)
                continue;

            state ??= AdtGetBountyConsoleState(station, database);
            _cartridgeLoader.UpdateCartridgeUiState(loader, state, loaderComp);
        }
    }
}
