using System.Numerics;
using Content.Shared.ADT.Arena;
using Content.Shared.ADT.Arena.Components;
using Robust.Client.ResourceManagement;
using Robust.Shared.Timing;

namespace Content.Client.ADT.Arena;

public sealed class ADTArenaTanksSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IResourceCache _cache = default!;

    private static readonly TimeSpan ShellLife = TimeSpan.FromSeconds(2);

    private readonly Dictionary<EntityUid, ADTArenaTanksView> _views = new();
    private readonly HashSet<int> _seen = new();
    private readonly List<Vector2> _others = new();

    public ADTArenaTanksRenderer Renderer { get; private set; } = default!;

    public override void Initialize()
    {
        base.Initialize();

        Renderer = new ADTArenaTanksRenderer(_cache);

        SubscribeLocalEvent<ADTArenaTanksComponent, AfterAutoHandleStateEvent>(OnState);
        SubscribeLocalEvent<ADTArenaTanksComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnState(Entity<ADTArenaTanksComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        var view = GetView(ent);
        var alpha = view.Alpha;

        _seen.Clear();

        foreach (var tank in ent.Comp.Tanks)
        {
            _seen.Add(tank.Id);

            var from = view.Tanks.TryGetValue(tank.Id, out var path) && Vector2.DistanceSquared(path.To, tank.Position) < 1f
                ? Vector2.Lerp(path.From, path.To, alpha)
                : tank.Position;

            view.Tanks[tank.Id] = (from, tank.Position);
        }

        foreach (var id in view.Tanks.Keys)
        {
            if (!_seen.Contains(id))
                view.Tanks.Remove(id);
        }

        _seen.Clear();

        foreach (var shell in ent.Comp.Shells)
        {
            _seen.Add(shell.Id);

            var from = view.Shells.TryGetValue(shell.Id, out var path)
                ? Vector2.Lerp(path.From, path.To, alpha)
                : shell.Position;

            view.Shells[shell.Id] = (from, shell.Position);
        }

        foreach (var id in view.Shells.Keys)
        {
            if (!_seen.Contains(id))
                view.Shells.Remove(id);
        }

        view.Received = _timing.RealTime;
    }

    private void OnShutdown(Entity<ADTArenaTanksComponent> ent, ref ComponentShutdown args)
    {
        _views.Remove(ent.Owner);
    }

    public ADTArenaTanksInputMessage? Control(Entity<ADTArenaTanksComponent> game, EntityUid local, ADTArenaTanksDirection move, bool fire, float frameTime)
    {
        var view = GetView(game);
        var state = game.Comp;

        if (FindOwn(state, local) is not { } server)
        {
            view.LocalId = null;
            view.LocalShells.Clear();
            return null;
        }

        var playing = state.Phase == ADTArenaTanksPhase.Playing;

        if (view.LocalId != server.Id || view.LocalSync != server.Sync || !playing)
        {
            view.LocalId = server.Id;
            view.LocalSync = server.Sync;
            view.LocalPosition = server.Position;
            view.LocalFacing = server.Facing;
        }

        if (!playing)
        {
            move = ADTArenaTanksDirection.None;
            fire = false;
            view.LocalShells.Clear();
        }

        CollectOthers(state, view);
        ADTArenaTanksMovement.Drive(state, _others, ref view.LocalPosition, ref view.LocalFacing, move, state.PlayerSpeed * frameTime, out var moved);
        view.LocalMoving = moved;

        UpdateShells(state, view, fire, frameTime);

        var changed = view.LocalMoving != view.SentMoving || view.LocalFacing != view.SentFacing || fire != view.SentFire;
        var due = view.LocalMoving && _timing.RealTime >= view.NextSend;

        if (!changed && !due)
            return null;

        view.NextSend = _timing.RealTime + _timing.TickPeriod;
        view.SentMoving = view.LocalMoving;
        view.SentFacing = view.LocalFacing;
        view.SentFire = fire;

        return new ADTArenaTanksInputMessage(view.LocalPosition, view.LocalFacing, view.LocalMoving, fire, view.LocalSync);
    }

    private void UpdateShells(ADTArenaTanksComponent state, ADTArenaTanksView view, bool fire, float frameTime)
    {
        var now = _timing.CurTime;

        if (fire && now >= view.NextShot && view.LocalShells.Count == 0 && !ServerShellInFlight(state, view.LocalId))
        {
            view.NextShot = now + state.PlayerFireDelay;
            view.LocalShells.Add(new ADTArenaTanksLocalShell
            {
                Position = view.LocalPosition + ADTArenaTanksMovement.ToVector(view.LocalFacing) * 0.5f,
                Facing = view.LocalFacing,
                Expire = now + ShellLife,
            });
        }

        for (var i = view.LocalShells.Count - 1; i >= 0; i--)
        {
            var shell = view.LocalShells[i];
            shell.Position += ADTArenaTanksMovement.ToVector(shell.Facing) * state.ShellSpeed * frameTime;

            if (now > shell.Expire || ADTArenaTanksMovement.ShellBlocked(state, shell.Position) || HitsOther(state, view, shell.Position))
                view.LocalShells.RemoveAt(i);
        }
    }

    private static bool ServerShellInFlight(ADTArenaTanksComponent state, int? owner)
    {
        foreach (var shell in state.Shells)
        {
            if (shell.Owner == owner)
                return true;
        }

        return false;
    }

    private bool HitsOther(ADTArenaTanksComponent state, ADTArenaTanksView view, Vector2 position)
    {
        foreach (var tank in state.Tanks)
        {
            if (tank.Id != view.LocalId && ADTArenaTanksMovement.Overlaps(InterpolatedPosition(view, tank), position, ADTArenaTanksMovement.HalfSize))
                return true;
        }

        return false;
    }

    private void CollectOthers(ADTArenaTanksComponent state, ADTArenaTanksView view)
    {
        _others.Clear();

        foreach (var tank in state.Tanks)
        {
            if (tank.Id != view.LocalId)
                _others.Add(tank.Position);
        }
    }

    private static Vector2 InterpolatedPosition(ADTArenaTanksView view, ADTArenaTanksTankState tank)
    {
        return view.Tanks.TryGetValue(tank.Id, out var path)
            ? Vector2.Lerp(path.From, path.To, view.Alpha)
            : tank.Position;
    }

    private static ADTArenaTanksTankState? FindOwn(ADTArenaTanksComponent state, EntityUid local)
    {
        foreach (var (team, user) in state.Players)
        {
            if (user != local)
                continue;

            foreach (var tank in state.Tanks)
            {
                if (tank.Team == team)
                    return tank;
            }
        }

        return null;
    }

    public ADTArenaTanksView GetView(EntityUid uid)
    {
        if (!_views.TryGetValue(uid, out var view))
        {
            view = new ADTArenaTanksView();
            _views[uid] = view;
        }

        var period = (float) _timing.TickPeriod.TotalSeconds;
        view.Alpha = Math.Clamp((float) (_timing.RealTime - view.Received).TotalSeconds / period, 0f, 1f);
        return view;
    }
}
