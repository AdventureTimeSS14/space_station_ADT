using System.Linq;
using System.Numerics;
using Content.Shared.ADT.CCVar;
using Content.Shared.ADT.Shuttles;
using Content.Shared.Humanoid;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Station.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server.ADT.SpaceWhale;

public sealed class ADTSpaceWhaleTerritorySystem : EntitySystem
{
    [Dependency] private ADTSpaceWhaleSystem _whale = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private const int SpawnAttempts = 16;

    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(5);

    private readonly Dictionary<EntityUid, List<ADTSafeZone>> _zones = new();
    private readonly List<EntityUid> _intruders = new();

    private TimeSpan _nextCheck;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTSpaceWhaleKilledEvent>(OnWhaleKilled);
    }

    private void OnWhaleKilled(ref ADTSpaceWhaleKilledEvent args)
    {
        var query = EntityQueryEnumerator<ADTSpaceWhaleTerritoryComponent>();
        while (query.MoveNext(out var uid, out var territory))
        {
            territory.Slain = true;
            RemCompDeferred<ADTSafeZonesComponent>(uid);
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextCheck)
            return;

        _nextCheck = _timing.CurTime + CheckInterval;

        UpdateZones();

        var query = EntityQueryEnumerator<ADTSpaceWhaleTerritoryComponent, ADTSafeZonesComponent>();
        while (query.MoveNext(out var uid, out var territory, out _))
        {
            if (!territory.Slain && !Exists(territory.Whale))
                UpdateTerritory((uid, territory));
        }
    }

    public bool IsHuntingGround(EntityUid map, Vector2 position, bool home)
    {
        return HasComp<ADTSafeZonesComponent>(map) ? !IsSafe(map, position) : home;
    }

    public bool IsSafe(EntityUid map, Vector2 position)
    {
        return TryComp<ADTSafeZonesComponent>(map, out var safe)
               && safe.Zones.Any(zone => (position - zone.Position).Length() <= zone.Radius);
    }

    private void UpdateZones()
    {
        CollectZones();

        var shown = EntityQueryEnumerator<ADTSafeZonesComponent>();
        while (shown.MoveNext(out var uid, out _))
        {
            if (!_zones.ContainsKey(uid))
                RemCompDeferred<ADTSafeZonesComponent>(uid);
        }

        foreach (var (map, zones) in _zones)
        {
            EnsureComp<ADTSpaceWhaleTerritoryComponent>(map);
            var safe = EnsureComp<ADTSafeZonesComponent>(map);

            if (safe.Zones.SequenceEqual(zones))
                continue;

            safe.Zones = zones;
            Dirty(map, safe);
        }
    }

    private void CollectZones()
    {
        _zones.Clear();

        if (!_cfg.GetCVar(ADTCCVars.SpaceWhaleSpawn))
            return;

        var distance = _cfg.GetCVar(ADTCCVars.SpaceWhaleSpawnDistance);

        var query = EntityQueryEnumerator<BecomesStationComponent, MapGridComponent, TransformComponent>();
        while (query.MoveNext(out _, out var grid, out var xform))
        {
            if (xform.MapUid is not { } map || TryComp<ADTSpaceWhaleTerritoryComponent>(map, out var territory) && territory.Slain)
                continue;

            var zone = new ADTSafeZone(_transform.GetWorldPosition(xform), grid.LocalAABB.Size.Length() / 2f + distance);
            _zones.GetOrNew(map).Add(zone);
        }
    }

    private void UpdateTerritory(Entity<ADTSpaceWhaleTerritoryComponent> ent)
    {
        var territory = ent.Comp;

        CollectIntruders(ent);

        if (_intruders.Count == 0)
        {
            territory.ArrivesAt = null;
            return;
        }

        if (territory.ArrivesAt is not { } arrives)
        {
            territory.ArrivesAt = _timing.CurTime + territory.OmenDelay;
            SendOmen(territory);
            return;
        }

        if (_timing.CurTime < arrives)
            return;

        var prey = _random.Pick(_intruders);

        if (!TryFindSpot(territory, prey, out var spot))
            return;

        var whale = Spawn(territory.WhalePrototype, spot);

        territory.ArrivesAt = null;
        territory.Whale = whale;
        _whale.Send(whale, prey);
    }

    private void CollectIntruders(EntityUid map)
    {
        _intruders.Clear();

        var query = EntityQueryEnumerator<HumanoidProfileComponent, MobStateComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var mobState, out var xform))
        {
            if (mobState.CurrentState != MobState.Alive
                || xform.MapUid != map
                || HasComp<BecomesStationComponent>(xform.GridUid)
                || IsSafe(map, _transform.GetWorldPosition(xform)))
            {
                continue;
            }

            _intruders.Add(uid);
        }
    }

    private void SendOmen(ADTSpaceWhaleTerritoryComponent territory)
    {
        var message = Loc.GetString(territory.OmenMessage);

        foreach (var intruder in _intruders)
        {
            _popup.PopupEntity(message, intruder, intruder, PopupType.LargeCaution);
            _audio.PlayGlobal(territory.OmenSound, intruder);
        }
    }

    private bool TryFindSpot(ADTSpaceWhaleTerritoryComponent territory, EntityUid prey, out MapCoordinates spot)
    {
        var center = _transform.GetMapCoordinates(prey);
        var grids = new List<Entity<MapGridComponent>>();

        for (var i = 0; i < SpawnAttempts; i++)
        {
            spot = center.Offset(_random.NextAngle().ToVec() * _random.NextFloat(territory.MinSpawnDistance, territory.MaxSpawnDistance));

            grids.Clear();
            _map.FindGridsIntersecting(
                spot.MapId,
                Box2.CenteredAround(spot.Position, new Vector2(territory.SpawnClearance * 2f)),
                ref grids,
                includeMap: false);

            if (grids.Count == 0)
                return true;
        }

        spot = default;
        return false;
    }
}
