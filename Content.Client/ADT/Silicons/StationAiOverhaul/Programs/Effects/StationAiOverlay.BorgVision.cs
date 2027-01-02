using System.Numerics;
using Content.Shared.Silicons.StationAi;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;

namespace Content.Client.Silicons.StationAi;

public sealed partial class StationAiOverlay
{
    internal bool BorgMode { get; }
    private EntityUid? _viewGrid;
    private string? _viewNetwork;
    private Box2Rotated _viewBounds;

    public StationAiOverlay(bool borgMode) : this()
    {
        BorgMode = borgMode;
    }

    internal void UpdateCameraView(Entity<BroadphaseComponent, MapGridComponent> grid, Box2Rotated bounds, string? network)
    {
        if (_accumulator > 0f && _viewGrid == grid.Owner && _viewNetwork == network)
            return;

        _accumulator = Math.Clamp(_accumulator + _updateRate, 0f, _updateRate);
        _visibleTiles.Clear();
        _entManager.System<StationAiVisionSystem>().GetView(grid, bounds, _visibleTiles, visionNetwork: network);
        _viewGrid = grid.Owner;
        _viewNetwork = network;
        _viewBounds = bounds;
    }

    internal IReadOnlySet<Vector2i>? CameraTiles(EntityUid grid, Vector2 position) =>
        _viewGrid == grid && _viewNetwork == null && _viewBounds.Contains(position) ? _visibleTiles : null;
}
