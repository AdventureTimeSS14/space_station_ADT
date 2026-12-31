using System.Numerics;
using Content.Shared.ADT.Segmented.Components;
using Content.Shared.ADT.Shuttles;
using Content.Shared.ADT.Underfloor;
using Content.Shared.Shuttles.BUIStates;
using Content.Shared.Shuttles.Components;
using Robust.Server.Player;
using Robust.Shared.Map;

namespace Content.Server.ADT.Shuttles;

public sealed class ADTRadarBlipSystem : EntitySystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    private readonly List<(ADTRadarBlipData Data, float Range)> _blips = new();

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _blips.Clear();

        var query = EntityQueryEnumerator<ADTRadarBlipComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var blip, out var xform))
        {
            if (xform.MapID == MapId.Nullspace)
                continue;

            _blips.Add((CreateData((uid, blip), xform), blip.Range));
        }

        if (_blips.Count == 0)
            return;

        foreach (var session in _player.Sessions)
        {
            if (session.AttachedEntity is not { } viewer || !IsWatchingRadar(viewer))
                continue;

            var position = _transform.GetMapCoordinates(viewer);
            var visible = new List<ADTRadarBlipData>();

            foreach (var (data, range) in _blips)
            {
                if (data.Map == position.MapId && (data.Points[0] - position.Position).Length() <= range)
                    visible.Add(data);
            }

            if (visible.Count > 0)
                RaiseNetworkEvent(new ADTRadarBlipsEvent(visible), session);
        }
    }

    private bool IsWatchingRadar(EntityUid viewer)
    {
        foreach (var (_, key) in _ui.GetActorUis(viewer))
        {
            if (key is RadarConsoleUiKey or ShuttleConsoleUiKey)
                return true;
        }

        return false;
    }

    private ADTRadarBlipData CreateData(Entity<ADTRadarBlipComponent> ent, TransformComponent xform)
    {
        var points = new List<Vector2>
        {
            _transform.GetWorldPosition(xform),
        };

        if (TryComp<ADTSegmentedComponent>(ent, out var segmented))
        {
            for (var i = ent.Comp.SegmentStep - 1; i < segmented.Spawned.Count; i += ent.Comp.SegmentStep)
            {
                if (segmented.Spawned[i] is { } segment && !TerminatingOrDeleted(segment))
                    points.Add(_transform.GetWorldPosition(segment));
            }
        }

        var color = ent.Comp.Color;

        if (TryComp<ADTUnderfloorComponent>(ent, out var underfloor) && underfloor.Submerged)
            color = color.WithAlpha(ent.Comp.SubmergedAlpha);

        return new ADTRadarBlipData(GetNetEntity(ent.Owner), xform.MapID, points, color, ent.Comp.Size, ent.Comp.Sprite);
    }
}
