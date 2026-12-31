using Content.Shared.ADT.Areas;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;

namespace Content.Shared.Silicons.StationAi;

public sealed partial class StationAiVisionSystem
{
    [Dependency] private EntityQuery<AreaGridComponent> _areaGridQuery = default!;

    private void CollectActiveSeeds(string? visionNetwork, bool fastPath)
    {
        FastPath = fastPath;
        _job.Data.Clear();
        foreach (var seed in _seeds)
        {
            if (!seed.Comp.Enabled || seed.Comp.VisionNetwork != visionNetwork ||
                seed.Comp.NeedsPower && !_power.IsPowered(seed.Owner) ||
                seed.Comp.NeedsAnchoring && !Transform(seed.Owner).Anchored)
                continue;

            _job.Data.Add(seed);
        }
    }

    private void AddNetworkArea(Entity<BroadphaseComponent, MapGridComponent> grid, Box2 bounds,
        string? network, HashSet<Vector2i> tiles)
    {
        if (network == null || !_areaGridQuery.TryComp(grid.Owner, out var areaGrid))
            return;

        var viewport = _maps.GetLocalTilesIntersecting(grid, grid, bounds, ignoreEmpty: false);
        while (viewport.MoveNext(out var tile))
        {
            if (areaGrid.Areas.TryGetValue(tile.GridIndices, out var area) && area.Id == network)
                tiles.Add(tile.GridIndices);
        }
    }
}
