using Content.Shared.ADT.CCVar;
using Content.Shared.ADT.Prediction;
using Robust.Server.GameObjects;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Prediction;

public sealed partial class NetBufferFeedbackSystem : EntitySystem
{
    [Dependency] private IServerEntityNetworkManager _netEntMan = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;

    private sealed class LeadStats
    {
        public int Total;
        public int Late;
        public int MinLead = int.MaxValue;
    }

    private readonly Dictionary<ICommonSession, LeadStats> _stats = new();
    private TimeSpan _interval;
    private TimeSpan _nextReport;

    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_cfg, ADTCCVars.AdaptiveNetBufferReportInterval, value => _interval = TimeSpan.FromSeconds(Math.Max(0.5f, value)), true);
        _netEntMan.InputLeadReceived += OnInputLead;
        _player.PlayerStatusChanged += OnPlayerStatusChanged;
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _netEntMan.InputLeadReceived -= OnInputLead;
        _player.PlayerStatusChanged -= OnPlayerStatusChanged;
        _stats.Clear();
    }

    private void OnPlayerStatusChanged(object? sender, SessionStatusEventArgs args)
    {
        if (args.NewStatus == SessionStatus.Disconnected)
            _stats.Remove(args.Session);
    }

    private void OnInputLead(ICommonSession session, int lead)
    {
        if (!_stats.TryGetValue(session, out var stats))
        {
            stats = new LeadStats();
            _stats[session] = stats;
        }

        stats.Total++;
        if (lead < 0)
            stats.Late++;

        if (lead < stats.MinLead)
            stats.MinLead = lead;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextReport)
            return;

        _nextReport = _timing.CurTime + _interval;

        foreach (var (session, stats) in _stats)
        {
            if (stats.Total == 0 || session.Status != SessionStatus.InGame)
                continue;

            RaiseNetworkEvent(new NetBufferFeedbackEvent(stats.Total, stats.Late, stats.MinLead), session.Channel);
            stats.Total = 0;
            stats.Late = 0;
            stats.MinLead = int.MaxValue;
        }
    }
}
