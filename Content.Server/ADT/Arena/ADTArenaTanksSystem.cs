using System.Numerics;
using Content.Shared.ADT.Arena;
using Content.Shared.ADT.Arena.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Arena;

public sealed partial class ADTArenaTanksSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ADTArenaSystem _arena = default!;
    [Dependency] private SharedAudioSystem _audio = default!;

    private const float ReportSlack = 0.05f;
    private const float BudgetTime = 0.5f;
    private const float BudgetScale = 1.25f;

    private static readonly TimeSpan BlastLife = TimeSpan.FromSeconds(0.5);

    private readonly List<EntityUid> _finished = new();
    private readonly List<Vector2> _others = new();
    private readonly List<ADTArenaTeam> _respawning = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTArenaTanksRuleComponent, ADTArenaRoundStartedEvent>(OnRoundStarted);
        SubscribeLocalEvent<ADTArenaTanksRuleComponent, ADTArenaPlayerJoinedEvent>(OnPlayerJoined);
        SubscribeLocalEvent<ADTArenaTanksRuleComponent, ADTArenaPlayerLeftEvent>(OnPlayerLeft);
        SubscribeLocalEvent<ADTArenaTanksRuleComponent, ADTArenaSessionEndingEvent>(OnSessionEnding);
        SubscribeLocalEvent<ADTArenaTanksRuleComponent, ADTArenaTanksInputMessage>(OnInput);
        SubscribeLocalEvent<ADTArenaTanksRuleComponent, BoundUIClosedEvent>(OnUiClosed);
    }

    private void OnRoundStarted(Entity<ADTArenaTanksRuleComponent> ent, ref ADTArenaRoundStartedEvent args)
    {
        var state = EnsureComp<ADTArenaTanksComponent>(ent);
        var sim = EnsureComp<ADTArenaTanksSimComponent>(ent);

        state.Players.Clear();
        state.Lives.Clear();
        state.Scores.Clear();
        state.BotColors.Clear();
        state.Stage = 0;
        state.Winner = null;
        state.Versus = ent.Comp.Versus;
        state.WinRounds = ent.Comp.WinRounds;
        state.PlayerSpeed = ent.Comp.PlayerSpeed;
        state.ShellSpeed = ent.Comp.ShellSpeed;
        state.PlayerFireDelay = ent.Comp.PlayerFireDelay;

        foreach (var bot in ent.Comp.Bots)
        {
            state.BotColors.Add(bot.Color);
        }

        if (state.Versus)
        {
            foreach (var side in ADTArenaTeams.Sides)
            {
                state.Scores[side] = 0;
            }
        }

        LoadStage((ent.Owner, ent.Comp, state, sim), TimeSpan.Zero);
    }

    private void LoadStage(Entity<ADTArenaTanksRuleComponent, ADTArenaTanksComponent, ADTArenaTanksSimComponent> game, TimeSpan intro)
    {
        var (uid, rule, state, sim) = game;

        if (rule.Stages.Count == 0)
            return;

        var stage = rule.Stages[state.Stage % rule.Stages.Count];

        state.Height = stage.Layout.Count;
        state.Width = 0;

        foreach (var row in stage.Layout)
        {
            state.Width = Math.Max(state.Width, row.Length);
        }

        state.Tiles.Clear();
        sim.EnemySpawns.Clear();
        sim.PlayerSpawns.Clear();
        sim.Bases.Clear();

        for (var y = 0; y < state.Height; y++)
        {
            var row = stage.Layout[y];

            for (var x = 0; x < state.Width; x++)
            {
                var symbol = x < row.Length ? row[x] : '.';
                var center = new Vector2(x + 0.5f, y + 0.5f);

                if (symbol == 'X')
                    sim.EnemySpawns.Add(center);
                else if (symbol is >= '1' and <= '4')
                    sim.PlayerSpawns[ADTArenaTeams.All[symbol - '1']] = center;
                else if (symbol == 'E')
                    sim.Bases[new Vector2i(x, y)] = ADTArenaTeam.Blue;
                else if (symbol == 'F')
                    sim.Bases[new Vector2i(x, y)] = ADTArenaTeam.Red;

                state.Tiles.Add(symbol switch
                {
                    'B' => ADTArenaTanksTile.Brick,
                    'S' => ADTArenaTanksTile.Steel,
                    'W' => ADTArenaTanksTile.Water,
                    'G' => ADTArenaTanksTile.Bush,
                    'E' or 'F' => ADTArenaTanksTile.Base,
                    _ => ADTArenaTanksTile.Empty,
                });
            }
        }

        sim.Tanks.RemoveAll(tank => tank.Team == null);
        sim.Shells.Clear();
        sim.Queue.Clear();
        sim.Bots = 0;
        sim.SpawnIndex = 0;

        for (var bot = 0; bot < stage.Enemies.Count && bot < rule.Bots.Count; bot++)
        {
            for (var i = 0; i < stage.Enemies[bot]; i++)
            {
                sim.Queue.Add(bot);
            }
        }

        _random.Shuffle(sim.Queue);

        var now = _timing.CurTime;

        if (state.Versus)
        {
            sim.RespawnAt.Clear();

            foreach (var team in state.Players.Keys)
            {
                state.Lives[team] = rule.Lives;

                if (FindTank(sim, team) == null)
                    SpawnPlayer(game, team);
            }
        }

        foreach (var tank in sim.Tanks)
        {
            tank.Shooting = false;
            tank.Moving = false;

            if (tank.Team is not { } team || !sim.PlayerSpawns.TryGetValue(team, out var spawn))
                continue;

            tank.Position = spawn;
            tank.Facing = SpawnFacing(state, spawn);
            tank.ShieldUntil = now + intro + rule.ShieldTime;
            tank.Sync++;
        }

        sim.NextEnemySpawn = now + intro;
        sim.PhaseEnd = now + intro;
        state.Phase = intro > TimeSpan.Zero ? ADTArenaTanksPhase.Intro : ADTArenaTanksPhase.Playing;
        state.EnemiesLeft = sim.Queue.Count;
        state.Winner = null;

        _audio.PlayPvs(rule.StageSound, uid);
        Dirty(uid, state);
    }

    private static ADTArenaTanksDirection SpawnFacing(ADTArenaTanksComponent state, Vector2 spawn)
    {
        return spawn.Y < state.Height / 2f ? ADTArenaTanksDirection.Down : ADTArenaTanksDirection.Up;
    }

    private void OnPlayerJoined(Entity<ADTArenaTanksRuleComponent> ent, ref ADTArenaPlayerJoinedEvent args)
    {
        if (!TryComp<ADTArenaTanksComponent>(ent, out var state) || !TryComp<ADTArenaTanksSimComponent>(ent, out var sim))
            return;

        state.Players[args.Team] = args.User;
        state.Lives.TryAdd(args.Team, ent.Comp.Lives);

        if (!state.Versus)
            state.Scores.TryAdd(args.Team, 0);

        if (state.Lives[args.Team] > 0)
            SpawnPlayer((ent.Owner, ent.Comp, state, sim), args.Team);

        Dirty(ent, state);
    }

    private void OnPlayerLeft(Entity<ADTArenaTanksRuleComponent> ent, ref ADTArenaPlayerLeftEvent args)
    {
        if (!TryComp<ADTArenaTanksComponent>(ent, out var state) || !TryComp<ADTArenaTanksSimComponent>(ent, out var sim))
            return;

        var team = args.Team;
        state.Players.Remove(args.Team);
        sim.RespawnAt.Remove(args.Team);
        sim.Tanks.RemoveAll(tank => tank.Team == team);

        Dirty(ent, state);
    }

    private void OnSessionEnding(Entity<ADTArenaTanksRuleComponent> ent, ref ADTArenaSessionEndingEvent args)
    {
        RemComp<ADTArenaTanksComponent>(ent);
        RemComp<ADTArenaTanksSimComponent>(ent);
    }

    private void OnInput(Entity<ADTArenaTanksRuleComponent> ent, ref ADTArenaTanksInputMessage args)
    {
        if (!TryComp<ADTArenaTanksComponent>(ent, out var state) || !TryComp<ADTArenaTanksSimComponent>(ent, out var sim))
            return;

        if (FindTeam(state, args.Actor) is not { } team || FindTank(sim, team) is not { } tank || args.Sync != tank.Sync)
            return;

        tank.Fire = args.Fire;

        if (state.Phase != ADTArenaTanksPhase.Playing || args.Facing == ADTArenaTanksDirection.None)
        {
            tank.Moving = false;
            return;
        }

        var position = args.Position;
        var delta = Vector2.Abs(position - tank.Position);
        var distance = delta.X + delta.Y;

        if (!float.IsFinite(position.X)
            || !float.IsFinite(position.Y)
            || !ADTArenaTanksMovement.OnGrid(position)
            || distance > tank.Budget + ReportSlack
            || ADTArenaTanksMovement.HitsTiles(state, position)
            || EntersTank(sim, tank, position))
        {
            tank.Sync++;
            tank.Moving = false;
            return;
        }

        tank.Budget = Math.Max(0f, tank.Budget - distance);
        tank.Position = position;
        tank.Facing = args.Facing;
        tank.Moving = args.Moving;
    }

    private static bool EntersTank(ADTArenaTanksSimComponent sim, ADTArenaTanksSimTank tank, Vector2 position)
    {
        foreach (var other in sim.Tanks)
        {
            if (other != tank
                && ADTArenaTanksMovement.FootprintsMeet(other.Position, position)
                && !ADTArenaTanksMovement.FootprintsMeet(other.Position, tank.Position))
                return true;
        }

        return false;
    }

    private void OnUiClosed(Entity<ADTArenaTanksRuleComponent> ent, ref BoundUIClosedEvent args)
    {
        if (!TryComp<ADTArenaTanksComponent>(ent, out var state) || !TryComp<ADTArenaTanksSimComponent>(ent, out var sim))
            return;

        if (FindTeam(state, args.Actor) is not { } team || FindTank(sim, team) is not { } tank)
            return;

        tank.Fire = false;
        tank.Moving = false;
    }

    private static ADTArenaTeam? FindTeam(ADTArenaTanksComponent state, EntityUid user)
    {
        foreach (var (team, player) in state.Players)
        {
            if (player == user)
                return team;
        }

        return null;
    }

    private static ADTArenaTanksSimTank? FindTank(ADTArenaTanksSimComponent sim, ADTArenaTeam team)
    {
        foreach (var tank in sim.Tanks)
        {
            if (tank.Team == team)
                return tank;
        }

        return null;
    }

    private static ADTArenaTeam? Faction(ADTArenaTanksComponent state, ADTArenaTanksSimTank tank)
    {
        if (tank.Team is not { } team)
            return null;

        return state.Versus ? ADTArenaTeams.Side(team) : ADTArenaTeam.Blue;
    }

    private void SpawnPlayer(Entity<ADTArenaTanksRuleComponent, ADTArenaTanksComponent, ADTArenaTanksSimComponent> game, ADTArenaTeam team)
    {
        var (_, rule, state, sim) = game;
        var now = _timing.CurTime;

        if (!sim.PlayerSpawns.TryGetValue(team, out var spawn))
            return;

        if (Occupied(sim, spawn))
        {
            sim.RespawnAt[team] = now + TimeSpan.FromSeconds(0.5);
            return;
        }

        sim.RespawnAt.Remove(team);
        sim.Tanks.Add(new ADTArenaTanksSimTank
        {
            Id = sim.NextId++,
            Skin = (int) team,
            Team = team,
            Position = spawn,
            Facing = SpawnFacing(state, spawn),
            Speed = rule.PlayerSpeed,
            ShellSpeed = rule.ShellSpeed,
            FireDelay = rule.PlayerFireDelay,
            Health = 1,
            ShieldUntil = now + rule.ShieldTime,
        });
    }

    private static bool Occupied(ADTArenaTanksSimComponent sim, Vector2 position)
    {
        foreach (var tank in sim.Tanks)
        {
            if (ADTArenaTanksMovement.FootprintsMeet(tank.Position, position))
                return true;
        }

        return false;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;

        var query = EntityQueryEnumerator<ADTArenaTanksRuleComponent, ADTArenaTanksComponent, ADTArenaTanksSimComponent>();
        while (query.MoveNext(out var uid, out var rule, out var state, out var sim))
        {
            Entity<ADTArenaTanksRuleComponent, ADTArenaTanksComponent, ADTArenaTanksSimComponent> game = (uid, rule, state, sim);

            switch (state.Phase)
            {
                case ADTArenaTanksPhase.Intro:
                    if (now >= sim.PhaseEnd)
                        SetPhase(game, ADTArenaTanksPhase.Playing);

                    break;
                case ADTArenaTanksPhase.Playing:
                    Simulate(game, frameTime, now);
                    break;
                case ADTArenaTanksPhase.StageClear:
                    if (now >= sim.PhaseEnd)
                    {
                        state.Stage++;
                        LoadStage(game, rule.IntroTime);
                    }

                    break;
                case ADTArenaTanksPhase.GameOver:
                    if (now >= sim.PhaseEnd)
                        _finished.Add(uid);

                    continue;
            }

            state.Blasts.RemoveAll(blast => now - blast.Start > BlastLife);
            Publish(game);
        }

        foreach (var console in _finished)
        {
            _arena.EndSession(console);
        }

        _finished.Clear();
    }

    private void SetPhase(Entity<ADTArenaTanksRuleComponent, ADTArenaTanksComponent, ADTArenaTanksSimComponent> game, ADTArenaTanksPhase phase)
    {
        game.Comp2.Phase = phase;
        DirtyField(game.Owner, game.Comp2, nameof(ADTArenaTanksComponent.Phase));
    }

    private void Simulate(Entity<ADTArenaTanksRuleComponent, ADTArenaTanksComponent, ADTArenaTanksSimComponent> game, float frameTime, TimeSpan now)
    {
        var (_, _, state, sim) = game;

        foreach (var (team, respawn) in sim.RespawnAt)
        {
            if (now >= respawn)
                _respawning.Add(team);
        }

        foreach (var team in _respawning)
        {
            SpawnPlayer(game, team);
        }

        _respawning.Clear();

        if (!state.Versus)
            SpawnBot(game, now);

        foreach (var tank in sim.Tanks)
        {
            var fire = tank.Fire;

            if (tank.Team != null)
            {
                tank.Budget = Math.Min(tank.Budget + tank.Speed * frameTime * BudgetScale, tank.Speed * BudgetTime);
            }
            else
            {
                (var move, fire) = Think(game, tank, now);

                CollectOthers(sim, tank);
                tank.Blocked = ADTArenaTanksMovement.Drive(state, _others, ref tank.Position, ref tank.Facing, move, tank.Speed * frameTime, out var moved);
                tank.Moving = moved;
            }

            if (fire && now >= tank.NextShot && !tank.Shooting)
                Shoot(game, tank, now);
        }

        MoveShells(game, frameTime, now);

        if (state.Phase == ADTArenaTanksPhase.Playing)
            CheckRound(game, now);
    }

    private void CollectOthers(ADTArenaTanksSimComponent sim, ADTArenaTanksSimTank tank)
    {
        _others.Clear();

        foreach (var other in sim.Tanks)
        {
            if (other != tank)
                _others.Add(other.Position);
        }
    }

    private void Shoot(Entity<ADTArenaTanksRuleComponent, ADTArenaTanksComponent, ADTArenaTanksSimComponent> game, ADTArenaTanksSimTank tank, TimeSpan now)
    {
        var (uid, rule, _, sim) = game;

        tank.NextShot = now + tank.FireDelay;
        tank.Shooting = true;

        sim.Shells.Add(new ADTArenaTanksSimShell
        {
            Id = sim.NextId++,
            Owner = tank,
            Position = tank.Position + ADTArenaTanksMovement.ToVector(tank.Facing) * 0.5f,
            Facing = tank.Facing,
            Speed = tank.ShellSpeed,
        });

        _audio.PlayPvs(rule.ShotSound, uid);
    }

    private void CheckRound(Entity<ADTArenaTanksRuleComponent, ADTArenaTanksComponent, ADTArenaTanksSimComponent> game, TimeSpan now)
    {
        var (uid, rule, state, sim) = game;

        if (state.Versus)
        {
            foreach (var side in ADTArenaTeams.Sides)
            {
                if (!SideOut(state, side))
                    continue;

                WinRound(game, ADTArenaTeams.Opposite(side), now);
                return;
            }

            return;
        }

        var enemies = sim.Queue.Count + sim.Bots;

        if (enemies != state.EnemiesLeft)
        {
            state.EnemiesLeft = enemies;
            DirtyField(uid, state, nameof(ADTArenaTanksComponent.EnemiesLeft));
        }

        if (enemies == 0)
        {
            sim.PhaseEnd = now + rule.StageClearTime;
            StopShells(sim);
            SetPhase(game, ADTArenaTanksPhase.StageClear);
            return;
        }

        foreach (var (team, lives) in state.Lives)
        {
            if (state.Players.ContainsKey(team) && lives > 0)
                return;
        }

        GameOver(game, now);
    }

    private static bool SideOut(ADTArenaTanksComponent state, ADTArenaTeam side)
    {
        var players = false;

        foreach (var team in state.Players.Keys)
        {
            if (ADTArenaTeams.Side(team) != side)
                continue;

            players = true;

            if (state.Lives.GetValueOrDefault(team) > 0)
                return false;
        }

        return players;
    }

    private void WinRound(Entity<ADTArenaTanksRuleComponent, ADTArenaTanksComponent, ADTArenaTanksSimComponent> game, ADTArenaTeam winner, TimeSpan now)
    {
        var (uid, rule, state, sim) = game;

        if (state.Phase != ADTArenaTanksPhase.Playing)
            return;

        state.Winner = winner;
        state.Scores[winner] = state.Scores.GetValueOrDefault(winner) + 1;
        DirtyFields(uid, state, null, nameof(ADTArenaTanksComponent.Winner), nameof(ADTArenaTanksComponent.Scores));

        if (state.Scores[winner] >= rule.WinRounds)
        {
            GameOver(game, now);
            return;
        }

        sim.PhaseEnd = now + rule.StageClearTime;
        StopShells(sim);
        SetPhase(game, ADTArenaTanksPhase.StageClear);
    }

    private static void StopShells(ADTArenaTanksSimComponent sim)
    {
        foreach (var shell in sim.Shells)
        {
            shell.Spent = true;
            shell.Owner.Shooting = false;
        }
    }

    private void GameOver(Entity<ADTArenaTanksRuleComponent, ADTArenaTanksComponent, ADTArenaTanksSimComponent> game, TimeSpan now)
    {
        var (uid, rule, _, sim) = game;

        sim.PhaseEnd = now + rule.GameOverTime;
        StopShells(sim);

        foreach (var tank in sim.Tanks)
        {
            tank.Fire = false;
            tank.Moving = false;
        }

        _audio.PlayPvs(rule.GameOverSound, uid);
        SetPhase(game, ADTArenaTanksPhase.GameOver);
    }

    private void MoveShells(Entity<ADTArenaTanksRuleComponent, ADTArenaTanksComponent, ADTArenaTanksSimComponent> game, float frameTime, TimeSpan now)
    {
        var (_, _, state, sim) = game;

        foreach (var shell in sim.Shells)
        {
            var direction = ADTArenaTanksMovement.ToVector(shell.Facing);
            var remaining = shell.Speed * frameTime;

            while (remaining > 0f && !shell.Spent)
            {
                var step = Math.Min(ADTArenaTanksMovement.Step * 2f, remaining);
                remaining -= step;
                shell.Position += direction * step;

                HitTiles(game, shell, now);

                if (!shell.Spent)
                    HitTanks(game, shell, now);
            }
        }

        foreach (var shell in sim.Shells)
        {
            if (shell.Spent)
                continue;

            foreach (var other in sim.Shells)
            {
                if (other == shell || other.Spent || Faction(state, other.Owner) == Faction(state, shell.Owner))
                    continue;

                if (Vector2.DistanceSquared(other.Position, shell.Position) >= 0.09f)
                    continue;

                shell.Spent = true;
                other.Spent = true;
            }
        }

        foreach (var shell in sim.Shells)
        {
            if (shell.Spent)
                shell.Owner.Shooting = false;
        }

        sim.Shells.RemoveAll(shell => shell.Spent);
        sim.Tanks.RemoveAll(tank => tank.Health <= 0);
    }

    private void HitTiles(Entity<ADTArenaTanksRuleComponent, ADTArenaTanksComponent, ADTArenaTanksSimComponent> game, ADTArenaTanksSimShell shell, TimeSpan now)
    {
        var (uid, rule, state, sim) = game;
        var position = shell.Position;

        if (position.X < 0f || position.Y < 0f || position.X >= state.Width || position.Y >= state.Height)
        {
            shell.Spent = true;
            state.Blasts.Add(new ADTArenaTanksBlastState(Vector2.Clamp(position, Vector2.Zero, new Vector2(state.Width, state.Height)), now, false));
            return;
        }

        var vertical = shell.Facing is ADTArenaTanksDirection.Up or ADTArenaTanksDirection.Down;
        var spread = vertical ? new Vector2(ADTArenaTanksMovement.ShellHalfWidth, 0f) : new Vector2(0f, ADTArenaTanksMovement.ShellHalfWidth);
        var changed = HitTile(game, shell, position - spread, now);
        changed |= HitTile(game, shell, position + spread, now);

        if (!shell.Spent)
            return;

        state.Blasts.Add(new ADTArenaTanksBlastState(position, now, false));

        if (!changed)
            return;

        _audio.PlayPvs(rule.BrickSound, uid);
        DirtyField(uid, state, nameof(ADTArenaTanksComponent.Tiles));
    }

    private bool HitTile(Entity<ADTArenaTanksRuleComponent, ADTArenaTanksComponent, ADTArenaTanksSimComponent> game, ADTArenaTanksSimShell shell, Vector2 point, TimeSpan now)
    {
        var (uid, rule, state, sim) = game;
        var cell = ADTArenaTanksMovement.Cell(point);

        if (!ADTArenaTanksMovement.InBounds(state, cell.X, cell.Y))
            return false;

        var index = cell.Y * state.Width + cell.X;

        switch (state.Tiles[index])
        {
            case ADTArenaTanksTile.Brick:
                state.Tiles[index] = ADTArenaTanksTile.BrickCracked;
                shell.Spent = true;
                return true;
            case ADTArenaTanksTile.BrickCracked:
                state.Tiles[index] = ADTArenaTanksTile.Empty;
                shell.Spent = true;
                return true;
            case ADTArenaTanksTile.Steel:
                shell.Spent = true;
                return false;
            case ADTArenaTanksTile.Base:
                state.Tiles[index] = ADTArenaTanksTile.BaseDead;
                state.Blasts.Add(new ADTArenaTanksBlastState(new Vector2(cell.X + 0.5f, cell.Y + 0.5f), now, true));
                _audio.PlayPvs(rule.ExplodeSound, uid);
                shell.Spent = true;

                var owner = sim.Bases.GetValueOrDefault(cell, ADTArenaTeam.Blue);

                if (state.Versus)
                    WinRound(game, ADTArenaTeams.Opposite(owner), now);
                else if (state.Phase == ADTArenaTanksPhase.Playing)
                    GameOver(game, now);

                return true;
        }

        return false;
    }

    private void HitTanks(Entity<ADTArenaTanksRuleComponent, ADTArenaTanksComponent, ADTArenaTanksSimComponent> game, ADTArenaTanksSimShell shell, TimeSpan now)
    {
        var (uid, rule, state, sim) = game;
        var shooter = Faction(state, shell.Owner);

        foreach (var tank in sim.Tanks)
        {
            if (tank == shell.Owner || tank.Health <= 0)
                continue;

            if (!ADTArenaTanksMovement.Overlaps(tank.Position, shell.Position, ADTArenaTanksMovement.HalfSize))
                continue;

            var target = Faction(state, tank);

            if (target == null && shooter == null)
                continue;

            shell.Spent = true;

            if (target == shooter || now < tank.ShieldUntil)
                return;

            tank.Health--;

            if (tank.Health > 0)
                return;

            state.Blasts.Add(new ADTArenaTanksBlastState(tank.Position, now, true));
            _audio.PlayPvs(rule.ExplodeSound, uid);

            if (tank.Team is { } victim)
            {
                state.Lives[victim] = Math.Max(0, state.Lives.GetValueOrDefault(victim) - 1);

                if (state.Lives[victim] > 0)
                    sim.RespawnAt[victim] = now + rule.RespawnDelay;

                DirtyField(uid, state, nameof(ADTArenaTanksComponent.Lives));
                return;
            }

            sim.Bots--;

            if (shell.Owner.Team is { } killer)
            {
                state.Scores[killer] = state.Scores.GetValueOrDefault(killer) + tank.Points;
                DirtyField(uid, state, nameof(ADTArenaTanksComponent.Scores));
            }

            return;
        }
    }

    private void Publish(Entity<ADTArenaTanksRuleComponent, ADTArenaTanksComponent, ADTArenaTanksSimComponent> game)
    {
        var (uid, _, state, sim) = game;
        var now = _timing.CurTime;

        state.Tanks.Clear();

        foreach (var tank in sim.Tanks)
        {
            state.Tanks.Add(new ADTArenaTanksTankState(tank.Id, tank.Skin, tank.Team, tank.Position, tank.Facing, tank.Moving, now < tank.ShieldUntil, tank.Sync));
        }

        state.Shells.Clear();

        foreach (var shell in sim.Shells)
        {
            if (shell.Spent)
                continue;

            state.Shells.Add(new ADTArenaTanksShellState(shell.Id, shell.Owner.Id, shell.Position, shell.Facing));
        }

        DirtyFields(uid, state, null,
            nameof(ADTArenaTanksComponent.Tanks),
            nameof(ADTArenaTanksComponent.Shells),
            nameof(ADTArenaTanksComponent.Blasts));
    }
}
