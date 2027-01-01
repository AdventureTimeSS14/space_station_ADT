using System.Linq;
using Content.Client.Actions;
using Content.Client.GameTicking.Managers;
using Content.Client.UserInterface.Systems.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.AlertLevel;
using Content.Shared.Silicons.StationAi;
using Robust.Client.GameObjects;
using Robust.Client.GameStates;
using Robust.Client.Player;
using Robust.Client.State;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client.ADT.Silicons.StationAiOverhaul.Hud;

public sealed partial class StationAiHudSystem : EntitySystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IUserInterfaceManager _ui = default!;
    [Dependency] private IStateManager _state = default!;
    [Dependency] private ActionsSystem _actions = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ClientGameTicker _ticker = default!;
    [Dependency] private StationAiHudAudioSystem _audio = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private SharedStationAiSystem _ai = default!;
    [Dependency] private IClientGameStateManager _gameStates = default!;

    private StationAiHud? _hud;
    private StationAiHud? _noticeHud;
    private EntityUid? _brain;
    private EntityUid? _viewTarget;
    private string? _brainName;
    private readonly Dictionary<EntityUid, HudAction> _buttons = [];
    private readonly Dictionary<EntityUid, TimeSpan> _cooldowns = [];
    private readonly List<EntityUid> _finishedCooldowns = [];
    private readonly HashSet<AiProjectId> _researched = [];
    private readonly Dictionary<AiProjectId, int> _charges = [];
    private bool _receivedProjects;
    private bool? _connected;
    private ProtoId<AlertLevelPrototype>? _alertLevel;
    private int? _faults;
    private StationAiHudUpdateEvent? _telemetry;
    private TimeSpan _lastTelemetry;
    private TimeSpan _nextTimedRefresh;
    private TimeSpan _nextClockRefresh;
    private TimeSpan _nextCooldownRefresh = TimeSpan.MaxValue;
    private bool _actionListDirty;
    private bool _actionsDirty;
    private bool _statusDirty;
    private float _sidebarWidth = StationAiWorkspace.DefaultSidebarWidth;
    private static readonly TimeSpan TimedRefreshInterval = TimeSpan.FromSeconds(.2);
    private static readonly TimeSpan ClockRefreshInterval = TimeSpan.FromSeconds(1);

    public override void Initialize()
    {
        base.Initialize();
        InitializeNotices();
        InitializeLifecycle();
        SubscribeNetworkEvent<StationAiHudUpdateEvent>(OnTelemetry);
        _gameStates.GameStateApplied += OnGameStateApplied;
        _actions.OnActionAdded += OnActionListChanged;
        _actions.OnActionRemoved += OnActionListChanged;
        _actions.ActionsUpdated += OnActionsUpdated;
    }

    public override void Shutdown()
    {
        _ui.OnScreenChanged -= OnScreenChanged;
        _state.OnStateChanged -= OnStateChanged;
        _actions.OnActionAdded -= OnActionListChanged;
        _actions.OnActionRemoved -= OnActionListChanged;
        _actions.ActionsUpdated -= OnActionsUpdated;
        _gameStates.GameStateApplied -= OnGameStateApplied;
        Detach();
        base.Shutdown();
    }

    private void OnActionsUpdated() => _actionsDirty = true;
    private void OnActionListChanged(EntityUid uid) => _actionListDirty = true;

    private void OnTelemetry(StationAiHudUpdateEvent args)
    {
        if (_player.LocalEntity is not { } local || GetNetEntity(local) != args.Brain)
            return;
        _telemetry = args;
        if (args.Resources != null)
            UpdateProjectNotifications(args);
        _lastTelemetry = _timing.RealTime;
        _statusDirty = true;
    }

    private void UpdateProjectNotifications(StationAiHudUpdateEvent args)
    {
        foreach (var id in args.Researched)
        {
            if (_receivedProjects && !_researched.Contains(id) && _ai.ProjectCatalog.TryGetValue(id, out var definition))
                TryNotify(Loc.GetString("adt-ai-terminal-notice-researched", ("project", Loc.GetString(definition.Name))));
        }
        foreach (var (id, count) in args.Charges)
        {
            if (_charges.TryGetValue(id, out var previous) && count > previous &&
                _ai.ProjectCatalog.TryGetValue(id, out var definition))
                TryNotify(Loc.GetString("adt-ai-terminal-notice-ready", ("action", Loc.GetString(definition.Name))));
        }
        _researched.Clear();
        _researched.UnionWith(args.Researched);
        _charges.Clear();
        foreach (var entry in args.Charges)
            _charges.Add(entry.Key, entry.Value);
        _receivedProjects = true;
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);
        if (_screenDirty)
        {
            _screenDirty = false;
            UpdateScreen();
        }
        if (_hud == null || _brain is not { } local)
            return;

        _hud.AdvanceNotifications(frameTime);
        if (_actionListDirty)
            RebuildActions();
        if (_actionsDirty)
            UpdateActions();
        else if (_timing.CurTime >= _nextCooldownRefresh)
            UpdateCooldowns();
        if (_statusDirty)
        {
            _statusDirty = false;
            UpdateStatus(local);
        }
        var now = _timing.RealTime;
        if (now >= _nextClockRefresh)
        {
            _nextClockRefresh = now + ClockRefreshInterval;
            _hud.SetClock((_timing.CurTime - _ticker.RoundStartTimeSpan).ToString("hh':'mm':'ss"));
        }
        if (_telemetry is not { Research.Count: > 0 })
            return;
        if (now < _nextTimedRefresh)
            return;
        _nextTimedRefresh = now + TimedRefreshInterval;
        _hud.AdvanceResearch((float) (now - _lastTelemetry).TotalSeconds, false);
    }

    private void OpenProjects()
    {
        foreach (var action in _actions.GetClientActions())
        {
            if (MetaData(action.Owner).EntityPrototype?.ID != "ActionStationAiProjects")
                continue;
            Trigger(action.Owner);
            return;
        }
    }

    private void RebuildActions()
    {
        _actionListDirty = false;
        if (_hud == null)
            return;
        _actionsDirty = true;
        var actions = _actions.GetClientActions()
            .OrderBy(a => a.Comp.Priority).ThenBy(a => MetaData(a).EntityName).ToArray();
        _hud.ClearActions();
        _buttons.Clear();
        foreach (var action in actions)
        {
            var uid = action.Owner;
            var meta = MetaData(uid);
            var title = meta.EntityName;
            var button = _hud.AddAction(title, $"{meta.EntityName}{Environment.NewLine}{meta.EntityDescription}", () => Trigger(uid));
            _buttons.Add(uid, new HudAction(button, title, action.Comp.Priority));
        }
        _hud.FilterActions();
        _finishedCooldowns.Clear();
        foreach (var uid in _cooldowns.Keys)
        {
            if (!_buttons.ContainsKey(uid))
                _finishedCooldowns.Add(uid);
        }
        foreach (var uid in _finishedCooldowns)
            _cooldowns.Remove(uid);
    }

    private void UpdateStatus(EntityUid local)
    {
        if (_hud == null)
            return;
        _brainName = MetaData(local).EntityName;
        _hud.SetIdentity(_brainName, _telemetry?.Station ?? string.Empty);
        var elapsed = (float) (_timing.RealTime - _lastTelemetry).TotalSeconds;
        var resources = _telemetry?.Resources;
        var connected = resources != null;
        if (_connected is { } previous && previous != connected)
        {
            TryNotify(Loc.GetString(connected ? "adt-ai-terminal-notice-online" : "adt-ai-terminal-notice-offline"), !connected);
            if (!connected)
                _audio.PlayAlert();
        }
        _connected = connected;
        if (resources?.Faults is { } faults)
        {
            if (faults > 0 && faults != _faults)
                TryNotify(Loc.GetString("adt-ai-terminal-faults", ("count", faults)), warning: true);
            _faults = faults;
        }
        _hud.SetTelemetry(resources,
            (_timing.CurTime - _ticker.RoundStartTimeSpan).ToString("hh':'mm':'ss"));
        _hud.SetResearch(resources, _telemetry?.Research ?? [], _ai.ProjectCatalog, elapsed, _telemetry == null);
        var alert = _telemetry?.AlertLevel is { } level ? _prototypes.Index(level) : null;
        _hud.SetStationAlert(alert?.LocalizedName, alert?.Color ?? Color.White);
        if (_telemetry?.AlertLevel is { } newLevel)
        {
            if (_alertLevel != null && _alertLevel != newLevel)
                TryNotify(Loc.GetString("adt-ai-terminal-alert-level", ("level", alert!.LocalizedName)));
            _alertLevel = newLevel;
        }
    }

    private void UpdateActions()
    {
        _actionsDirty = false;
        _nextCooldownRefresh = TimeSpan.MaxValue;
        if (_hud == null)
            return;
        var actionCount = 0;
        foreach (var action in _actions.GetClientActions())
        {
            actionCount++;
            var uid = action.Owner;
            if (!_buttons.TryGetValue(uid, out var state))
            {
                _actionListDirty = true;
                continue;
            }
            if (state.Priority != action.Comp.Priority || state.Title != MetaData(uid).EntityName)
                _actionListDirty = true;
            var seconds = action.Comp.Cooldown is { } cooldown
                ? Math.Max(0, (int) Math.Ceiling((cooldown.End - _timing.CurTime).TotalSeconds)) : 0;
            UpdateActionButton(state, action.Comp, seconds);
            if (seconds > 0 && action.Comp.Cooldown is { } activeCooldown)
            {
                _cooldowns[uid] = activeCooldown.End;
                ScheduleCooldownRefresh(activeCooldown.End, seconds);
            }
            else if (_cooldowns.Remove(uid, out var previousEnd) && action.Comp.Enabled && previousEnd <= _timing.CurTime)
                TryNotify(Loc.GetString("adt-ai-terminal-notice-ready", ("action", state.Title)));
        }
        if (actionCount != _buttons.Count)
            _actionListDirty = true;
    }

    private void UpdateCooldowns()
    {
        _nextCooldownRefresh = TimeSpan.MaxValue;
        _finishedCooldowns.Clear();
        foreach (var (uid, end) in _cooldowns)
        {
            if (!_buttons.TryGetValue(uid, out var state) || _actions.GetAction(uid) is not { } action)
            {
                _finishedCooldowns.Add(uid);
                continue;
            }
            var seconds = Math.Max(0, (int) Math.Ceiling((end - _timing.CurTime).TotalSeconds));
            if (state.Seconds != seconds)
                UpdateActionButton(state, action.Comp, seconds);
            if (seconds > 0)
            {
                ScheduleCooldownRefresh(end, seconds);
                continue;
            }
            _finishedCooldowns.Add(uid);
            if (action.Comp.Enabled)
                TryNotify(Loc.GetString("adt-ai-terminal-notice-ready", ("action", state.Title)));
        }
        foreach (var uid in _finishedCooldowns)
            _cooldowns.Remove(uid);
    }

    private void UpdateActionButton(HudAction state, ActionComponent action, int seconds)
    {
        state.Button.Disabled = !action.Enabled || seconds > 0;
        state.Button.Pressed = action.Toggled;
        if (state.Seconds == seconds)
            return;
        state.Seconds = seconds;
        state.Button.Text = state.Title + (seconds > 0
            ? "  " + Loc.GetString("adt-ai-terminal-cooldown", ("seconds", seconds)) : string.Empty);
    }

    private void ScheduleCooldownRefresh(TimeSpan end, int seconds)
    {
        var next = end - TimeSpan.FromSeconds(seconds - 1);
        if (next < _nextCooldownRefresh)
            _nextCooldownRefresh = next;
    }

    private void Trigger(EntityUid uid)
    {
        if (_actions.GetAction(uid) is not { } action || !action.Comp.Enabled ||
            action.Comp.Cooldown is { } cooldown && cooldown.End > _timing.CurTime)
        {
            TryNotify(Loc.GetString("adt-ai-terminal-unavailable"), warning: true);
            _audio.PlayError();
            return;
        }
        _ui.GetUIController<ActionUIController>().TriggerStationAiHudAction(uid);
        _audio.PlayClick();
        if (HasComp<TargetActionComponent>(uid))
            TryNotify(Loc.GetString("adt-ai-terminal-select-target", ("action", MetaData(uid).EntityName)));
        _actionsDirty = true;
    }

    private void OnGameStateApplied(GameStateAppliedArgs args)
    {
        if (_brain is not { } brain || !TryComp<MetaDataComponent>(brain, out var metadata))
            return;
        if (_brainName != metadata.EntityName)
            _statusDirty = true;
        var target = CompOrNull<EyeComponent>(brain)?.Target;
        if (_viewTarget == target)
            return;
        if (_viewTarget != null)
            _audio.PlayCamera();
        _viewTarget = target;
    }

    private sealed class HudAction(Button button, string title, int priority)
    {
        public readonly Button Button = button;
        public readonly string Title = title;
        public readonly int Priority = priority;
        public int Seconds = -1;
    }
}
