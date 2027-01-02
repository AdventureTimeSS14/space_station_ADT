using System.Linq;
using Content.Server.Administration.Logs;
using Content.Shared.ADT.Areas;
using Content.Shared.ADT.Cult;
using Content.Shared.Database;
using Content.Shared.Doors.Components;
using Content.Shared.Jittering;
using Content.Shared.Maps;
using Content.Shared.Popups;
using Content.Shared.Station;
using Content.Shared.Station.Components;
using Content.Shared.Tag;
using Content.Shared.Wall;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.ADT.Cult;

public sealed partial class ADTCultSystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private SharedJitteringSystem _jittering = default!;
    [Dependency] private SharedStationSystem _station = default!;

    private const int AnnouncementCount = 4;

    private static readonly Vector2i[] Neighbors =
    {
        new(1, 0), new(-1, 0), new(0, 1), new(0, -1), new(1, 1), new(1, -1), new(-1, 1), new(-1, -1),
    };

    private void InitializeCapture()
    {
        SubscribeLocalEvent<ADTCultCaptureComponent, ComponentShutdown>(OnCaptureShutdown);
    }

    public bool IsTerritory(Entity<ADTCultRuleComponent> cult, EntityCoordinates coordinates)
    {
        if (_transform.GetGrid(coordinates) is not { } grid)
            return false;

        if (grid == cult.Comp.Heaven)
            return true;

        if (cult.Comp.Territory.Count == 0 || !TryComp<MapGridComponent>(grid, out var mapGrid))
            return false;

        return IsTerritory(cult, grid, _map.CoordinatesToTile(grid, mapGrid, coordinates));
    }

    private bool IsTerritory(Entity<ADTCultRuleComponent> cult, EntityUid grid, Vector2i tile)
    {
        if (!TryComp<AreaGridComponent>(grid, out var areas))
            return false;

        if (areas.Areas.TryGetValue(tile, out var area))
            return cult.Comp.Territory.Contains((grid, area.Id));

        foreach (var offset in Neighbors)
        {
            if (areas.Areas.TryGetValue(tile + offset, out var near) && cult.Comp.Territory.Contains((grid, near.Id)))
                return true;
        }

        return false;
    }

    private EntityUid? GetWall(EntityUid grid, Vector2i tile)
    {
        if (!TryComp<MapGridComponent>(grid, out var mapGrid))
            return null;

        foreach (var uid in _map.GetAnchoredEntities((grid, mapGrid), tile))
        {
            if (HasComp<WallComponent>(uid))
                return uid;
        }

        return null;
    }

    private bool CanCapture(Entity<ADTCultRuleComponent> cult, EntityUid rune, EntityUid user)
    {
        if (cult.Comp.Capturing)
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-capture-busy"), user, user);
            return false;
        }

        var coordinates = Transform(rune).Coordinates;
        if (Transform(rune).GridUid is not { } grid
            || !HasComp<StationMemberComponent>(grid)
            || !TryComp<AreaGridComponent>(grid, out var areas)
            || !_areas.TryGetArea(coordinates, out var area))
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-capture-unmarked"), user, user);
            return false;
        }

        if (cult.Comp.Territory.Contains((grid, area.Value.Id)))
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-capture-owned"), user, user);
            return false;
        }

        if (areas.Areas.Values.Count(id => id.Id == area.Value.Id) >= cult.Comp.MinAreaTiles)
            return true;

        Popup.PopupEntity(Loc.GetString("adt-cult-capture-small"), user, user);
        return false;
    }

    private void StartCapture(Entity<ADTCultRuleComponent> cult, Entity<ADTCultRuneComponent> rune, EntityUid user)
    {
        var xform = Transform(rune);
        if (xform.GridUid is not { } grid
            || !TryComp<AreaGridComponent>(grid, out var areas)
            || !_areas.TryGetArea(xform.Coordinates, out var area)
            || rune.Comp.SpawnedPrototype is not { } proto)
            return;

        cult.Comp.Capturing = true;
        rune.Comp.SingleUse = true;

        var statue = Spawn(proto, xform.Coordinates);
        rune.Comp.Spawned = statue;

        var capture = EnsureComp<ADTCultCaptureComponent>(statue);
        capture.Rune = rune;
        capture.Grid = grid;
        capture.Area = area.Value.Id;
        capture.Next = _timing.CurTime + capture.Interval;

        if (IsTerritory(cult, Transform(user).Coordinates))
            capture.Interval /= 2;

        FillCaptureQueue(cult, capture, areas);

        _adminLog.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(user):user} started the cult capture of {capture.Area} at {xform.Coordinates}");

        if (_station.GetOwningStation(grid) is { } station)
        {
            _chatSystem.DispatchStationAnnouncement(station,
                Loc.GetString($"adt-cult-capture-announcement-{_random.Next(1, AnnouncementCount + 1)}", ("area", GetAreaName(capture.Area))),
                announcementSound: cult.Comp.CaptureAnnouncementSound,
                colorOverride: Color.Gold);
        }
    }

    private string GetAreaName(EntProtoId area)
    {
        return ProtoMan.Resolve(area, out var proto) ? proto.Name : area.Id;
    }

    private void FillCaptureQueue(Entity<ADTCultRuleComponent> cult, ADTCultCaptureComponent capture, AreaGridComponent areas)
    {
        if (!TryComp<MapGridComponent>(capture.Grid, out var grid))
            return;

        var tiles = new HashSet<Vector2i>();
        foreach (var (tile, area) in areas.Areas)
        {
            if (area.Id != capture.Area.Id)
                continue;

            tiles.Add(tile);

            foreach (var offset in Neighbors)
            {
                if (!areas.Areas.ContainsKey(tile + offset) && GetWall(capture.Grid, tile + offset) != null)
                    tiles.Add(tile + offset);
            }
        }

        foreach (var tile in tiles)
        {
            capture.Queue.AddRange(GetConvertible(cult, (capture.Grid, grid), tile));
        }

        _random.Shuffle(capture.Queue);
    }

    private IEnumerable<(EntityUid? Entity, Vector2i Tile)> GetConvertible(Entity<ADTCultRuleComponent> cult, Entity<MapGridComponent> grid, Vector2i tile)
    {
        foreach (var uid in _map.GetAnchoredEntities(grid, tile).ToList())
        {
            var id = MetaData(uid).EntityPrototype?.ID ?? string.Empty;

            if (HasComp<WallComponent>(uid) && !cult.Comp.Walls.Contains(id) || HasComp<AirlockComponent>(uid))
                yield return (uid, tile);
        }

        if (!_map.TryGetTileRef(grid, grid.Comp, tile, out var tileRef) || _turf.IsSpace(tileRef))
            yield break;

        if (!cult.Comp.Floors.Contains(_turf.GetContentTileDefinition(tileRef).ID) && GetWall(grid, tile) == null)
            yield return (null, tile);
    }

    private bool Religify(Entity<ADTCultRuleComponent> cult, Entity<MapGridComponent> grid, EntityUid? target, Vector2i tile)
    {
        if (target is not { } uid)
        {
            if (!_map.TryGetTileRef(grid, grid.Comp, tile, out var tileRef) || _turf.IsSpace(tileRef))
                return false;

            if (cult.Comp.Floors.Contains(_turf.GetContentTileDefinition(tileRef).ID))
                return false;

            return _tile.ReplaceTile(tileRef, ProtoMan.Index(_random.Pick(cult.Comp.Floors)));
        }

        if (TerminatingOrDeleted(uid) || !Transform(uid).Anchored)
            return false;

        var isDoor = HasComp<AirlockComponent>(uid);
        var coordinates = Transform(uid).Coordinates;
        var rotation = Transform(uid).LocalRotation;
        var original = MetaData(uid).EntityPrototype?.ID;

        Del(uid);

        var spawned = SpawnAttachedTo(isDoor ? cult.Comp.Door : _random.Pick(cult.Comp.Walls), coordinates);
        _transform.SetLocalRotation(spawned, isDoor ? rotation : Angle.Zero);
        EnsureComp<ADTCultConvertedComponent>(spawned).Original = original;
        return true;
    }

    private void UpdateCapture()
    {
        var query = EntityQueryEnumerator<ADTCultCaptureComponent>();
        while (query.MoveNext(out var uid, out var capture))
        {
            if (capture.Finished || !capture.Grid.IsValid() || _timing.CurTime < capture.Next || !TryGetCult(out var cult))
                continue;

            if (!TryComp<MapGridComponent>(capture.Grid, out var grid) || TerminatingOrDeleted(capture.Rune))
            {
                ShatterStatue(uid);
                QueueDel(uid);
                continue;
            }

            capture.Next = _timing.CurTime + capture.Interval;

            while (capture.Index < capture.Queue.Count)
            {
                var (target, tile) = capture.Queue[capture.Index];
                capture.Index++;

                if (!Religify(cult, (capture.Grid, grid), target, tile))
                    continue;

                Spawn(capture.Effect, _map.GridTileToLocal(capture.Grid, grid, tile));
                break;
            }

            var quarter = capture.Queue.Count == 0 ? 4 : capture.Index * 4 / capture.Queue.Count;
            if (quarter > capture.Quarter && quarter < 4)
            {
                capture.Quarter = quarter;
                SendMessage(cult, Loc.GetString("adt-cult-capture-progress", ("area", GetAreaName(capture.Area)), ("percent", quarter * 25)), size: 12);
            }

            _jittering.DoJitter(uid, capture.Interval, true, 4, 8);

            if (capture.Index < capture.Queue.Count)
                continue;

            capture.Finished = true;
            cult.Comp.Territory.Add((capture.Grid, capture.Area.Id));
            SendMessage(cult, Loc.GetString("adt-cult-capture-success", ("area", GetAreaName(capture.Area))));
            ShatterStatue(uid);
            QueueDel(uid);
        }
    }

    private void OnCaptureShutdown(Entity<ADTCultCaptureComponent> ent, ref ComponentShutdown args)
    {
        if (!ent.Comp.Grid.IsValid() || !TryGetCult(out var cult))
            return;

        cult.Comp.Capturing = false;

        if (!ent.Comp.Finished)
            SendMessage(cult, Loc.GetString("adt-cult-capture-failed", ("area", GetAreaName(ent.Comp.Area))));

        if (!TerminatingOrDeleted(ent.Comp.Rune))
            QueueDel(ent.Comp.Rune);
    }
}
