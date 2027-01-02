using System.Numerics;
using Content.Shared.ADT.Segmented.Components;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Server.ADT.SpaceWhale;

public sealed partial class ADTSpaceWhaleSystem
{
    private const float LayerSearchPadding = 4f;

    private readonly List<ADTSpaceWhaleHull> _hulls = new();

    private void UpdateLayers(Entity<ADTSpaceWhaleComponent, ADTSegmentedComponent> ent, TransformComponent xform)
    {
        var (uid, whale, segmented) = ent;

        CollectHulls(ent, xform);

        whale.OverHull = PlacePart(whale, uid, xform.LocalPosition, true);

        foreach (var run in whale.Surfaces)
        {
            run.Occupied = run.HeadInside;
        }

        foreach (var spawned in segmented.Spawned)
        {
            if (spawned is { } segment && !TerminatingOrDeleted(segment))
                whale.OverHull |= PlacePart(whale, segment, Transform(segment).LocalPosition, false);
        }

        whale.Surfaces.RemoveAll(run => !run.Occupied || TerminatingOrDeleted(run.Grid));
    }

    private void CollectHulls(Entity<ADTSpaceWhaleComponent, ADTSegmentedComponent> ent, TransformComponent xform)
    {
        _hulls.Clear();
        _nearGrids.Clear();

        var bounds = Box2.CenteredAround(xform.LocalPosition, Vector2.One);

        foreach (var spawned in ent.Comp2.Spawned)
        {
            if (spawned is { } segment && !TerminatingOrDeleted(segment))
                bounds = bounds.ExtendToContain(Transform(segment).LocalPosition);
        }

        var near = _nearGrids;
        _map.FindGridsIntersecting(xform.MapID, bounds.Enlarged(LayerSearchPadding), ref near, includeMap: false);

        foreach (var grid in near)
        {
            _hulls.Add(new ADTSpaceWhaleHull(grid, _transform.GetInvWorldMatrix(grid.Owner)));
        }
    }

    private bool PlacePart(ADTSpaceWhaleComponent whale, EntityUid part, Vector2 position, bool head)
    {
        var below = false;
        var submerged = false;

        foreach (var hull in _hulls)
        {
            var local = Vector2.Transform(position, hull.InvMatrix);
            var distance = GetHullDistance(hull.Grid, local, whale.HullMargin);

            if (distance > whale.HullMargin)
                continue;

            if (IsOnSurface(whale, hull.Grid, local, head))
                continue;

            below = true;
            submerged |= distance <= whale.HullCover;
        }

        _underfloor.SetLayer(part, below, submerged);
        return submerged;
    }

    private bool IsOnSurface(ADTSpaceWhaleComponent whale, EntityUid grid, Vector2 local, bool head)
    {
        foreach (var run in whale.Surfaces)
        {
            if (run.Grid != grid || head && !run.HeadInside)
                continue;

            var path = run.End - run.Start;
            var length = path.Length();
            var direction = path / length;
            var offset = local - run.Start;
            var progress = Vector2.Dot(offset, direction);

            if (progress < -whale.HeadReach || progress > length || Math.Abs(Vector2Helpers.Cross(direction, offset)) > whale.HullMargin)
                continue;

            run.Occupied = true;
            return true;
        }

        return false;
    }

    private float GetHullDistance(Entity<MapGridComponent> grid, Vector2 local, float range)
    {
        if (!grid.Comp.LocalAABB.Enlarged(range).Contains(local))
            return float.MaxValue;

        var size = grid.Comp.TileSize;
        var best = float.MaxValue;

        for (var x = (int) MathF.Floor((local.X - range) / size); x * size <= local.X + range; x++)
        {
            for (var y = (int) MathF.Floor((local.Y - range) / size); y * size <= local.Y + range; y++)
            {
                if (!_map.TryGetTileRef(grid, grid.Comp, new Vector2i(x, y), out var tile) || tile.Tile.IsEmpty)
                    continue;

                var closest = Vector2.Clamp(local, new Vector2(x, y) * size, new Vector2(x + 1, y + 1) * size);
                best = Math.Min(best, (closest - local).Length());
            }
        }

        return best;
    }

    private ADTSpaceWhaleSurface OpenSurface(ADTSpaceWhaleComponent whale, EntityUid grid, Vector2 start, Vector2 end)
    {
        CloseSurface(whale);

        var run = new ADTSpaceWhaleSurface(grid, start, end);
        whale.Surfaces.Add(run);
        return run;
    }

    private static void CloseSurface(ADTSpaceWhaleComponent whale)
    {
        foreach (var run in whale.Surfaces)
        {
            run.HeadInside = false;
        }
    }

    private static bool IsHeadOnSurface(ADTSpaceWhaleComponent whale)
    {
        foreach (var run in whale.Surfaces)
        {
            if (run.HeadInside)
                return true;
        }

        return false;
    }

    private bool IsSubmerged(EntityUid uid)
    {
        return _underfloor.IsSubmerged(uid);
    }

    private readonly record struct ADTSpaceWhaleHull(Entity<MapGridComponent> Grid, Matrix3x2 InvMatrix);
}
