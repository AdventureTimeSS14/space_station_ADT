using System.Threading.Tasks;
using Content.Server.Database;
using Content.Shared.ADT.CCVar;
using Content.Shared.CCVar;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.PresetRotation;

public sealed partial class PresetRotationManager
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private ILogManager _logManager = default!;
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private IPrototypeManager _prototype = default!;

    private ISawmill _sawmill = default!;

    private string _rotationId = string.Empty;
    private int _minPlayers;
    private string _server = string.Empty;

    private bool _loaded;

    private string? _lastPreset;
    private int _streak;

    private readonly List<(string Preset, bool Counted)> _pendingRounds = new();

    private Task _writeTask = Task.CompletedTask;

    public bool Loaded => _loaded;

    public int Streak => _streak;

    public bool Active => _loaded && TryGetRotation(out _) && _players.PlayerCount >= _minPlayers;

    public void Initialize()
    {
        _sawmill = _logManager.GetSawmill("presetrotation");

        _cfg.OnValueChanged(ADTCCVars.PresetRotation, value => _rotationId = value, true);
        _cfg.OnValueChanged(ADTCCVars.MapRotationMinPlayers, value => _minPlayers = Math.Max(0, value), true);

        _server = _cfg.GetCVar(CCVars.AdminLogsServerName);

        Load();
    }

    private async void Load()
    {
        try
        {
            var state = await _db.GetPresetRotationAsync(_server);

            if (state != null)
            {
                _lastPreset = state.LastPreset;
                _streak = Math.Max(0, state.IntenseStreak);
            }

            _loaded = true;

            if (_pendingRounds.Count > 0)
            {
                foreach (var (preset, counted) in _pendingRounds)
                {
                    Apply(preset, counted);
                }

                _pendingRounds.Clear();
                Save();
            }

            _sawmill.Info($"Loaded preset rotation for server {_server}: last preset {_lastPreset ?? "-"}, intense streak {_streak}.");
        }
        catch (Exception e)
        {
            _sawmill.Error($"Failed to load preset rotation, it stays off until restart: {e}");
        }
    }

    private bool TryGetRotation(out PresetRotationPrototype rotation)
    {
        rotation = default!;

        if (string.IsNullOrEmpty(_rotationId))
            return false;

        if (!_prototype.TryIndex(_rotationId, out PresetRotationPrototype? found))
            return false;

        rotation = found;
        return true;
    }

    public bool IsBlocked(string presetId)
    {
        if (!Active || !TryGetRotation(out var rotation))
            return false;

        if (presetId == _lastPreset && rotation.ExcludeAfterPlayed.Contains(presetId))
            return true;

        return _streak >= rotation.StreakLimit && rotation.BlockedOnStreak.Contains(presetId);
    }

    public void RoundStarted(string presetId)
    {
        var counted = _players.PlayerCount >= _minPlayers;

        if (!_loaded)
        {
            _pendingRounds.Add((presetId, counted));
            _sawmill.Warning($"Round started with {presetId} before the preset rotation was loaded, it will be applied after loading.");
            return;
        }

        Apply(presetId, counted);
        Save();
    }

    private void Apply(string presetId, bool counted)
    {
        if (!TryGetRotation(out var rotation))
            return;

        _lastPreset = presetId;

        if (rotation.Calm.Contains(presetId))
        {
            _streak = 0;
        }
        else if (rotation.Intense.Contains(presetId))
        {
            if (counted)
                _streak = Math.Min(_streak + 1, Math.Max(1, rotation.StreakLimit));
        }

        _sawmill.Info($"Round started with {presetId}, intense streak is {_streak}.");
    }

    public void Reset()
    {
        _lastPreset = null;
        _streak = 0;

        if (_loaded)
            Save();
    }

    private void Save()
    {
        _writeTask = ChainSave(_writeTask, new PresetRotationState(_lastPreset, _streak));
    }

    private async Task ChainSave(Task previous, PresetRotationState state)
    {
        await previous;

        try
        {
            await _db.SavePresetRotationAsync(_server, state);
        }
        catch (Exception e)
        {
            _sawmill.Error($"Failed to save preset rotation: {e}");
        }
    }
}
