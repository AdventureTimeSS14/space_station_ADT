using System.Numerics;
using Content.Shared.ADT.Arena;
using Content.Shared.ADT.Arena.Components;
using Robust.Shared.Random;

namespace Content.Server.ADT.Arena;

public sealed partial class ADTArenaTanksSystem
{
    private readonly PriorityQueue<Vector2i, int> _frontier = new();
    private readonly Dictionary<Vector2i, int> _costs = new();
    private readonly Dictionary<Vector2i, Vector2i> _came = new();

    private void SpawnBot(Entity<ADTArenaTanksRuleComponent, ADTArenaTanksComponent, ADTArenaTanksSimComponent> game, TimeSpan now)
    {
        var (_, rule, _, sim) = game;

        if (sim.Queue.Count == 0 || sim.EnemySpawns.Count == 0 || sim.Bots >= rule.MaxEnemiesOnField || now < sim.NextEnemySpawn)
            return;

        sim.NextEnemySpawn = now + rule.EnemySpawnDelay;

        var spawn = sim.EnemySpawns[sim.SpawnIndex++ % sim.EnemySpawns.Count];

        if (Occupied(sim, spawn))
            return;

        var index = sim.Queue[^1];
        var bot = rule.Bots[index];
        sim.Queue.RemoveAt(sim.Queue.Count - 1);
        sim.Bots++;

        sim.Tanks.Add(new ADTArenaTanksSimTank
        {
            Id = sim.NextId++,
            Skin = ADTArenaTanksMovement.BotSkin + index,
            Position = spawn,
            Facing = ADTArenaTanksDirection.Down,
            Speed = bot.Speed,
            ShellSpeed = bot.ShellSpeed,
            FireDelay = bot.FireDelay,
            Health = bot.Health,
            Points = bot.Points,
            NextShot = now + bot.FireDelay,
            HuntsBase = _random.Prob(rule.HuntBaseChance),
        });
    }

    private (ADTArenaTanksDirection Move, bool Fire) Think(Entity<ADTArenaTanksRuleComponent, ADTArenaTanksComponent, ADTArenaTanksSimComponent> game, ADTArenaTanksSimTank tank, TimeSpan now)
    {
        var (_, rule, state, sim) = game;
        var cell = ADTArenaTanksMovement.Cell(tank.Position);

        foreach (var direction in ADTArenaTanksMovement.Directions)
        {
            if (InSight(state, sim, cell, direction))
                return (direction, direction == tank.Facing);
        }

        if (now < tank.WanderUntil)
            return (tank.Wander, _random.Prob(0.05f));

        if (now >= tank.NextThink)
        {
            tank.NextThink = now + rule.ThinkDelay;
            FindPath(state, cell, Goal(sim, tank, cell), tank.Path);
        }

        while (tank.Path.Count > 0 && tank.Path[0] == cell)
        {
            tank.Path.RemoveAt(0);
        }

        if (tank.Path.Count == 0)
            return (ADTArenaTanksDirection.Down, _random.Prob(0.05f));

        var next = tank.Path[0];
        var delta = next - cell;

        var step = delta.X switch
        {
            > 0 => ADTArenaTanksDirection.Right,
            < 0 => ADTArenaTanksDirection.Left,
            _ => delta.Y > 0 ? ADTArenaTanksDirection.Down : ADTArenaTanksDirection.Up,
        };

        var breach = ADTArenaTanksMovement.GetTile(state, next.X, next.Y) is ADTArenaTanksTile.Brick or ADTArenaTanksTile.BrickCracked;

        if (tank.Blocked && !breach && _random.Prob(0.3f))
        {
            tank.Wander = ADTArenaTanksMovement.Directions[_random.Next(ADTArenaTanksMovement.Directions.Length)];
            tank.WanderUntil = now + TimeSpan.FromSeconds(0.6);
            tank.NextThink = now;
            return (tank.Wander, false);
        }

        return (step, (breach && tank.Facing == step) || _random.Prob(0.02f));
    }

    private static Vector2i Goal(ADTArenaTanksSimComponent sim, ADTArenaTanksSimTank tank, Vector2i cell)
    {
        Vector2i? home = null;

        foreach (var position in sim.Bases.Keys)
        {
            home = position;
            break;
        }

        if (tank.HuntsBase && home is { } target)
            return target;

        var best = float.MaxValue;
        var goal = home ?? cell;

        foreach (var other in sim.Tanks)
        {
            if (other.Team == null)
                continue;

            var distance = Vector2.DistanceSquared(other.Position, tank.Position);

            if (distance >= best)
                continue;

            best = distance;
            goal = ADTArenaTanksMovement.Cell(other.Position);
        }

        return goal;
    }

    private void FindPath(ADTArenaTanksComponent state, Vector2i from, Vector2i to, List<Vector2i> path)
    {
        path.Clear();
        _frontier.Clear();
        _costs.Clear();
        _came.Clear();

        _frontier.Enqueue(from, 0);
        _costs[from] = 0;

        while (_frontier.TryDequeue(out var current, out _))
        {
            if (current == to)
                break;

            foreach (var direction in ADTArenaTanksMovement.Directions)
            {
                var offset = ADTArenaTanksMovement.ToVector(direction);
                var next = current + new Vector2i((int) offset.X, (int) offset.Y);

                if (!ADTArenaTanksMovement.InBounds(state, next.X, next.Y))
                    continue;

                var step = ADTArenaTanksMovement.GetTile(state, next.X, next.Y) switch
                {
                    ADTArenaTanksTile.Steel or ADTArenaTanksTile.Water => -1,
                    ADTArenaTanksTile.Brick => 4,
                    ADTArenaTanksTile.BrickCracked => 3,
                    _ => 1,
                };

                if (step < 0)
                    continue;

                var cost = _costs[current] + step;

                if (_costs.TryGetValue(next, out var known) && known <= cost)
                    continue;

                _costs[next] = cost;
                _came[next] = current;
                _frontier.Enqueue(next, cost);
            }
        }

        if (!_came.ContainsKey(to))
            return;

        for (var node = to; node != from; node = _came[node])
        {
            path.Add(node);
        }

        path.Reverse();
    }

    private static bool InSight(ADTArenaTanksComponent state, ADTArenaTanksSimComponent sim, Vector2i from, ADTArenaTanksDirection direction)
    {
        var offset = ADTArenaTanksMovement.ToVector(direction);
        var step = new Vector2i((int) offset.X, (int) offset.Y);

        for (var cell = from + step; ADTArenaTanksMovement.InBounds(state, cell.X, cell.Y); cell += step)
        {
            var tile = ADTArenaTanksMovement.GetTile(state, cell.X, cell.Y);

            if (tile == ADTArenaTanksTile.Base)
                return true;

            if (tile is ADTArenaTanksTile.Steel or ADTArenaTanksTile.Brick or ADTArenaTanksTile.BrickCracked)
                return false;

            var center = new Vector2(cell.X + 0.5f, cell.Y + 0.5f);

            foreach (var tank in sim.Tanks)
            {
                if (tank.Team != null && ADTArenaTanksMovement.Overlaps(tank.Position, center, 0.6f))
                    return true;
            }
        }

        return false;
    }
}
