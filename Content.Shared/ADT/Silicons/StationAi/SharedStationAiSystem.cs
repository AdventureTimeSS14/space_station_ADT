using System.Numerics;
using Content.Shared.Intellicard;
using Content.Shared.Interaction;
using Content.Shared.StationAi;
using Robust.Shared.Map;

namespace Content.Shared.Silicons.StationAi;

public abstract partial class SharedStationAiSystem
{
    private int GetDownloadTime(EntityUid? brain, IntellicardComponent card)
    {
        var ev = new GetStationAiDownloadTimeEvent(card.DownloadTime);
        if (brain != null)
            RaiseLocalEvent(brain.Value, ref ev);
        return ev.DownloadTime;
    }

    protected bool CanUseCameras(EntityUid observer)
    {
        var ev = new StationAiCameraAccessAttemptEvent();
        RaiseLocalEvent(observer, ref ev);
        return !ev.Cancelled;
    }

    private void OnAiBuiCheck(Entity<StationAiWhitelistComponent> ent, ref BoundUserInterfaceCheckRangeEvent args)
    {
        if (!HasComp<StationAiHeldComponent>(args.Actor))
            return;

        args.Result = BoundUserInterfaceRangeResult.Fail;
        if (CanUseCameras(args.Actor) &&
            IsInCameraRange(Transform(args.Target).Coordinates, args.Actor.Comp.GridUid, GetVisionNetwork(args.Actor), fastPath: true))
            args.Result = BoundUserInterfaceRangeResult.Pass;
    }

    private void OnAiInRange(Entity<StationAiOverlayComponent> ent, ref InRangeOverrideEvent args)
    {
        args.Handled = true;
        args.InRange = CanUseCameras(ent) &&
            IsInCameraRange(Transform(args.Target).Coordinates, Transform(args.User).GridUid, ent.Comp.VisionNetwork);
    }

    protected string? GetVisionNetwork(EntityUid observer) => CompOrNull<StationAiOverlayComponent>(observer)?.VisionNetwork;

    public bool IsOnCamera(EntityUid observer, EntityUid target) =>
        IsOnCamera(observer, Transform(target).Coordinates);

    public bool IsOnCamera(EntityUid observer, EntityCoordinates target) =>
        CanUseCameras(observer) &&
        IsInCameraRange(target, Transform(observer).GridUid, GetVisionNetwork(observer));

    public bool GetCameraView(EntityUid observer, EntityCoordinates center, float range, HashSet<Vector2i> tiles)
    {
        tiles.Clear();
        if (!CanUseCameras(observer) ||
            _xforms.GetGrid(center) is not { } gridUid || gridUid != Transform(observer).GridUid ||
            !_gridQuery.TryComp(gridUid, out var grid) || !_broadphaseQuery.TryComp(gridUid, out var broadphase))
            return false;

        var origin = _xforms.ToMapCoordinates(center);
        var radius = new Vector2(range);
        lock (_vision)
        {
            _vision.GetView((gridUid, broadphase, grid), new Box2Rotated(origin.Position - radius, origin.Position + radius),
                tiles, visionNetwork: GetVisionNetwork(observer));
        }
        return true;
    }

    private bool IsInCameraRange(EntityCoordinates coordinates, EntityUid? observerGrid, string? visionNetwork, bool fastPath = false)
    {
        if (_xforms.GetGrid(coordinates) is not { } gridUid || gridUid != observerGrid || !_gridQuery.TryComp(gridUid, out var grid) ||
            !_broadphaseQuery.TryComp(gridUid, out var broadphase))
            return false;

        var tile = Maps.LocalToTile(gridUid, grid, coordinates);
        lock (_vision)
        {
            return _vision.IsAccessible((gridUid, broadphase, grid), tile, fastPath: fastPath, visionNetwork: visionNetwork);
        }
    }

    public void SetVisionNetwork(Entity<StationAiVisionComponent> ent, string? visionNetwork)
    {
        if (ent.Comp.VisionNetwork == visionNetwork)
            return;

        ent.Comp.VisionNetwork = visionNetwork;
        Dirty(ent.Owner, ent.Comp);
    }

    public void SetVisionRange(Entity<StationAiVisionComponent> ent, float range)
    {
        ent.Comp.Range = range;
        Dirty(ent.Owner, ent.Comp);
    }
}
