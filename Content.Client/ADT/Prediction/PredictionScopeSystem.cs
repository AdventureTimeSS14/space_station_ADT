using Content.Shared.ADT.CCVar;
using Content.Shared.ADT.Prediction;
using Content.Shared.Movement.Components;
using Robust.Client.Player;
using Robust.Client.Timing;
using Robust.Shared.Configuration;
using Robust.Shared.Timing;

namespace Content.Client.ADT.Prediction;

public sealed partial class PredictionScopeSystem : SharedPredictionScopeSystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IClientGameTiming _timing = default!;
    [Dependency] private IConfigurationManager _cfg = default!;

    private readonly HashSet<EntityUid> _seen = new();
    private List<EntityUid> _front = new();
    private List<EntityUid> _back = new();
    private GameTick _builtForTick;
    private EntityUid? _builtForEntity;
    private EntityUid _builtForRelay;
    private bool _built;
    private bool _enabled;

    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_cfg, ADTCCVars.PredictionScope, OnEnabledChanged, true);
    }

    private void OnEnabledChanged(bool value)
    {
        _enabled = value;
        _built = false;
    }

    protected override List<EntityUid>? ScopeMembers()
    {
        if (!_enabled)
            return null;

        var local = _player.LocalEntity;
        var relay = CompOrNull<RelayInputMoverComponent>(local)?.RelayEntity ?? EntityUid.Invalid;
        if (_built && _builtForTick == _timing.LastRealTick && _builtForEntity == local && _builtForRelay == relay)
            return _front;

        (_front, _back) = (_back, _front);
        _front.Clear();
        _seen.Clear();

        if (local != null)
            CollectScope(local.Value, _front, _seen);

        _builtForTick = _timing.LastRealTick;
        _builtForEntity = local;
        _builtForRelay = relay;
        _built = true;
        return _front;
    }

    public override bool SkipStale(ref TimeSpan next, TimeSpan interval)
    {
        if (!_enabled)
            return false;

        var now = _timing.CurTime;
        if (next + interval >= now)
            return false;

        next = now + interval;
        return true;
    }
}
