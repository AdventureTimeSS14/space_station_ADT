using Content.Client.Gameplay;
using Content.Client.UserInterface.Screens;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Silicons.StationAi;
using Robust.Client.GameObjects;
using Robust.Client.State;
using Robust.Client.UserInterface;
using Robust.Shared.Player;

namespace Content.Client.ADT.Silicons.StationAiOverhaul.Hud;

public sealed partial class StationAiHudSystem
{
    private bool _screenDirty = true;

    public bool ShouldUseHud => _player.LocalEntity is { } local &&
        HasComp<StationAiBrainComponent>(local) && HasComp<StationAiHeldComponent>(local);

    private void InitializeLifecycle()
    {
        SubscribeLocalEvent<LocalPlayerAttachedEvent>(OnAttached);
        SubscribeLocalEvent<LocalPlayerDetachedEvent>(OnDetached);
        SubscribeLocalEvent<StationAiBrainComponent, ComponentStartup>(OnBrainStartup);
        SubscribeLocalEvent<StationAiBrainComponent, ComponentShutdown>(OnBrainShutdown);
        SubscribeLocalEvent<StationAiHeldComponent, ComponentStartup>(OnHeldStartup);
        SubscribeLocalEvent<StationAiHeldComponent, ComponentShutdown>(OnHeldShutdown);
        _ui.OnScreenChanged += OnScreenChanged;
        _state.OnStateChanged += OnStateChanged;
    }

    private void OnAttached(LocalPlayerAttachedEvent args) => _screenDirty = true;

    private void OnDetached(LocalPlayerDetachedEvent args)
    {
        if (_brain == args.Entity)
            Detach();
        _screenDirty = true;
    }

    private void OnBrainStartup(Entity<StationAiBrainComponent> ent, ref ComponentStartup args) => RefreshLocalScreen(ent.Owner);
    private void OnBrainShutdown(Entity<StationAiBrainComponent> ent, ref ComponentShutdown args) => RefreshLocalScreen(ent.Owner);
    private void OnHeldStartup(Entity<StationAiHeldComponent> ent, ref ComponentStartup args) => RefreshLocalScreen(ent.Owner);
    private void OnHeldShutdown(Entity<StationAiHeldComponent> ent, ref ComponentShutdown args) => RefreshLocalScreen(ent.Owner);

    private void RefreshLocalScreen(EntityUid uid)
    {
        if (_player.LocalEntity == uid)
            _screenDirty = true;
    }

    private void OnScreenChanged((UIScreen? Old, UIScreen? New) args)
    {
        RemoveControl();
        _screenDirty = true;
    }

    private void OnStateChanged(StateChangedEventArgs args) => _screenDirty = true;

    private void UpdateScreen()
    {
        if (_ui.ActiveScreen is not InGameScreen)
        {
            RemoveControl();
            _audio.Detach();
            return;
        }
        if (!ShouldUseHud)
        {
            if (_brain != null)
                Detach();
            if (_ui.ActiveScreen is StationAiGameScreen)
                ReloadScreen();
            return;
        }
        var local = _player.LocalEntity!.Value;
        if (_brain != local)
        {
            if (_brain != null)
                Detach();
            _brain = local;
            _viewTarget = CompOrNull<EyeComponent>(local)?.Target;
            RaiseNetworkEvent(new StationAiHudRequestEvent());
        }
        if (_ui.ActiveScreen is not StationAiGameScreen)
            ReloadScreen();
        if (_hud == null)
            CreateControl();
    }

    private void ReloadScreen()
    {
        if (_state.CurrentState is GameplayState gameplay)
            gameplay.ReloadMainScreen();
    }

    private void CreateControl()
    {
        if (_ui.ActiveScreen is not StationAiGameScreen screen)
            return;
        _hud = screen.Terminal;
        _noticeHud = _hud;
        _hud.ClearActions();
        _audio.Attach();
        _hud.SetSidebarWidth(_sidebarWidth);
        _hud.ProjectsRequested += OpenProjects;
        FlushNotices();
        _actionListDirty = true;
        _actionsDirty = true;
        _statusDirty = true;
        _nextTimedRefresh = TimeSpan.Zero;
        _nextClockRefresh = TimeSpan.Zero;
    }

    private void RemoveControl()
    {
        if (_hud != null)
        {
            _hud.ProjectsRequested -= OpenProjects;
            if (_hud.SidebarWidth > 0)
                _sidebarWidth = _hud.SidebarWidth;
        }
        _buttons.Clear();
        _cooldowns.Clear();
        _nextCooldownRefresh = TimeSpan.MaxValue;
        _hud = null;
    }

    private void Detach()
    {
        _noticeHud?.ClearNotifications();
        _noticeHud = null;
        RemoveControl();
        ClearNotices();
        _audio.Detach();
        _brain = null;
        _viewTarget = null;
        _brainName = null;
        _telemetry = null;
        _cooldowns.Clear();
        _researched.Clear();
        _charges.Clear();
        _receivedProjects = false;
        _connected = null;
        _alertLevel = null;
        _faults = null;
    }
}
