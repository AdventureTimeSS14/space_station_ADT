using Content.Client.UserInterface.Fragments;
using Content.Shared.CartridgeLoader;
using Content.Shared.CartridgeLoader.Cartridges;
using Robust.Client.UserInterface;
using Robust.Shared.Timing;

namespace Content.Client.CartridgeLoader;


public abstract class CartridgeLoaderBoundUserInterface : BoundUserInterface
{
    [ViewVariables]
    private EntityUid? _activeProgram;

    [ViewVariables]
    private UIFragment? _activeCartridgeUI;

    [ViewVariables]
    private Control? _activeUiFragment;


    private bool _awaitingProgramState;

    private BoundUserInterfaceState? _lastCartridgeState;

    private BoundUserInterfaceState? _appliedCartridgeState;

    private TimeSpan _uiReadyAt = TimeSpan.MinValue;

    private readonly IEntityManager _entManager;
    private readonly IGameTiming _timing;

    protected CartridgeLoaderBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
        _entManager = IoCManager.Resolve<IEntityManager>();
        _timing = IoCManager.Resolve<IGameTiming>();
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is not CartridgeLoaderUiState loaderUiState)
        {
            if (state is CrewManifestUiState { Entries: null })
            {
                _activeCartridgeUI?.UpdateState(state);
                return;
            }

            _lastCartridgeState = state;
            _awaitingProgramState = false;
            ApplyCartridgeState(state);
            return;
        }

        // TODO move this to a component state and ensure the net ids.
        var programs = GetCartridgeComponents(_entManager.GetEntityList(loaderUiState.Programs));
        UpdateAvailablePrograms(programs);

        var activeUI = _entManager.GetEntity(loaderUiState.ActiveUI);
        var activeMissing = true;
        if (activeUI is { } resolved)
            activeMissing = !resolved.IsValid();


        if (_activeUiFragment != null && _activeProgram is { } current && current.IsValid()
            && (activeUI == current || activeMissing))
        {
            if (!activeMissing && _activeUiFragment.Parent == null)
            {
                AttachCartridgeUI(_activeUiFragment,
                    Loc.GetString(RetrieveCartridgeComponent(current)?.ProgramName ?? "default-program-name"));
            }

            if (!activeMissing && _awaitingProgramState)
                SendCartridgeUiReadyEvent(current);

            return;
        }

        if (activeUI is not { } program || !program.IsValid())
            return;

        _activeProgram = program;
        _lastCartridgeState = null;
        _appliedCartridgeState = null;

        var ui = RetrieveCartridgeUI(program);
        var comp = RetrieveCartridgeComponent(program);
        var control = ui?.GetUIFragmentRoot();
        if (control == null)
            return;

        SwapCartridgeFragment(control);
        _activeCartridgeUI = ui;
        _activeUiFragment = control;
        _awaitingProgramState = true;

        AttachCartridgeUI(control, Loc.GetString(comp?.ProgramName ?? "default-program-name"));
        SendCartridgeUiReadyEvent(program);
    }

    protected bool TryRestoreCartridge(EntityUid cartridge, BoundUserInterfaceState? replay)
    {
        var comp = RetrieveCartridgeComponent(cartridge);
        if (comp == null)
            return false;

        if (_activeProgram == cartridge && _activeCartridgeUI != null && _activeUiFragment is { Disposed: false } existing)
        {
            AttachCartridgeUI(existing, Loc.GetString(comp.ProgramName));

            if (replay != null)
            {
                _lastCartridgeState = replay;
                ApplyCartridgeState(replay);
            }

            _awaitingProgramState = true;
            SendCartridgeUiReadyEvent(cartridge);
            return true;
        }

        var ui = RetrieveCartridgeUI(cartridge);
        var control = ui?.GetUIFragmentRoot();
        if (ui == null || control == null)
            return false;

        SwapCartridgeFragment(control);
        _activeProgram = cartridge;
        _activeCartridgeUI = ui;
        _activeUiFragment = control;

        _lastCartridgeState = replay;
        if (replay != null)
        {
            ApplyCartridgeState(replay);
            _awaitingProgramState = replay is CrewManifestUiState { Entries: null };
        }
        else
        {
            _awaitingProgramState = true;
        }

        AttachCartridgeUI(control, Loc.GetString(comp.ProgramName));
        SendCartridgeUiReadyEvent(cartridge);
        return true;
    }

    protected EntityUid? RunningProgram => _activeProgram;

    /// The loader state replaces whatever the open program last sent, so ask for it again.
    protected void RequestRunningProgramState()
    {
        if (_activeProgram is not { } program || !program.IsValid())
            return;

        SendCartridgeUiReadyEvent(program);
    }

    protected void ActivateCartridge(EntityUid cartridgeUid)
    {
        var message = new CartridgeLoaderUiMessage(_entManager.GetNetEntity(cartridgeUid), CartridgeUiMessageAction.Activate);
        SendPredictedMessage(message);
    }

    protected void DeactivateActiveCartridge()
    {
        if (!_activeProgram.HasValue)
            return;

        var message = new CartridgeLoaderUiMessage(_entManager.GetNetEntity(_activeProgram.Value), CartridgeUiMessageAction.Deactivate);
        SendPredictedMessage(message);
    }

    protected void InstallCartridge(EntityUid cartridgeUid)
    {
        var message = new CartridgeLoaderUiMessage(_entManager.GetNetEntity(cartridgeUid), CartridgeUiMessageAction.Install);
        SendPredictedMessage(message);
    }

    protected void UninstallCartridge(EntityUid cartridgeUid)
    {
        var message = new CartridgeLoaderUiMessage(_entManager.GetNetEntity(cartridgeUid), CartridgeUiMessageAction.Uninstall);
        SendPredictedMessage(message);
    }

    private List<(EntityUid, CartridgeComponent)> GetCartridgeComponents(List<EntityUid> programs)
    {
        var components = new List<(EntityUid, CartridgeComponent)>();

        foreach (var program in programs)
        {
            var component = RetrieveCartridgeComponent(program);
            if (component is not null)
                components.Add((program, component));
        }

        return components;
    }

    protected abstract void AttachCartridgeUI(Control cartridgeUIFragment, string? title);

    protected abstract void DetachCartridgeUI(Control cartridgeUIFragment);

    protected abstract void UpdateAvailablePrograms(List<(EntityUid, CartridgeComponent)> programs);

    protected void ReleaseProgramView()
    {
        if (_activeUiFragment is not { Disposed: false, Parent: not null })
            return;

        _activeUiFragment.Orphan();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            ReleaseProgramView();

        base.Dispose(disposing);
    }

    protected CartridgeComponent? RetrieveCartridgeComponent(EntityUid? cartridgeUid)
    {
        return EntMan.GetComponentOrNull<CartridgeComponent>(cartridgeUid);
    }

    private void SwapCartridgeFragment(Control replacement)
    {
        if (_activeUiFragment == null || ReferenceEquals(_activeUiFragment, replacement))
            return;

        if (_activeUiFragment.Disposed)
        {
            _activeUiFragment = null;
            return;
        }

        DetachCartridgeUI(_activeUiFragment);
        _activeUiFragment.Dispose();
        _activeUiFragment = null;
    }

    private void ApplyCartridgeState(BoundUserInterfaceState state)
    {
        if (ReferenceEquals(_appliedCartridgeState, state))
            return;

        _appliedCartridgeState = state;
        _activeCartridgeUI?.UpdateState(state);
    }

    private void SendCartridgeUiReadyEvent(EntityUid cartridgeUid)
    {
        if (!IsOpened)
            return;

        var now = _timing.CurTime;
        if (now == _uiReadyAt)
            return;

        _uiReadyAt = now;
        var message = new CartridgeLoaderUiMessage(_entManager.GetNetEntity(cartridgeUid), CartridgeUiMessageAction.UIReady);
        SendMessage(message);
    }

    private UIFragment? RetrieveCartridgeUI(EntityUid? cartridgeUid)
    {
        var component = EntMan.GetComponentOrNull<UIFragmentComponent>(cartridgeUid);
        component?.Ui?.Setup(this, cartridgeUid);
        return component?.Ui;
    }
}
