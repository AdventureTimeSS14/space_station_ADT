using System.Numerics;
using Content.Shared.ADT.Shuttles.Components;
using Content.Shared.ADT.ThermalVision;
using Content.Shared.Body;
using Robust.Server.GameStates;
using Robust.Shared.Map.Components;

namespace Content.Server.ADT.Shuttles.Systems;

public sealed partial class ADTGridCloakSystem
{
    private void AddThermalTargets(Entity<ADTGridCloakViewerComponent> viewer, ref ExpandPvsEvent args)
    {
        if (_hiddenGrids.Count == 0 || viewer.Comp.CanSee)
            return;

        if (!TryComp<ThermalVisionComponent>(viewer, out var thermal) || thermal.State != ThermalVisionState.Full)
            return;

        var xform = Transform(viewer);
        var position = _transform.GetWorldPosition(xform);

        foreach (var grid in _hiddenGrids)
        {
            if (!TryComp<MapGridComponent>(grid, out var mapGrid))
                continue;

            var gridXform = Transform(grid);
            if (gridXform.MapID != xform.MapID)
                continue;

            var local = Vector2.Transform(position, _transform.GetInvWorldMatrix(gridXform));
            if (!mapGrid.LocalAABB.Enlarged(_streamRange).Contains(local))
                continue;

            args.VisMask |= CloakMask;
            args.RecursiveEntities ??= new List<EntityUid>();

            var children = gridXform.ChildEnumerator;
            while (children.MoveNext(out var child))
            {
                if (Vector2.Distance(Transform(child).LocalPosition, local) <= _streamRange)
                    CollectBodies(child, args.RecursiveEntities);
            }
        }
    }

    private void CollectBodies(EntityUid uid, List<EntityUid> bodies)
    {
        if (HasComp<BodyComponent>(uid))
        {
            if (!TerminatingOrDeleted(uid))
                bodies.Add(uid);

            return;
        }

        var children = Transform(uid).ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            if ((MetaData(child).Flags & MetaDataFlags.InContainer) == 0)
                CollectBodies(child, bodies);
        }
    }
}
