using Content.Shared.ADT.Arena;
using Content.Shared.ADT.InconnuOS;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client.ADT.InconnuOS.UI;

public sealed class OsRoot : Control
{
    private readonly OsContext _context;
    private readonly OsWindowManager _manager;
    private readonly OsDesktop _desktop;
    private readonly OsConsoleDashboard? _console;
    private readonly OsArenaTanksView? _tanks;
    private readonly OsArenaDeltaView? _delta;
    private readonly OsArenaRtaView? _rta;
    private readonly OsArenaBootScreen? _arenaBoot;
    private readonly OsBootScreen _boot;
    private readonly OsCrashScreen _crash;
    private readonly OsPowerScreen _power;
    private readonly OsToastLayer _alerts = new();

    private static readonly Color AlertColor = Color.FromHex("#d9452b");

    private TimeSpan _bootedAt;
    private bool _crashShown;
    private bool _powering;

    public event Action<BoundUserInterfaceMessage>? OnMessage;

    public event Action? OnSessionReset;

    public OsRoot(
        IPrototypeManager prototypes,
        IResourceCache cache,
        IGameTiming timing,
        IEntityManager entities,
        EntityUid owner,
        OsAppRegistry registry,
        ADTOsBuiState state,
        OsSession? session)
    {
        _context = new OsContext(prototypes, cache, timing, entities, owner, state);
        _manager = new OsWindowManager(registry, _context);

        _desktop = new OsDesktop(_context, _manager, timing);
        _boot = new OsBootScreen(cache, timing);
        _crash = new OsCrashScreen(cache);
        _power = new OsPowerScreen(cache);

        if (state.Shell == OsShell.Console)
        {
            _console = new OsConsoleDashboard(_context);
            _tanks = new OsArenaTanksView(_context);
            _delta = new OsArenaDeltaView(_context);
            _rta = new OsArenaRtaView(_context);
            _arenaBoot = new OsArenaBootScreen(_context);
        }

        _context.Send = message => OnMessage?.Invoke(message);
        _context.Toast = text =>
        {
            if (_console != null)
                _console.Toast(text);
            else
                _desktop.Toast(text);
        };
        _context.ShowMenu = (screen, entries) => _desktop.ShowMenu(screen, entries);
        _context.OpenApp = OpenApp;
        _context.OpenFile = OpenFile;
        _context.Windows = () => _manager.Windows;
        _context.CloseWindow = window => _manager.Close(window);
        _context.FocusWindow = window => _manager.Toggle(window);

        _manager.OnWindowsChanged += _context.RaiseWindowsChanged;

        _desktop.OnPowerPicked += RequestPower;

        if (_console != null)
            _console.OnPowerPicked += RequestPower;
        _crash.OnRebootPressed += () => OnMessage?.Invoke(new ADTOsPowerMessage(OsPowerAction.Reboot));
        _power.OnFinished += action => OnMessage?.Invoke(new ADTOsPowerMessage(action));

        UserInterfaceManager.OnKeyBindDown += OnAnyKeyBindDown;

        AddChild(_desktop);

        if (_console != null && _tanks != null && _delta != null && _rta != null && _arenaBoot != null)
        {
            AddChild(_console);
            AddChild(_tanks);
            AddChild(_delta);
            AddChild(_rta);
            AddChild(_arenaBoot);
        }

        AddChild(_boot);
        AddChild(_power);
        AddChild(_crash);
        AddChild(_alerts);

        _bootedAt = state.BootedAt;
        _boot.SetState(state);
        _arenaBoot?.SetState(state);

        _desktop.StateChanged();

        if (session != null)
            RestoreSession(session);

        UpdateScreens();
    }

    public void SetState(ADTOsBuiState state)
    {
        var rebooted = state.BootedAt != _bootedAt;

        _bootedAt = state.BootedAt;
        _context.SetState(state);
        _boot.SetState(state);
        _arenaBoot?.SetState(state);

        if (rebooted)
        {
            _powering = false;
            _power.Visible = false;
            _manager.CloseAll();

            OnSessionReset?.Invoke();
        }

        _desktop.StateChanged();
        _console?.StateChanged();
        _manager.StateChanged();

        UpdateScreens();
    }

    public void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        if (message is ADTArenaAlertMessage alert)
        {
            _alerts.Add(alert.Text, AlertColor, _context.State.Settings.Animations);
            return;
        }

        if (message is ADTOsErrorMessage error)
        {
            _context.Toast(OsErrors.GetMessage(error.Error, error.Detail));
            return;
        }

