using Robust.Shared.Network;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using Content.Server.GameTicking;
using Content.Shared.ADT.CCVar;
using Content.Shared.ADT.PerfMetrics;
using Robust.Server.GameStates;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server.ADT.PerfMetrics;

public sealed partial class PerfMetricsSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private GameTicker _ticker = default!;

    public sealed class ClientRow
    {
        public DateTime TimeUtc;
        public int RoundId;
        public string Player = string.Empty;
        public PerfFeatureFlags Features;
        public ClientPerfReportEvent Report = default!;
    }

    public sealed class ServerRow
    {
        public DateTime TimeUtc;
        public int RoundId;
        public PerfFeatureFlags Features;
        public int Players;
        public int Entities;
        public int Ticks;
        public float AvgTickIntervalMs;
        public float MaxTickIntervalMs;
        public float AvgTickUpdateMs;
        public float MaxTickUpdateMs;
        public float Tps;
    }

    private readonly LinkedList<ClientRow> _clientRows = new();
    private readonly LinkedList<ServerRow> _serverRows = new();
    private readonly Dictionary<NetUserId, TimeSpan> _lastReport = new();
    private readonly System.Diagnostics.Stopwatch _tickWatch = new();
    private readonly System.Diagnostics.Stopwatch _updateWatch = new();

    private bool _enabled;
    private float _interval;
    private int _maxRows;
    private TimeSpan _windowStart;
    private int _windowTicks;
    private double _windowTickSum;
    private double _windowTickMax;
    private int _windowUpdates;
    private double _windowUpdateSum;
    private double _windowUpdateMax;
    private TimeSpan _featuresChangedAt;

    public IReadOnlyCollection<ClientRow> ClientRows => _clientRows;
    public IReadOnlyCollection<ServerRow> ServerRows => _serverRows;
    public bool Collecting => _enabled;
    public float Interval => _interval;

    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_cfg, ADTCCVars.PerfMetricsEnabled, value => _enabled = value, true);
        Subs.CVar(_cfg, ADTCCVars.PerfMetricsInterval, value => _interval = Math.Clamp(value, 2f, 600f), true);
        Subs.CVar(_cfg, ADTCCVars.PerfMetricsMaxRows, value => _maxRows = Math.Max(100, value), true);
        Subs.CVar(_cfg, ADTCCVars.PredictionScope, _ => OnFeaturesChanged());
        Subs.CVar(_cfg, ADTCCVars.PredictionScopeNetGate, _ => OnFeaturesChanged());
        Subs.CVar(_cfg, PvsLodCVars.LodEnabled, _ => OnFeaturesChanged());
        Subs.CVar(_cfg, ADTCCVars.AdaptiveNetBuffer, _ => OnFeaturesChanged());
        Subs.CVar(_cfg, ADTCCVars.ContactCulling, _ => OnFeaturesChanged());
        SubscribeNetworkEvent<ClientPerfReportEvent>(OnClientReport);
        _player.PlayerStatusChanged += OnPlayerStatusChanged;
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _player.PlayerStatusChanged -= OnPlayerStatusChanged;
    }

    private void OnFeaturesChanged()
    {
        _featuresChangedAt = _timing.RealTime;
        ResetServerWindow();
    }

    private void ResetServerWindow()
    {
        _tickWatch.Reset();
        _windowTicks = 0;
        _windowTickSum = 0;
        _windowTickMax = 0;
        _updateWatch.Reset();
        _windowUpdates = 0;
        _windowUpdateSum = 0;
        _windowUpdateMax = 0;
    }

    public void BeginTick()
    {
        if (_enabled)
            _updateWatch.Restart();
    }

    public void EndTick()
    {
        if (!_updateWatch.IsRunning)
            return;

        var ms = _updateWatch.Elapsed.TotalMilliseconds;
        _updateWatch.Reset();
        _windowUpdates++;
        _windowUpdateSum += ms;
        if (ms > _windowUpdateMax)
            _windowUpdateMax = ms;
    }

    private void OnPlayerStatusChanged(object? sender, SessionStatusEventArgs args)
    {
        if (args.NewStatus == SessionStatus.Disconnected)
            _lastReport.Remove(args.Session.UserId);
    }

    public PerfFeatureFlags ServerFeatures()
    {
        var features = PerfFeatureFlags.None;
        if (_cfg.GetCVar(ADTCCVars.PredictionScope))
            features |= PerfFeatureFlags.PredictionScope;
        if (_cfg.GetCVar(ADTCCVars.PredictionScope) && _cfg.GetCVar(ADTCCVars.PredictionScopeNetGate))
            features |= PerfFeatureFlags.NetGate;
        if (_cfg.GetCVar(PvsLodCVars.LodEnabled))
            features |= PerfFeatureFlags.PvsLod;
        if (_cfg.GetCVar(ADTCCVars.AdaptiveNetBuffer))
            features |= PerfFeatureFlags.AdaptiveBuffer;
        if (_cfg.GetCVar(ADTCCVars.ContactCulling))
            features |= PerfFeatureFlags.ContactCulling;
        return features;
    }

    public void SetFeature(PerfFeatureFlags feature, bool enabled)
    {
        switch (feature)
        {
            case PerfFeatureFlags.PredictionScope:
                _cfg.SetCVar(ADTCCVars.PredictionScope, enabled);
                break;
            case PerfFeatureFlags.NetGate:
                _cfg.SetCVar(ADTCCVars.PredictionScopeNetGate, enabled);
                break;
            case PerfFeatureFlags.PvsLod:
                _cfg.SetCVar(PvsLodCVars.LodEnabled, enabled);
                break;
            case PerfFeatureFlags.AdaptiveBuffer:
                _cfg.SetCVar(ADTCCVars.AdaptiveNetBuffer, enabled);
                break;
            case PerfFeatureFlags.ContactCulling:
                _cfg.SetCVar(ADTCCVars.ContactCulling, enabled);
                break;
        }
    }

    public void SetCollecting(bool enabled)
    {
        _cfg.SetCVar(ADTCCVars.PerfMetricsEnabled, enabled);
    }

    public void Clear()
    {
        _clientRows.Clear();
        _serverRows.Clear();
    }

    private void OnClientReport(ClientPerfReportEvent ev, EntitySessionEventArgs args)
    {
        if (!_enabled || args.SenderSession.Status != SessionStatus.InGame || !IsSane(ev))
            return;

        var now = _timing.RealTime;
        if (now - TimeSpan.FromSeconds(ev.WindowSeconds) < _featuresChangedAt)
            return;

        var userId = args.SenderSession.UserId;
        if (_lastReport.TryGetValue(userId, out var last) && (now - last).TotalSeconds < _interval * 0.5f)
            return;

        _lastReport[userId] = now;

        var features = (ev.ClientFeatures & (PerfFeatureFlags.PredictionScope | PerfFeatureFlags.AdaptiveBuffer | PerfFeatureFlags.ContactCulling))
                       | (ServerFeatures() & (PerfFeatureFlags.NetGate | PerfFeatureFlags.PvsLod));

        Add(_clientRows, new ClientRow
        {
            TimeUtc = DateTime.UtcNow,
            RoundId = _ticker.RoundId,
            Player = args.SenderSession.Name,
            Features = features,
            Report = ev,
        });
    }

    public static bool IsSane(ClientPerfReportEvent ev)
    {
        return ev.Frames is > 0 and < 1_000_000
               && Finite(ev.WindowSeconds, 0f, 3600f)
               && Finite(ev.AvgFrameMs, 0f, 60_000f)
               && Finite(ev.P50FrameMs, 0f, 60_000f)
               && Finite(ev.P95FrameMs, 0f, 60_000f)
               && Finite(ev.P99FrameMs, 0f, 60_000f)
               && Finite(ev.MaxFrameMs, 0f, 600_000f)
               && Finite(ev.AvgPredictedTicks, 0f, 10_000f)
               && Finite(ev.AvgBufferedStates, 0f, 10_000f)
               && ev.P50FrameMs <= ev.P95FrameMs
               && ev.P95FrameMs <= ev.P99FrameMs
               && ev.P99FrameMs <= ev.MaxFrameMs
               && ev.MaxPredictedTicks is >= 0 and <= 10_000
               && ev.BufferSize is >= 0 and <= 256
               && ev.TickBias is >= -256 and <= 256
               && ev.SlowFrames33 >= 0 && ev.SlowFrames33 <= ev.Frames
               && ev.SlowFrames50 >= 0 && ev.SlowFrames50 <= ev.Frames
               && ev.Ticks >= 0 && ev.StarvedTicks >= 0 && ev.StarvedTicks <= ev.Ticks
               && ev.PingMs is >= 0 and < 100_000
               && ev.EntityCount >= 0 && ev.MobCount >= 0 && ev.CulledContacts >= 0;
    }

    private static bool Finite(float value, float min, float max)
    {
        return float.IsFinite(value) && value >= min && value <= max;
    }

    private void Add<T>(LinkedList<T> list, T row)
    {
        list.AddLast(row);
        while (list.Count > _maxRows)
        {
            list.RemoveFirst();
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (!_enabled)
        {
            ResetServerWindow();
            return;
        }

        if (_tickWatch.IsRunning)
        {
            var ms = _tickWatch.Elapsed.TotalMilliseconds;
            _windowTicks++;
            _windowTickSum += ms;
            if (ms > _windowTickMax)
                _windowTickMax = ms;
        }
        else
        {
            _windowStart = _timing.RealTime;
        }

        _tickWatch.Restart();

        var elapsed = (_timing.RealTime - _windowStart).TotalSeconds;
        if (elapsed < _interval || _windowTicks == 0)
            return;

        Add(_serverRows, new ServerRow
        {
            TimeUtc = DateTime.UtcNow,
            RoundId = _ticker.RoundId,
            Features = ServerFeatures(),
            Players = _player.PlayerCount,
            Entities = EntityManager.EntityCount,
            Ticks = _windowTicks,
            AvgTickIntervalMs = (float) (_windowTickSum / _windowTicks),
            MaxTickIntervalMs = (float) _windowTickMax,
            AvgTickUpdateMs = _windowUpdates > 0 ? (float) (_windowUpdateSum / _windowUpdates) : 0f,
            MaxTickUpdateMs = (float) _windowUpdateMax,
            Tps = (float) (_windowTicks / elapsed),
        });

        _windowStart = _timing.RealTime;
        _windowTicks = 0;
        _windowTickSum = 0;
        _windowTickMax = 0;
        _windowUpdates = 0;
        _windowUpdateSum = 0;
        _windowUpdateMax = 0;
    }

    public PerfMetricsEuiState BuildState()
    {
        var state = new PerfMetricsEuiState
        {
            ClientRows = _clientRows.Count,
            ServerRows = _serverRows.Count,
            Players = _clientRows.Select(r => r.Player).Distinct().Count(),
            ReportInterval = _interval,
            Collecting = _enabled,
            Features = ServerFeatures(),
            AvgServerTickMs = _serverRows.Count > 0 ? _serverRows.Average(r => r.AvgTickUpdateMs) : 0f,
            MaxServerTickMs = _serverRows.Count > 0 ? _serverRows.Max(r => r.MaxTickUpdateMs) : 0f,
        };

        foreach (var group in _clientRows.GroupBy(r => r.Features).OrderBy(g => g.Key))
        {
            var rows = group.ToList();
            var frames = rows.Sum(r => (long) r.Report.Frames);
            var slow = rows.Sum(r => (long) r.Report.SlowFrames33);
            var seconds = rows.Sum(r => (double) r.Report.WindowSeconds);

            state.Groups.Add(new PerfMetricsGroup
            {
                Features = group.Key,
                Samples = rows.Count,
                Players = rows.Select(r => r.Player).Distinct().Count(),
                AvgFps = seconds > 0 ? (float) (frames / seconds) : 0f,
                AvgP95FrameMs = rows.Average(r => r.Report.P95FrameMs),
                AvgP99FrameMs = rows.Average(r => r.Report.P99FrameMs),
                SlowFramePercent = frames > 0 ? 100f * slow / frames : 0f,
                AvgPredictedTicks = rows.Average(r => r.Report.AvgPredictedTicks),
                AvgPingMs = (float) rows.Average(r => r.Report.PingMs),
                AvgMobs = (float) rows.Average(r => r.Report.MobCount),
            });
        }

        return state;
    }

    public string ExportJson()
    {
        var payload = new
        {
            exportedUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
            reportIntervalSeconds = _interval,
            currentFeatures = ServerFeatures().ToString(),
            client = _clientRows.Select(r => new
            {
                timeUtc = r.TimeUtc.ToString("O", CultureInfo.InvariantCulture),
                round = r.RoundId,
                player = r.Player,
                features = r.Features.ToString(),
                windowSeconds = r.Report.WindowSeconds,
                frames = r.Report.Frames,
                avgFrameMs = r.Report.AvgFrameMs,
                p50FrameMs = r.Report.P50FrameMs,
                p95FrameMs = r.Report.P95FrameMs,
                p99FrameMs = r.Report.P99FrameMs,
                maxFrameMs = r.Report.MaxFrameMs,
                slowFrames33 = r.Report.SlowFrames33,
                slowFrames50 = r.Report.SlowFrames50,
                ticks = r.Report.Ticks,
                avgPredictedTicks = r.Report.AvgPredictedTicks,
                maxPredictedTicks = r.Report.MaxPredictedTicks,
                starvedTicks = r.Report.StarvedTicks,
                avgBufferedStates = r.Report.AvgBufferedStates,
                pingMs = r.Report.PingMs,
                entities = r.Report.EntityCount,
                mobs = r.Report.MobCount,
                culledContacts = r.Report.CulledContacts,
                predicting = r.Report.Predicting,
                bufferSize = r.Report.BufferSize,
                tickBias = r.Report.TickBias,
            }),
            server = _serverRows.Select(r => new
            {
                timeUtc = r.TimeUtc.ToString("O", CultureInfo.InvariantCulture),
                round = r.RoundId,
                features = r.Features.ToString(),
                players = r.Players,
                entities = r.Entities,
                ticks = r.Ticks,
                avgTickIntervalMs = r.AvgTickIntervalMs,
                maxTickIntervalMs = r.MaxTickIntervalMs,
                avgTickUpdateMs = r.AvgTickUpdateMs,
                maxTickUpdateMs = r.MaxTickUpdateMs,
                tps = r.Tps,
            }),
        };

        return JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });
    }

    public string ExportCsv()
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine("kind,time_utc,round,player,features,window_s,frames,avg_frame_ms,p50_frame_ms,p95_frame_ms,p99_frame_ms,max_frame_ms,slow_frames_33,slow_frames_50,ticks,avg_predicted_ticks,max_predicted_ticks,starved_ticks,avg_buffered_states,ping_ms,entities,mobs,culled_contacts,predicting,buffer_size,tick_bias,players,avg_tick_interval_ms,max_tick_interval_ms,avg_tick_update_ms,max_tick_update_ms,tps");

        foreach (var r in _clientRows)
        {
            var e = r.Report;
            sb.Append("client,")
                .Append(r.TimeUtc.ToString("O", inv)).Append(',')
                .Append(r.RoundId.ToString(inv)).Append(',')
                .Append(Csv(r.Player)).Append(',')
                .Append(Csv(r.Features.ToString())).Append(',')
                .Append(F(e.WindowSeconds)).Append(',')
                .Append(e.Frames.ToString(inv)).Append(',')
                .Append(F(e.AvgFrameMs)).Append(',')
                .Append(F(e.P50FrameMs)).Append(',')
                .Append(F(e.P95FrameMs)).Append(',')
                .Append(F(e.P99FrameMs)).Append(',')
                .Append(F(e.MaxFrameMs)).Append(',')
                .Append(e.SlowFrames33.ToString(inv)).Append(',')
                .Append(e.SlowFrames50.ToString(inv)).Append(',')
                .Append(e.Ticks.ToString(inv)).Append(',')
                .Append(F(e.AvgPredictedTicks)).Append(',')
                .Append(e.MaxPredictedTicks.ToString(inv)).Append(',')
                .Append(e.StarvedTicks.ToString(inv)).Append(',')
                .Append(F(e.AvgBufferedStates)).Append(',')
                .Append(e.PingMs.ToString(inv)).Append(',')
                .Append(e.EntityCount.ToString(inv)).Append(',')
                .Append(e.MobCount.ToString(inv)).Append(',')
                .Append(e.CulledContacts.ToString(inv)).Append(',')
                .Append(e.Predicting ? "1" : "0").Append(',')
                .Append(e.BufferSize.ToString(inv)).Append(',')
                .Append(e.TickBias.ToString(inv))
                .AppendLine(",,,,,,");
        }

        foreach (var r in _serverRows)
        {
            sb.Append("server,")
                .Append(r.TimeUtc.ToString("O", inv)).Append(',')
                .Append(r.RoundId.ToString(inv)).Append(",,")
                .Append(Csv(r.Features.ToString())).Append(',')
                .Append(",,,,,,,,,")
                .Append(r.Ticks.ToString(inv))
                .Append(",,,,,,")
                .Append(r.Entities.ToString(inv))
                .Append(",,,,,,")
                .Append(r.Players.ToString(inv)).Append(',')
                .Append(F(r.AvgTickIntervalMs)).Append(',')
                .Append(F(r.MaxTickIntervalMs)).Append(',')
                .Append(F(r.AvgTickUpdateMs)).Append(',')
                .Append(F(r.MaxTickUpdateMs)).Append(',')
                .Append(F(r.Tps))
                .AppendLine();
        }

        return sb.ToString();
    }

    private static string F(float value)
    {
        return value.ToString("0.###", CultureInfo.InvariantCulture);
    }

    private static string Csv(string value)
    {
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
