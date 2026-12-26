using Content.Server.CartridgeLoader.Cartridges;
using Content.Shared.ADT.CartridgeLoader.Cartridges;
using Content.Shared.CartridgeLoader;
using Content.Shared.MedicalScanner;
using Robust.Server.GameObjects;

namespace Content.Server.ADT.CartridgeLoader.Cartridges;

public sealed partial class ADTMedTekCartridgeSystem : EntitySystem
{
    [Dependency] private CartridgeLoaderSystem _cartridgeLoader = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CartridgeLoaderComponent, BoundUIOpenedEvent>(OnLoaderUiOpened);
        SubscribeLocalEvent<MedTekCartridgeComponent, CartridgeActivatedEvent>(OnActivated);
        SubscribeLocalEvent<MedTekCartridgeComponent, CartridgeUiReadyEvent>(OnUiReady);
    }

    public bool TryOpen(EntityUid user, EntityUid analyzer)
    {
        if (!TryGetMedTek(analyzer, out var loader, out var program))
            return false;

        EnsureComp<ADTMedTekSessionComponent>(program).ScanId++;

        if (loader.Comp.ActiveProgram != program)
            _cartridgeLoader.ActivateProgram(loader, program);

        _ui.OpenUi(analyzer, loader.Comp.UiKey, user);
        return true;
    }

    public bool TryUpdateScan(EntityUid analyzer, HealthAnalyzerUiState scan)
    {
        if (!TryGetMedTek(analyzer, out var loader, out var program))
            return false;

        var session = EnsureComp<ADTMedTekSessionComponent>(program);
        session.LastScan = scan;

        if (session.UiReady && loader.Comp.ActiveProgram == program)
            _cartridgeLoader.UpdateCartridgeUiState(loader, new ADTMedTekUiState(scan, session.ScanId));

        return true;
    }

    private void OnLoaderUiOpened(Entity<CartridgeLoaderComponent> ent, ref BoundUIOpenedEvent args)
    {
        if (!args.UiKey.Equals(ent.Comp.UiKey))
            return;

        if (TryGetMedTek(ent, out _, out var program))
            EnsureComp<ADTMedTekSessionComponent>(program).UiReady = false;
    }

    private void OnActivated(Entity<MedTekCartridgeComponent> ent, ref CartridgeActivatedEvent args)
    {
        EnsureComp<ADTMedTekSessionComponent>(ent).UiReady = false;
    }

    private void OnUiReady(Entity<MedTekCartridgeComponent> ent, ref CartridgeUiReadyEvent args)
    {
        var session = EnsureComp<ADTMedTekSessionComponent>(ent);
        session.UiReady = true;

        var scan = session.LastScan ?? default;
        _cartridgeLoader.UpdateCartridgeUiState(args.Loader, new ADTMedTekUiState(scan, session.ScanId));
    }

    private bool TryGetMedTek(EntityUid uid, out Entity<CartridgeLoaderComponent> loader, out EntityUid program)
    {
        loader = default;
        program = default;

        if (!TryComp<CartridgeLoaderComponent>(uid, out var comp))
            return false;

        if (_cartridgeLoader.TryGetProgram<MedTekCartridgeComponent>((uid, comp)) is not { } medTek)
            return false;

        loader = (uid, comp);
        program = medTek;
        return true;
    }
}
