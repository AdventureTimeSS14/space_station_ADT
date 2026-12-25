using Content.Shared.ADT.Arena;
using Content.Shared.ADT.Arena.Components;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Arena;

public sealed class ADTArenaDeltaSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ISharedPlayerManager _players = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private const int MaxLogTics = ADTArenaDelta.TicRate * 60 * 60;

    private static readonly TimeSpan WatcherInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan SyncCooldown = TimeSpan.FromSeconds(2);

    private TimeSpan _nextWatchers;
    private readonly List<ICommonSession> _stale = new();
    private readonly Dictionary<ICommonSession, TimeSpan> _lastSync = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTArenaDeltaRuleComponent, ADTArenaRoundStartedEvent>(OnRoundStarted);
        SubscribeLocalEvent<ADTArenaDeltaRuleComponent, ADTArenaPlayerJoinedEvent>(OnPlayerJoined);
        SubscribeLocalEvent<ADTArenaDeltaRuleComponent, ADTArenaPlayerLeftEvent>(OnPlayerLeft);
        SubscribeLocalEvent<ADTArenaDeltaRuleComponent, ADTArenaSessionEndingEvent>(OnSessionEnding);
        SubscribeLocalEvent<ADTArenaDeltaRuleComponent, BoundUIClosedEvent>(OnUiClosed);
        SubscribeLocalEvent<ADTArenaDeltaRuleComponent, ADTArenaDeltaClaimMessage>(OnClaim);
        SubscribeLocalEvent<ADTArenaDeltaRuleComponent, ADTArenaDeltaRestartMessage>(OnRestart);
        SubscribeLocalEvent<ADTArenaDeltaRuleComponent, ADTArenaDeltaInputMessage>(OnInput);

        SubscribeNetworkEvent<ADTArenaDeltaSyncRequestEvent>(OnSyncRequest);
    }

    private void OnRoundStarted(Entity<ADTArenaDeltaRuleComponent> ent, ref ADTArenaRoundStartedEvent args)
    {
        var state = EnsureComp<ADTArenaDeltaComponent>(ent);
        var sim = EnsureComp<ADTArenaDeltaSimComponent>(ent);

        state.Wad = ent.Comp.Wad.ToString();
        state.Maps = new List<string>(ent.Comp.Maps);
        state.Skill = ent.Comp.Skill;
        state.Sounds = ent.Comp.Sounds.ToString();
        state.Players.Clear();
        state.Pilot = null;

        StartRun((ent.Owner, state, sim));
    }

    private void StartRun(Entity<ADTArenaDeltaComponent, ADTArenaDeltaSimComponent> ent)
    {
        var (uid, state, sim) = ent;

        state.Seed = _random.Next(1, int.MaxValue);
        state.Run++;
        sim.Log.Clear();
        sim.RunStart = _timing.CurTime;
        Dirty(uid, state);
    }

    private void OnPlayerJoined(Entity<ADTArenaDeltaRuleComponent> ent, ref ADTArenaPlayerJoinedEvent args)
    {
        if (!TryComp<ADTArenaDeltaComponent>(ent, out var state) || state.Players.Contains(args.User))
            return;

        state.Players.Add(args.User);
        Dirty(ent, state);
    }

    private void OnPlayerLeft(Entity<ADTArenaDeltaRuleComponent> ent, ref ADTArenaPlayerLeftEvent args)
    {
        if (!TryComp<ADTArenaDeltaComponent>(ent, out var state))
            return;

        state.Players.Remove(args.User);

        if (state.Pilot == args.User)
            state.Pilot = null;

        Dirty(ent, state);
    }

    private void OnSessionEnding(Entity<ADTArenaDeltaRuleComponent> ent, ref ADTArenaSessionEndingEvent args)
    {
        RemComp<ADTArenaDeltaComponent>(ent);
        RemComp<ADTArenaDeltaSimComponent>(ent);
    }

    private void OnUiClosed(Entity<ADTArenaDeltaRuleComponent> ent, ref BoundUIClosedEvent args)
    {
        if (!TryComp<ADTArenaDeltaComponent>(ent, out var state) || state.Pilot != args.Actor)
            return;

        state.Pilot = null;
        Dirty(ent, state);
    }

    private void OnClaim(Entity<ADTArenaDeltaRuleComponent> ent, ref ADTArenaDeltaClaimMessage args)
    {
        if (!TryComp<ADTArenaDeltaComponent>(ent, out var state) || !TryComp<ADTArenaDeltaSimComponent>(ent, out var sim))
            return;

        if (!state.Players.Contains(args.Actor))
            return;

        if (state.Pilot is { } pilot && pilot != args.Actor && state.Players.Contains(pilot) && !TerminatingOrDeleted(pilot))
            return;

        state.Pilot = args.Actor;
        Dirty(ent, state);

        if (_players.TryGetSessionByEntity(args.Actor, out var session))
        {
            _lastSync[session] = _timing.CurTime;
            SendLog((ent.Owner, state, sim), session);
        }
    }

    private void OnRestart(Entity<ADTArenaDeltaRuleComponent> ent, ref ADTArenaDeltaRestartMessage args)
    {
        if (!TryComp<ADTArenaDeltaComponent>(ent, out var state) || !TryComp<ADTArenaDeltaSimComponent>(ent, out var sim))
            return;

        if (state.Pilot != args.Actor || !state.Players.Contains(args.Actor))
            return;

        StartRun((ent.Owner, state, sim));
    }

    private void OnInput(Entity<ADTArenaDeltaRuleComponent> ent, ref ADTArenaDeltaInputMessage args)
    {
        if (!TryComp<ADTArenaDeltaComponent>(ent, out var state) || !TryComp<ADTArenaDeltaSimComponent>(ent, out var sim))
            return;

        if (state.Pilot != args.Actor || args.Run != state.Run)
            return;

        var commands = args.Commands;

        if (commands.Length == 0 || commands.Length % ADTArenaDelta.CommandSize != 0)
            return;

        var count = commands.Length / ADTArenaDelta.CommandSize;

        if (count > ent.Comp.MaxTicsPerMessage)
            return;

        var logged = sim.Log.Count / ADTArenaDelta.CommandSize;

        if (args.Start > logged || args.Start < 0)
            return;

        var skip = logged - args.Start;

        if (skip >= count)
            return;

        var fresh = count - skip;
        var allowed = (int) ((_timing.CurTime - sim.RunStart).TotalSeconds * ADTArenaDelta.TicRate) + ent.Comp.SlackTics;

        if (logged + fresh > allowed || logged + fresh > MaxLogTics)
            return;

        var appended = new byte[fresh * ADTArenaDelta.CommandSize];
        Array.Copy(commands, skip * ADTArenaDelta.CommandSize, appended, 0, appended.Length);
        sim.Log.AddRange(appended);

        var filter = Filter.Empty();

        foreach (var user in state.Players)
        {
            if (user != args.Actor && _players.TryGetSessionByEntity(user, out var session))
                filter.AddPlayer(session);
        }

        foreach (var watcher in sim.Watchers)
        {
            if (watcher.AttachedEntity != args.Actor)
                filter.AddPlayer(watcher);
        }

        RaiseNetworkEvent(new ADTArenaDeltaInputEvent(GetNetEntity(ent), state.Run, logged, appended), filter);
    }

    private void OnSyncRequest(ADTArenaDeltaSyncRequestEvent msg, EntitySessionEventArgs args)
    {
        var console = GetEntity(msg.Console);

        if (!TryComp<ADTArenaDeltaComponent>(console, out var state) || !TryComp<ADTArenaDeltaSimComponent>(console, out var sim))
            return;

        if (!TryComp<ADTArenaDeltaRuleComponent>(console, out var rule) || !InRange(console, args.SenderSession, rule.SyncRange))
            return;

        var now = _timing.CurTime;

        if (_lastSync.TryGetValue(args.SenderSession, out var last) && now - last < SyncCooldown)
            return;

        _lastSync[args.SenderSession] = now;
        sim.Watchers.Add(args.SenderSession);
        SendLog((console, state, sim), args.SenderSession);
    }

    private void SendLog(Entity<ADTArenaDeltaComponent, ADTArenaDeltaSimComponent> ent, ICommonSession session)
    {
        var (uid, state, sim) = ent;
        RaiseNetworkEvent(new ADTArenaDeltaInputEvent(GetNetEntity(uid), state.Run, 0, sim.Log.ToArray()), session);
    }

    private bool InRange(EntityUid console, ICommonSession session, float range)
    {
        if (session.AttachedEntity is not { } attached)
            return false;

        if (_transform.InRange(console, attached, range))
            return true;

        return TryComp<ADTArenaConsoleComponent>(console, out var consoleComp)
               && consoleComp.Tv is { } tv
               && Exists(tv)
               && _transform.InRange(tv, attached, range);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;

        if (now < _nextWatchers)
            return;

        _nextWatchers = now + WatcherInterval;

        foreach (var (session, time) in _lastSync)
        {
            if (now - time > SyncCooldown)
                _stale.Add(session);
        }

        foreach (var session in _stale)
        {
            _lastSync.Remove(session);
        }

        _stale.Clear();

        var query = EntityQueryEnumerator<ADTArenaDeltaSimComponent, ADTArenaDeltaRuleComponent>();
        while (query.MoveNext(out var uid, out var sim, out var rule))
        {
            foreach (var watcher in sim.Watchers)
            {
                if (!InRange(uid, watcher, rule.SyncRange * 1.5f))
                    _stale.Add(watcher);
            }

            foreach (var watcher in _stale)
            {
                sim.Watchers.Remove(watcher);
            }

            _stale.Clear();
        }
    }
}
