using Content.Shared.ADT.Arena;
using Content.Shared.ADT.Arena.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Physics.Events;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Arena;

public sealed class ADTArenaRaceRuleSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ADTArenaSystem _arena = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private readonly List<(int Index, EntityUid Uid)> _waypoints = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTArenaRaceRuleComponent, ADTArenaRoundStartedEvent>(OnRoundStarted);
        SubscribeLocalEvent<ADTArenaRaceRuleComponent, ADTArenaAvatarSpawnedEvent>(OnAvatarSpawned);
        SubscribeLocalEvent<ADTArenaRaceRuleComponent, ADTArenaGetInfoEvent>(OnGetInfo);
        SubscribeLocalEvent<ADTArenaCheckpointComponent, StartCollideEvent>(OnCheckpointCollide);
    }

    private void OnRoundStarted(Entity<ADTArenaRaceRuleComponent> ent, ref ADTArenaRoundStartedEvent args)
    {
        ent.Comp.NextCheckpoint.Clear();
        ent.Comp.CompletedLaps.Clear();
        ent.Comp.LapStart.Clear();
        ent.Comp.BotNextCheckpoint.Clear();
        ent.Comp.BotLaps.Clear();
        ent.Comp.Checkpoints = 0;
        ent.Comp.Waypoints.Clear();

        if (!TryComp<ADTArenaSessionComponent>(ent, out var session) || session.Map is not { } map)
            return;

        var checkpoints = EntityQueryEnumerator<ADTArenaCheckpointComponent, TransformComponent>();
        while (checkpoints.MoveNext(out _, out var checkpoint, out var xform))
        {
            if (xform.MapUid == map)
                ent.Comp.Checkpoints = Math.Max(ent.Comp.Checkpoints, checkpoint.Index + 1);
        }

        _waypoints.Clear();

        var markers = EntityQueryEnumerator<ADTArenaRaceWaypointComponent, TransformComponent>();
        while (markers.MoveNext(out var marker, out var waypoint, out var markerXform))
        {
            if (markerXform.MapUid == map)
                _waypoints.Add((waypoint.Index, marker));
        }

        _waypoints.Sort((a, b) => a.Index.CompareTo(b.Index));

        foreach (var (_, marker) in _waypoints)
        {
            ent.Comp.Waypoints.Add(marker);
        }

        var spawned = 0;
        var spawns = EntityQueryEnumerator<ADTArenaBotSpawnPointComponent, TransformComponent>();
        while (spawns.MoveNext(out _, out _, out var xform))
        {
            if (spawned >= ent.Comp.Bots || xform.MapUid != map)
                continue;

            var bot = Spawn(ent.Comp.BotKart, xform.Coordinates);
            _transform.SetLocalRotation(bot, xform.LocalRotation);

            EnsureComp<ADTArenaKartBotComponent>(bot).Console = ent;
            ent.Comp.BotNextCheckpoint[bot] = ent.Comp.Checkpoints > 1 ? 1 : 0;
            ent.Comp.BotLaps[bot] = 0;
            spawned++;
        }
    }

    private void OnAvatarSpawned(Entity<ADTArenaRaceRuleComponent> ent, ref ADTArenaAvatarSpawnedEvent args)
    {
        ent.Comp.NextCheckpoint[args.Team] = ent.Comp.Checkpoints > 1 ? 1 : 0;
        ent.Comp.CompletedLaps[args.Team] = 0;
        ent.Comp.LapStart[args.Team] = _timing.CurTime;
    }

    private void OnGetInfo(Entity<ADTArenaRaceRuleComponent> ent, ref ADTArenaGetInfoEvent args)
    {
        var lap = Math.Min(ent.Comp.CompletedLaps.GetValueOrDefault(args.Team) + 1, ent.Comp.Laps);
        args.Info = Loc.GetString("adt-arena-info-race", ("lap", lap), ("laps", ent.Comp.Laps));

        if (ent.Comp.BestLap is { } best)
            args.Info += "\n" + Loc.GetString("adt-arena-info-race-best", ("time", best.TotalSeconds.ToString("0.0")));
    }

    private void OnCheckpointCollide(Entity<ADTArenaCheckpointComponent> ent, ref StartCollideEvent args)
    {
        if (TryComp<ADTArenaKartBotComponent>(args.OtherEntity, out var bot))
        {
            BotCheckpoint(ent, args.OtherEntity, bot);
            return;
        }

        if (!TryComp<ADTArenaAvatarComponent>(args.OtherEntity, out var avatar) || avatar.Console is not { } console)
            return;

        if (!TryComp<ADTArenaRaceRuleComponent>(console, out var race) || race.Checkpoints == 0)
            return;

        if (!TryComp<ADTArenaSessionComponent>(console, out var session) || session.RoundOver)
            return;

        var team = avatar.Team;
        var next = race.NextCheckpoint.GetValueOrDefault(team);

        if (ent.Comp.Index != next)
            return;

        _audio.PlayPvs(race.CheckpointSound, args.OtherEntity);

        if (next != 0)
        {
            race.NextCheckpoint[team] = next + 1 >= race.Checkpoints ? 0 : next + 1;
            return;
        }

        var now = _timing.CurTime;
        var lapTime = now - race.LapStart.GetValueOrDefault(team, now);

        if (race.BestLap == null || lapTime < race.BestLap)
            race.BestLap = lapTime;

        race.LapStart[team] = now;
        race.NextCheckpoint[team] = race.Checkpoints > 1 ? 1 : 0;
        race.CompletedLaps[team] = race.CompletedLaps.GetValueOrDefault(team) + 1;

        _audio.PlayPvs(race.LapSound, args.OtherEntity);

        if (race.CompletedLaps[team] >= race.Laps)
        {
            _arena.Score((console, session), team, args.OtherEntity);
            return;
        }

        _arena.UpdateHud((console, session));
    }

    private void BotCheckpoint(Entity<ADTArenaCheckpointComponent> checkpoint, EntityUid uid, ADTArenaKartBotComponent bot)
    {
        if (bot.Console is not { } console || !TryComp<ADTArenaRaceRuleComponent>(console, out var race) || race.Checkpoints == 0)
            return;

        if (!TryComp<ADTArenaSessionComponent>(console, out var session) || session.RoundOver)
            return;

        var next = race.BotNextCheckpoint.GetValueOrDefault(uid);

        if (checkpoint.Comp.Index != next)
            return;

        if (next != 0)
        {
            race.BotNextCheckpoint[uid] = next + 1 >= race.Checkpoints ? 0 : next + 1;
            return;
        }

        race.BotNextCheckpoint[uid] = race.Checkpoints > 1 ? 1 : 0;
        race.BotLaps[uid] = race.BotLaps.GetValueOrDefault(uid) + 1;

        if (race.BotLaps[uid] >= race.Laps)
            _arena.FinishRound((console, session), Loc.GetString("adt-arena-banner-bot"));
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;

        var query = EntityQueryEnumerator<ADTArenaKartBotComponent, ADTArenaKartComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var bot, out var kart, out var xform))
        {
            if (bot.Console is not { } console
                || !TryComp<ADTArenaSessionComponent>(console, out var session)
                || session.RoundOver
                || !TryComp<ADTArenaRaceRuleComponent>(console, out var race)
                || race.Waypoints.Count == 0)
            {
                bot.Throttle = 0f;
                bot.Steer = 0f;
                continue;
            }

            var waypoints = race.Waypoints;
            var position = _transform.GetWorldPosition(xform);
            var target = _transform.GetWorldPosition(waypoints[bot.Waypoint % waypoints.Count]);

            if ((target - position).Length() < bot.ArriveDistance)
            {
                bot.Waypoint = (bot.Waypoint + 1) % waypoints.Count;
                target = _transform.GetWorldPosition(waypoints[bot.Waypoint]);
            }

            var desired = (target - position).ToWorldAngle();
            var turn = (float) Angle.ShortestDistance(_transform.GetWorldRotation(xform), desired).Degrees;

            if (now < bot.ReverseUntil)
            {
                bot.Throttle = -1f;
                bot.Steer = -Math.Sign(turn);
                continue;
            }

            if (Math.Abs(kart.Speed) > 0.4f)
                bot.StuckSince = now;
            else if (now - bot.StuckSince > bot.StuckTime)
            {
                bot.ReverseUntil = now + bot.ReverseTime;
                bot.StuckSince = now + bot.ReverseTime;
                continue;
            }

            bot.Steer = Math.Clamp(turn / 25f, -1f, 1f);
            bot.Throttle = Math.Abs(turn) > 70f ? 0.45f : 1f;
        }
    }
}
