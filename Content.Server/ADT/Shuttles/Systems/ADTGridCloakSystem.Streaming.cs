using System.Numerics;
using Content.Shared.ADT.Shuttles.Components;
using Content.Shared.Movement.Pulling.Components;
using Robust.Server.GameStates;
using Robust.Shared;
using Robust.Shared.Configuration;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;

namespace Content.Server.ADT.Shuttles.Systems;

public sealed partial class ADTGridCloakSystem
{
    private const int MinStreamStep = 10;
    private const float StreamTimeFraction = 0.8f;
    private const float StreamRangePadding = 8f;

    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private readonly List<EntityUid> _streaming = new();
    private readonly List<(EntityUid Uid, float Distance)> _streamRoots = new();
    private float _streamRange;

    private void InitializeStreaming()
    {
        Subs.CVar(_cfg, CVars.NetMaxUpdateRange, OnUpdateRangeChanged, true);
        SubscribeLocalEvent<ADTGridCloakViewerComponent, ExpandPvsEvent>(OnViewerExpandPvs);
    }

    private void OnUpdateRangeChanged(float range)
    {
        _streamRange = range * 0.5f + StreamRangePadding;
    }

    private void OnViewerExpandPvs(Entity<ADTGridCloakViewerComponent> ent, ref ExpandPvsEvent args)
    {
        AddThermalTargets(ent, ref args);
        AddCarriedEntities(ent, ref args);

        if (ent.Comp.Stream is not { } stream)
            return;

        args.VisMask |= CloakMask;
        args.Entities ??= new List<EntityUid>(ent.Comp.StreamCount);

        for (var i = 0; i < ent.Comp.StreamCount && i < stream.Count; i++)
        {
            if (!TerminatingOrDeleted(stream[i]))
                args.Entities.Add(stream[i]);
        }
    }

    private void AddCarriedEntities(Entity<ADTGridCloakViewerComponent> viewer, ref ExpandPvsEvent args)
    {
        if (viewer.Comp.CanSee ||
            Transform(viewer).GridUid is not { } grid ||
            !_hiddenGrids.Contains(grid))
        {
            return;
        }

        args.VisMask |= CloakMask;
        args.RecursiveEntities ??= new List<EntityUid>();
        args.RecursiveEntities.Add(GetGridChild(viewer, grid));

        if (TryComp<PullerComponent>(viewer, out var puller) &&
            puller.Pulling is { } pulled &&
            !TerminatingOrDeleted(pulled) &&
            Transform(pulled).GridUid == grid)
        {
            args.RecursiveEntities.Add(GetGridChild(pulled, grid));
        }
    }

    private EntityUid GetGridChild(EntityUid uid, EntityUid grid)
    {
        var parent = Transform(uid).ParentUid;
        while (parent.IsValid() && parent != grid)
        {
            uid = parent;
            parent = Transform(uid).ParentUid;
        }

        return uid;
    }

    private void StreamToBoarder(Entity<ADTGridCloakViewerComponent> viewer, Entity<ADTGridCloakComponent> cloak)
    {
        if (viewer.Comp.CanSee)
            return;

        if (!HasComp<ActorComponent>(viewer))
        {
            SetCanSee(viewer, true);
            return;
        }

        if (viewer.Comp.StreamGrid != cloak.Owner)
            ClearStream(viewer);

        viewer.Comp.StreamGrid = cloak;
        ResumeStream(viewer);
    }

    private bool TryStartBoarderStream(Entity<ADTGridCloakViewerComponent> viewer)
    {
        if (!viewer.Comp.Aboard ||
            viewer.Comp.StreamGrid is not { } grid ||
            viewer.Comp.Grid != grid ||
            !TryComp<ADTGridCloakComponent>(grid, out var cloak))
        {
            return false;
        }

        var position = _transform.GetWorldPosition(viewer);
        var center = Vector2.Transform(position, _transform.GetInvWorldMatrix(grid));
        StartStream(viewer, grid, BuildStream(grid, center, _streamRange), cloak.RevealTime);
        return true;
    }

