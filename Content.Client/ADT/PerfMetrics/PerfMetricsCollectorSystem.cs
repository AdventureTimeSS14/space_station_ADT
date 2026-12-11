using Content.Client.ADT.Physics;
using Content.Shared.ADT.CCVar;
using Content.Shared.ADT.PerfMetrics;
using Content.Shared.Mobs.Components;
using Robust.Client.GameStates;
using Robust.Client.Player;
using Robust.Client.Timing;
using Robust.Shared;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Client.ADT.PerfMetrics;

public sealed partial class PerfMetricsCollectorSystem : EntitySystem
{
    [Dependency] private IClientGameTiming _timing = default!;
    [Dependency] private IClientGameStateManager _stateManager = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IClientNetManager _net = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private ContactCullingSystem _culling = default!;

    private const float SlowFrame33 = 1000f / 30f;
    private const float SlowFrame50 = 50f;

    private readonly List<float> _frames = new();
    private bool _enabled;
    private TimeSpan _interval;
    private TimeSpan _windowStart;
    private long _predictedSum;
    private int _predictedMax;
    private int _ticks;
    private int _starved;
    private long _bufferedSum;
    private GameTick _lastRealTick;
    private long _lastCulled;

    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_cfg, ADTCCVars.PerfMetricsEnabled, OnEnabledChanged, true);
        Subs.CVar(_cfg, ADTCCVars.PerfMetricsInterval, value => _interval = TimeSpan.FromSeconds(Math.Clamp(value, 2f, 600f)), true);
        Subs.CVar(_cfg, ADTCCVars.PredictionScope, _ => ResetWindow());
        Subs.CVar(_cfg, ADTCCVars.AdaptiveNetBuffer, _ => ResetWindow());
        Subs.CVar(_cfg, ADTCCVars.ContactCulling, _ => ResetWindow());
    }

    private void OnEnabledChanged(bool value)
    {
        _enabled = value;
        ResetWindow();
    }

    private void ResetWindow()
    {
        _frames.Clear();
        _windowStart = _timing.RealTime;
        _predictedSum = 0;
        _predictedMax = 0;
        _ticks = 0;
        _starved = 0;
        _bufferedSum = 0;
        _lastCulled = _culling.Culled;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (!_enabled || !_timing.IsFirstTimePredicted)
            return;

        var realTick = _timing.LastRealTick;
        _ticks++;
        if (realTick == _lastRealTick)
            _starved++;

        _lastRealTick = realTick;
        _bufferedSum += _stateManager.GetApplicableStateCount();
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (!_enabled)
            return;

        _frames.Add((float) _timing.RealFrameTime.TotalMilliseconds);

        var ahead = (int) Math.Max(0, (long) _timing.CurTick.Value - _timing.LastRealTick.Value);
        _predictedSum += ahead;
        if (ahead > _predictedMax)
            _predictedMax = ahead;

        if (_timing.RealTime - _windowStart < _interval)
            return;

        if (_player.LocalSession?.Status == SessionStatus.InGame && _net.IsConnected && _frames.Count > 0)
            RaiseNetworkEvent(BuildReport());

        ResetWindow();
    }

    private ClientPerfReportEvent BuildReport()
    {
        _frames.Sort();
        var count = _frames.Count;
        var sum = 0f;
        var slow33 = 0;
        var slow50 = 0;
        foreach (var frame in _frames)
        {
            sum += frame;
            if (frame > SlowFrame33)
                slow33++;
            if (frame > SlowFrame50)
                slow50++;
        }

        var features = PerfFeatureFlags.None;
        if (_cfg.GetCVar(ADTCCVars.PredictionScope))
            features |= PerfFeatureFlags.PredictionScope;
        if (_cfg.GetCVar(ADTCCVars.AdaptiveNetBuffer))
            features |= PerfFeatureFlags.AdaptiveBuffer;
        if (_cfg.GetCVar(ADTCCVars.ContactCulling))
            features |= PerfFeatureFlags.ContactCulling;

        var culled = _culling.Culled;

        return new ClientPerfReportEvent
        {
            WindowSeconds = (float) (_timing.RealTime - _windowStart).TotalSeconds,
            Frames = count,
            AvgFrameMs = sum / count,
            P50FrameMs = Percentile(0.50f),
            P95FrameMs = Percentile(0.95f),
            P99FrameMs = Percentile(0.99f),
            MaxFrameMs = _frames[^1],
            SlowFrames33 = slow33,
            SlowFrames50 = slow50,
            Ticks = _ticks,
            AvgPredictedTicks = (float) _predictedSum / count,
            MaxPredictedTicks = _predictedMax,
            StarvedTicks = _starved,
            AvgBufferedStates = _ticks > 0 ? (float) _bufferedSum / _ticks : 0f,
            PingMs = _net.ServerChannel?.Ping ?? 0,
            EntityCount = EntityManager.EntityCount,
            MobCount = EntityManager.Count<MobStateComponent>(),
            CulledContacts = culled - _lastCulled,
            Predicting = _cfg.GetCVar(CVars.NetPredict),
            BufferSize = _cfg.GetCVar(CVars.NetBufferSize),
            TickBias = _cfg.GetCVar(CVars.NetPredictTickBias),
            ClientFeatures = features,
        };
    }

    private float Percentile(float fraction)
    {
        var index = (int) MathF.Ceiling(fraction * _frames.Count) - 1;
        return _frames[Math.Clamp(index, 0, _frames.Count - 1)];
    }
}
