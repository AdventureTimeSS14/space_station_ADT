using Content.Server.Popups;
using Content.Shared.Humanoid;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Robust.Server.Audio;
using Robust.Shared.Audio;
using Robust.Shared.Configuration;
using Robust.Shared.Map.Components;
using Robust.Shared.Timing;
using Content.Shared.ADT.CCVar;
using Content.Server.ADT.MobCaller;
using System.Numerics;
using Robust.Shared.Spawners;
using Content.Shared.Movement.Systems;
using Content.Shared.Station.Components;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Events;
using Content.Shared.Shuttles.Components;

namespace Content.Server.ADT.SpaceWhale.StationProximity;

public sealed class StationProximitySystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private MovementSpeedModifierSystem _moveSpeed = default!;
    [Dependency] private MetaDataSystem _meta = default!;

    private const float CheckInterval = 60;
    private TimeSpan _nextCheck = TimeSpan.Zero;

    private EntityUid? _mobCaller;

    public override void Initialize()
    {
        base.Initialize();
        _nextCheck = _timing.CurTime + TimeSpan.FromSeconds(CheckInterval);

        SubscribeLocalEvent<SpaceWhaleTargetComponent, ComponentStartup>(OnTargetStartup);
        SubscribeLocalEvent<SpaceWhaleTargetComponent, MobStateChangedEvent>(OnTargetDeath);
        SubscribeLocalEvent<SpaceWhaleTargetComponent, ComponentShutdown>(OnTargetShutdown);
        SubscribeLocalEvent<SpaceWhaleTargetComponent, MapUidChangedEvent>(OnTargetMapChanged);
        SubscribeLocalEvent<SpaceWhaleTargetComponent, MetaFlagRemoveAttemptEvent>(OnTargetMetaFlagRemoveAttempt);
        SubscribeLocalEvent<FTLComponent, FTLStartedEvent>(OnShuttleFtlStarted);
    }

    private void OnShuttleFtlStarted(Entity<FTLComponent> ent, ref FTLStartedEvent args)
    {
        if (!TryComp<TransformComponent>(_mobCaller, out var callerXform))
            return;

        var map = Transform(ent).MapUid;
        if (map == null || callerXform.MapUid != map || map != GetEmergencyFtlMap())
            return;

        RemComp<SpaceWhaleTargetComponent>(callerXform.ParentUid);
    }

    private void OnTargetStartup(Entity<SpaceWhaleTargetComponent> ent, ref ComponentStartup args)
    {
        _meta.AddFlag(ent, MetaDataFlags.ExtraTransformEvents);
    }

    private void OnTargetMapChanged(Entity<SpaceWhaleTargetComponent> ent, ref MapUidChangedEvent args)
    {
        if (!HasComp<FTLMapComponent>(args.NewMap) || args.NewMap != GetEmergencyFtlMap())
            return;

        StopFollowing(ent);
        RemCompDeferred<SpaceWhaleTargetComponent>(ent.Owner);
    }

    private void OnTargetMetaFlagRemoveAttempt(Entity<SpaceWhaleTargetComponent> ent, ref MetaFlagRemoveAttemptEvent args)
    {
        if (ent.Comp.LifeStage <= ComponentLifeStage.Running)
            args.ToRemove &= ~MetaDataFlags.ExtraTransformEvents;
    }

    private EntityUid? GetEmergencyFtlMap()
    {
        var query = EntityQueryEnumerator<EmergencyShuttleComponent, TransformComponent>();
        while (query.MoveNext(out _, out _, out var xform))
        {
            if (HasComp<FTLMapComponent>(xform.MapUid))
                return xform.MapUid;
        }

        return null;
    }

    private void OnTargetDeath(Entity<SpaceWhaleTargetComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState == MobState.Alive)
            return;

        RemComp<SpaceWhaleTargetComponent>(ent.Owner);
    }

    private void OnTargetShutdown(Entity<SpaceWhaleTargetComponent> ent, ref ComponentShutdown args)
    {
        StopFollowing(ent);
        _meta.RemoveFlag(ent, MetaDataFlags.ExtraTransformEvents);
    }

    private void StopFollowing(Entity<SpaceWhaleTargetComponent> ent)
    {
        if (ent.Comp.MobCaller is not { } mobCaller)
            return;

        ent.Comp.MobCaller = null;
        if (TryComp<MobCallerComponent>(mobCaller, out var caller))
        {
            foreach (var item in caller.SpawnedEntities)
            {
                if (TerminatingOrDeleted(item))
                    continue;

                EnsureComp<TimedDespawnComponent>(item).Lifetime = 15f;
                _moveSpeed.ChangeBaseSpeed(item, 11, 30, 1);
                _moveSpeed.RefreshMovementSpeedModifiers(item);
            }
        }

        RemComp<MobCallerComponent>(mobCaller.Owner);
        QueueDel(mobCaller.Owner);
        if (_mobCaller == mobCaller.Owner)
            _mobCaller = null;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextCheck)
            return;

        _nextCheck = _timing.CurTime + TimeSpan.FromSeconds(CheckInterval);
        CheckStationProximity();
    }

    private void CheckStationProximity()
    {
        if (!_cfg.GetCVar(ADTCCVars.SpaceWhaleSpawn))
            return;

        var stationQuery = EntityQueryEnumerator<BecomesStationComponent, MapGridComponent>();
        var stations = new Dictionary<EntityUid, (Vector2 Position, float Radius, EntityUid? Map)>();

        while (stationQuery.MoveNext(out var uid, out _, out var grid))
        {
            var xform = Transform(uid);
            stations.Add(uid, (_transform.GetWorldPosition(xform), grid.LocalAABB.Size.Length() / 2f, xform.MapUid));
        }

        if (stations.Count == 0)
            return;

        var emergencyFtlMap = GetEmergencyFtlMap();

        var humanoidQuery = EntityQueryEnumerator<HumanoidProfileComponent, MobStateComponent, TransformComponent>();
        while (humanoidQuery.MoveNext(out var uid, out _, out var mobState, out var humanoidXform))
        {
            if (mobState.CurrentState != MobState.Alive)
                continue;

            if (emergencyFtlMap != null && humanoidXform.MapUid == emergencyFtlMap)
                continue;

            CheckHumanoidProximity(uid, stations, humanoidXform);
        }
    }

    private void CheckHumanoidProximity(EntityUid humanoid,
        Dictionary<EntityUid, (Vector2 Position, float Radius, EntityUid? Map)> stations,
        TransformComponent humanoidTransform)
    {
        if (humanoidTransform.GridUid is { } grid && stations.ContainsKey(grid))
        {
            RemComp<SpaceWhaleTargetComponent>(humanoid);
            return;
        }

        var humanoidWorldPos = _transform.GetWorldPosition(humanoidTransform);
        var closestDistance = float.MaxValue;

        foreach (var (position, radius, map) in stations.Values)
        {
            if (map != humanoidTransform.MapUid)
                continue;

            var distance = Math.Max(0f, (humanoidWorldPos - position).Length() - radius);
            closestDistance = Math.Min(closestDistance, distance);
        }

        if (closestDistance == float.MaxValue)
            return;

        if (closestDistance <= _cfg.GetCVar(ADTCCVars.SpaceWhaleSpawnDistance))
            RemCompDeferred<SpaceWhaleTargetComponent>(humanoid);
        else
            HandleFarFromStation(humanoid);
    }

    private void HandleFarFromStation(EntityUid entity) // basically handles space whale spawnings
    {
        if (Exists(_mobCaller))
            return;

        _popup.PopupEntity(
            Loc.GetString("station-proximity-far-from-station"),
            entity,
            entity,
            PopupType.LargeCaution);

        _audio.PlayGlobal(new SoundPathSpecifier("/Audio/ADT/Ambience/SpaceWhale/leviathan-appear.ogg"),
            entity,
            AudioParams.Default.WithVolume(1f));

        // Spawn a dummy entity at the player's location and lock it onto the player
        _mobCaller = Spawn(null, Transform(entity).Coordinates);
        _transform.SetParent(_mobCaller.Value, entity);
        var mobCaller = new MobCallerComponent()
        {
            SpawnProto = "ADTSpaceLeviathan",
            MaxAlive = 1,
            NeedAnchored = false,
            NeedPower = false,
            MinDistance = 100f,
            MaxDistance = 200f,
            OcclusionDistance = 200f,
            GridOcclusionDistance = 200f,
            SpawnSpacing = TimeSpan.FromSeconds(30),
        };

        AddComp(_mobCaller.Value, mobCaller);

        var targetComp = EnsureComp<SpaceWhaleTargetComponent>(entity);// track the dummy on the player
        targetComp.MobCaller = (_mobCaller.Value, mobCaller);
    }
}