    private void StreamToOutsiders(Entity<ADTGridCloakComponent> cloak)
    {
        if (!TryComp<MapGridComponent>(cloak, out var grid))
            return;

        var gridXform = Transform(cloak);
        var bounds = _transform.GetWorldMatrix(gridXform).TransformBox(grid.LocalAABB).Enlarged(_streamRange);
        List<EntityUid>? stream = null;

        var query = EntityQueryEnumerator<ADTGridCloakViewerComponent, ActorComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var viewer, out _, out var xform))
        {
            if (viewer.CanSee ||
                xform.MapID != gridXform.MapID ||
                !bounds.Contains(_transform.GetWorldPosition(xform)))
            {
                continue;
            }

            if (viewer.Stream != null && viewer.StreamGrid == cloak.Owner)
            {
                ResumeStream(uid);
                continue;
            }

            stream ??= BuildStream(cloak, grid.LocalAABB.Center, float.MaxValue);
            StartStream((uid, viewer), cloak, stream, cloak.Comp.DecloakTime);
        }
    }

    private void StartStream(
        Entity<ADTGridCloakViewerComponent> viewer,
        EntityUid grid,
        List<EntityUid> stream,
        float duration)
    {
        var ticks = MathF.Max(1f, duration * StreamTimeFraction * Timing.TickRate);

        viewer.Comp.Stream = stream;
        viewer.Comp.StreamGrid = grid;
        viewer.Comp.StreamCount = 0;
        viewer.Comp.StreamStep = Math.Max(MinStreamStep, (int) MathF.Ceiling(stream.Count / ticks));
        ResumeStream(viewer);
    }

    private void ResumeStream(EntityUid viewer)
    {
        if (!_streaming.Contains(viewer))
            _streaming.Add(viewer);
    }

    private void ClearStream(Entity<ADTGridCloakViewerComponent> viewer)
    {
        viewer.Comp.Stream = null;
        viewer.Comp.StreamGrid = null;
        viewer.Comp.StreamCount = 0;
        _streaming.Remove(viewer);
    }

    private void UpdateStreams()
    {
        for (var i = _streaming.Count - 1; i >= 0; i--)
        {
            var uid = _streaming[i];
            if (!TryComp<ADTGridCloakViewerComponent>(uid, out var viewer) ||
                viewer.Stream == null && !TryStartBoarderStream((uid, viewer)))
            {
                _streaming.RemoveAt(i);
                continue;
            }

            if (viewer.Stream == null)
                continue;

            if (viewer.StreamCount < viewer.Stream.Count)
            {
                viewer.StreamCount = Math.Min(viewer.StreamCount + viewer.StreamStep, viewer.Stream.Count);
                continue;
            }

            _streaming.RemoveAt(i);

            if (!viewer.Aboard || viewer.Grid != viewer.StreamGrid)
                continue;

            ClearStream((uid, viewer));
            SetCanSee((uid, viewer), true);
        }
    }

    private List<EntityUid> BuildStream(EntityUid grid, Vector2 center, float range)
    {
        _streamRoots.Clear();

        var children = Transform(grid).ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            var distance = Vector2.Distance(Transform(child).LocalPosition, center);
            if (distance <= range)
                _streamRoots.Add((child, distance));
        }

        _streamRoots.Sort(static (a, b) => a.Distance.CompareTo(b.Distance));

        var stream = new List<EntityUid>(_streamRoots.Count);
        foreach (var (uid, _) in _streamRoots)
        {
            AddToStream(uid, stream);
        }

        return stream;
    }

    private void AddToStream(EntityUid uid, List<EntityUid> stream)
    {
        if ((MetaData(uid).VisibilityMask & ~(CloakMask | EyeComponent.DefaultVisibilityMask)) != 0)
            return;

        stream.Add(uid);

        var children = Transform(uid).ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            AddToStream(child, stream);
        }
    }
}
