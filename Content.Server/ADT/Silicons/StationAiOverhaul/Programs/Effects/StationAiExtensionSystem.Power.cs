using System.Linq;
using Content.Server.Power.Components;
using Content.Server.Power.NodeGroups;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Examine;
using Content.Shared.NodeContainer;

namespace Content.Server.ADT.Silicons.StationAiOverhaul;

public sealed partial class StationAiExtensionSystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;

    private readonly HashSet<Entity<CableComponent>> _nearbyCables = new();
    private readonly HashSet<EntityUid> _visibleCables = new();
    private readonly HashSet<Vector2i> _powerTiles = new();

    private List<StationAiPowerReading> ReadCables(EntityUid brain, float range)
    {
        var result = new List<StationAiPowerReading>();
        if (!_ai.TryGetCore(brain, out var core) || core.Comp?.RemoteEntity is not { } eye)
            return result;

        var eyeXform = Transform(eye);
        if (!_ai.GetCameraView(brain, eyeXform.Coordinates, range, _powerTiles))
            return result;

        var position = _transform.GetWorldPosition(eyeXform);
        var grid = Transform(brain).GridUid;
        _nearbyCables.Clear();
        _visibleCables.Clear();
        _lookup.GetEntitiesInRange(eyeXform.Coordinates, range, _nearbyCables, LookupFlags.Static);
        foreach (var (cable, _) in _nearbyCables)
        {
            var xform = Transform(cable);
            if (xform.GridUid == grid &&
                System.Numerics.Vector2.DistanceSquared(position, _transform.GetWorldPosition(xform)) <= range * range &&
                _powerTiles.Contains(_transform.GetGridOrMapTilePosition(cable, xform)))
                _visibleCables.Add(cable);
        }
        foreach (var cable in _visibleCables)
        {
            if (!TryComp<NodeContainerComponent>(cable, out var nodes))
                continue;
            foreach (var node in nodes.Nodes.Values)
            {
                if (node.NodeGroup is not IBasePowerNet net)
                    continue;
                var neighbors = new List<NetEntity>();
                foreach (var neighbor in node.ReachableNodes)
                {
                    if (_visibleCables.Contains(neighbor.Owner))
                        neighbors.Add(GetNetEntity(neighbor.Owner));
                }
                neighbors.Sort((a, b) => a.Id.CompareTo(b.Id));
                result.Add(new StationAiPowerReading(GetNetEntity(cable), net.IsConnectedNetwork,
                    MathF.Round(net.NetworkNode.LastCombinedSupply), MathF.Round(net.NetworkNode.LastCombinedLoad), neighbors));
                break;
            }
        }
        result.Sort((a, b) => a.Cable.Id.CompareTo(b.Cable.Id));
        return result;
    }

    private void OnExamineCable(Entity<CableComponent> ent, ref ExaminedEvent args)
    {
        if (!_projects.IsRunning(args.Examiner, AiProjectId.PowerVision) ||
            !TryComp<StationAiSensorDisplayComponent>(args.Examiner, out var display))
            return;
        var cable = GetNetEntity(ent);
        var reading = display.Cables.FirstOrDefault(r => r.Cable == cable);
        if (reading != null)
            args.PushText(Loc.GetString("adt-ai-power-reading", ("supply", reading.Supply), ("load", reading.Load)));
    }
}