        _context.Receive(message);
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        UpdateScreens();
    }

    private void UpdateScreens()
    {
        var state = _context.State;

        if (state.Crashed)
        {
            if (!_crashShown)
            {
                _crashShown = true;
                _manager.CloseAll();
                _crash.Reset();
            }

            Show(desktop: false, boot: false, power: false, crash: true);
            return;
        }

        _crashShown = false;

        if (_powering)
        {
            Show(desktop: true, boot: false, power: true, crash: false);
            return;
        }

        var elapsed = (float) _context.Uptime.TotalSeconds;
        var reveal = _console != null ? OsArenaBootTimeline.Reveal : OsBootTimeline.WelcomeEnd;
        var total = _console != null ? OsArenaBootTimeline.Total : OsBootTimeline.Total;

        if (elapsed < reveal)
        {
            Show(desktop: false, boot: true, power: false, crash: false);
            return;
        }

        Show(desktop: true, boot: elapsed < total, power: false, crash: false);
    }

    private void Show(bool desktop, bool boot, bool power, bool crash)
    {
        _power.Visible = power;
        _crash.Visible = crash;

        if (_console == null || _tanks == null || _delta == null || _rta == null || _arenaBoot == null)
        {
            _desktop.Visible = desktop;
            _boot.Visible = boot;
            return;
        }

        var tanks = desktop && _tanks.Playing;
        var delta = desktop && !tanks && _delta.Playing;
        var rta = desktop && !tanks && !delta && _rta.Playing;

        _desktop.Visible = false;
        _boot.Visible = false;
        _arenaBoot.Visible = boot;
        _console.Visible = desktop && !tanks && !delta && !rta;
        _tanks.Visible = tanks;
        _delta.Visible = delta;
        _rta.Visible = rta;
    }

    private void RequestPower(OsPowerAction action)
    {
        if (_powering)
            return;

        _powering = true;

        _desktop.CloseMenus();
        _manager.CloseAll();

        OnSessionReset?.Invoke();

        _power.Begin(action, _context.Accent);
        UpdateScreens();
    }

    private void OnAnyKeyBindDown(Control control)
    {
        if (_manager.FocusedThisFrame)
            return;

        for (var current = control; current != null; current = current.Parent)
        {
            if (current is not OsWindow window)
                continue;

            if (window.Parent == _manager.Layer)
                _manager.Focus(window);

            return;
        }
    }

    public OsSession SaveSession()
    {
        var session = new OsSession
        {
            BootedAt = _bootedAt,
        };

        foreach (var child in _manager.Layer.Children)
        {
            if (child is not OsWindow { Closing: false } window)
                continue;

            session.Windows.Add(new OsWindowSave
            {
                AppId = window.Proto.ID,
                Position = window.RestorePosition,
                Size = window.RestoreSize,
                Minimized = window.Minimized,
                Maximized = window.Maximized,
                State = window.App.SaveState(),
            });
        }

        return session;
    }

    private void RestoreSession(OsSession session)
    {
        var state = _context.State;

        if (session.BootedAt != state.BootedAt || state.Crashed)
            return;

        foreach (var saved in session.Windows)
        {
            if (!_context.Prototypes.TryIndex<ADTOsAppPrototype>(saved.AppId, out var proto))
                continue;

            if (!IsInstalled(proto.ID))
                continue;

            var window = _manager.Open(proto, null, false);

            window.WindowPosition = saved.Position;
            window.WindowSize = saved.Size;

            if (saved.Maximized)
                window.SetMaximizedInstant(true, saved.Position, saved.Size);

            if (saved.State != null)
                window.App.LoadState(saved.State);

            if (saved.Minimized)
                _manager.MinimizeInstant(window);
        }
    }

    private bool IsInstalled(string appId)
    {
        foreach (var id in _context.State.Apps)
        {
            if (id.Id == appId)
                return true;
        }

        return false;
    }

    private void OpenApp(string appId, string? argument)
    {
        if (!_context.Prototypes.TryIndex<ADTOsAppPrototype>(appId, out var app))
            return;

        _manager.Open(app, argument);
    }

    private void OpenFile(string path)
    {
        if (_context.FindHandler(path) is not { } app)
        {
            _desktop.Toast(Loc.GetString("os-file-no-handler", ("name", OsPath.GetName(path))));
            return;
        }

        _manager.Open(app, path);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
            UserInterfaceManager.OnKeyBindDown -= OnAnyKeyBindDown;
    }
}
