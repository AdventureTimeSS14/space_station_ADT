using System.Numerics;
using Content.Shared.Doors.Components;
using Robust.Client.ComponentTrees;
using Robust.Client.GameObjects;
using Robust.Client.Timing;
using Robust.Shared.Map.Components;

namespace Content.Client.ADT.Shuttles.Systems;

public sealed partial class ADTGridCloakSystem
{
    [Dependency] private IClientGameTiming _clientTiming = default!;
    [Dependency] private OccluderSystem _occluder = default!;
    [Dependency] private SharedPointLightSystem _light = default!;

    private readonly Dictionary<EntityUid, ADTGridCloakCover> _frameCovers = new();
    private readonly Dictionary<EntityUid, EntityUid> _hiddenOccluders = new();
    private readonly Dictionary<EntityUid, EntityUid> _hiddenLights = new();

    private void InitializeOcclusion()
    {
        UpdatesAfter.Add(typeof(ContainerSystem));
        UpdatesBefore.Add(typeof(ClientOccluderSystem));
        UpdatesBefore.Add(typeof(LightTreeSystem));
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (_cloaks.Count == 0 && _hiddenOccluders.Count == 0 && _hiddenLights.Count == 0)
            return;

        using var _ = _clientTiming.StartStateApplicationArea();

        _frameCovers.Clear();
        foreach (var cloak in _cloaks)
        {
            if (!TryComp<MapGridComponent>(cloak, out var grid) ||
                !TryGetCover(cloak, grid, _eyeManager.CurrentEye, out var cover))
            {
                continue;
            }

            _frameCovers[cloak] = cover;

            if (cover.AboveEntities)
                HideContents(cover);
        }

        foreach (var (uid, grid) in _hiddenOccluders)
        {
            if (!ShouldStayHidden(uid, grid))
                RestoreOccluder(uid);
        }

        foreach (var (uid, grid) in _hiddenLights)
        {
            if (!ShouldStayHidden(uid, grid))
                RestoreLight(uid, grid);
        }
    }

    private void HideContents(ADTGridCloakCover cover)
    {
        var children = Transform(cover.Grid).ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            if (!IsCovered(cover, Transform(child).LocalPosition))
                continue;

            if (TryComp<OccluderComponent>(child, out var occluder) && occluder.Enabled)
            {
                _occluder.SetEnabled(child, false, occluder);
                _hiddenOccluders[child] = cover.Grid;
            }

            if (_light.TryGetLight(child, out var light) && !light.ContainerOccluded)
            {
                _light.SetContainerOccluded(child, true, light);
                _hiddenLights[child] = cover.Grid;
            }
        }
    }

    private bool ShouldStayHidden(EntityUid uid, EntityUid grid)
    {
        if (TerminatingOrDeleted(uid) || !_frameCovers.TryGetValue(grid, out var cover))
            return false;

        var xform = Transform(uid);
        return xform.ParentUid == grid && IsCovered(cover, xform.LocalPosition);
    }

    private void RestoreOccluder(EntityUid uid)
    {
        _hiddenOccluders.Remove(uid);

        if (TerminatingOrDeleted(uid))
            return;

        if (TryComp<DoorComponent>(uid, out var door) && door.State is DoorState.Open or DoorState.Opening)
            return;

        _occluder.SetEnabled(uid, true);
    }

    private void RestoreLight(EntityUid uid, EntityUid grid)
    {
        _hiddenLights.Remove(uid);

        if (TerminatingOrDeleted(uid))
            return;

        var parent = Transform(uid).ParentUid;
        if (parent == grid || !parent.IsValid())
            _light.SetContainerOccluded(uid, false);
    }

    private static bool IsCovered(ADTGridCloakCover cover, Vector2 position)
    {
        if (cover.Radius <= FullCoverRadius)
            return true;

        return Vector2.Distance(position, cover.Center) > cover.Radius - cover.Edge * 0.5f;
    }
}
