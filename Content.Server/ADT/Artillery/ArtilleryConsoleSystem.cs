// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Adventure Space
// Copyright (c) 2026 AdventureTimeSS14

using System.Globalization;
using System.Linq;
using Content.Server.Power.Components;
using Content.Server.Popups;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.ADT.Artillery;
using Content.Shared.Pinpointer;
using Content.Shared.Shuttles.Components;
using Content.Shared.Station;
using Robust.Server.GameObjects;
using Robust.Server.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Artillery;

public sealed class ArtilleryConsoleSystem : EntitySystem
{
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedStationSystem _station = default!;
    [Dependency] private MetaDataSystem _meta = default!;
    [Dependency] private ActorSystem _actors = default!;
    [Dependency] private PvsOverrideSystem _pvs = default!;
    [Dependency] private AccessReaderSystem _access = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private PopupSystem _popup = default!;

    private readonly Dictionary<EntityUid, Dictionary<ICommonSession, EntityUid>> _displayGrids = new();
    private readonly Dictionary<(ICommonSession Session, EntityUid Grid), int> _gridViewers = new();

    public override void Initialize()
    {
        SubscribeLocalEvent<ArtilleryConsoleComponent, ComponentInit>(OnTrackingInit);
        SubscribeLocalEvent<ArtilleryConsoleComponent, ComponentRemove>(OnTrackingRemove);
        SubscribeLocalEvent<ArtilleryConsoleComponent, MetaFlagRemoveAttemptEvent>(OnMetaFlagRemoveAttempt);
        SubscribeLocalEvent<ArtilleryConsoleComponent, MapUidChangedEvent>(OnConsoleMapChanged);
        SubscribeLocalEvent<ArtilleryConsoleComponent, ComponentShutdown>(OnConsoleShutdown);
        SubscribeLocalEvent<ArtilleryConsoleComponent, BoundUIOpenedEvent>(OnUiOpened);
        SubscribeLocalEvent<ArtilleryConsoleComponent, BoundUIClosedEvent>(OnUiClosed);
        SubscribeLocalEvent<ArtilleryConsoleComponent, ArtilleryConsoleSelectMapMessage>(OnSelectMap);
        SubscribeLocalEvent<ArtilleryConsoleComponent, ArtilleryConsoleSelectTargetMessage>(OnSelectTarget);
        SubscribeLocalEvent<ArtilleryConsoleComponent, ArtilleryConsoleFireMessage>(OnFire);
        SubscribeLocalEvent<ArtilleryConsoleComponent, ArtilleryConsoleToggleMessage>(OnToggle);
        SubscribeLocalEvent<ArtilleryCannonComponent, ComponentRemove>(OnTrackingRemove);
        SubscribeLocalEvent<ArtilleryCannonComponent, MetaFlagRemoveAttemptEvent>(OnMetaFlagRemoveAttempt);
        SubscribeLocalEvent<ArtilleryCannonComponent, MapUidChangedEvent>(OnCannonMapChanged);
    }

    public override void Shutdown()
    {
        foreach (var (session, grid) in _gridViewers.Keys.ToArray())
            _pvs.RemoveForceSend(grid, session);

        _displayGrids.Clear();
        _gridViewers.Clear();
        base.Shutdown();
    }

    public override void Update(float frameTime)
    {
        var consoleQuery = EntityQueryEnumerator<ArtilleryConsoleComponent>();
        while (consoleQuery.MoveNext(out var uid, out var comp))
        {
            comp.UiUpdateAccumulator += frameTime;
            if (comp.UiUpdateAccumulator < comp.UiUpdateInterval)
                continue;

            comp.UiUpdateAccumulator -= comp.UiUpdateInterval;

            TryGetCannon((uid, comp), out _, out _);
            if (_ui.IsUiOpen(uid, ArtilleryConsoleUiKey.Key))
                UpdateUi(uid, comp);
            else
                ClearDisplayGrids(uid);
        }
    }

    private void OnTrackingInit<T>(Entity<T> ent, ref ComponentInit args) where T : Component
    {
        _meta.AddFlag(ent, MetaDataFlags.ExtraTransformEvents);
    }

    private void OnTrackingRemove<T>(Entity<T> ent, ref ComponentRemove args) where T : Component
    {
        _meta.RemoveFlag(ent, MetaDataFlags.ExtraTransformEvents);
    }

    private void OnMetaFlagRemoveAttempt<T>(Entity<T> ent, ref MetaFlagRemoveAttemptEvent args) where T : Component
    {
        if (ent.Comp.LifeStage <= ComponentLifeStage.Running)
            args.ToRemove &= ~MetaDataFlags.ExtraTransformEvents;
    }

    private void OnConsoleMapChanged(Entity<ArtilleryConsoleComponent> ent, ref MapUidChangedEvent args)
    {
        ResetSelection(ent.Comp);
    }

    private void OnCannonMapChanged(Entity<ArtilleryCannonComponent> ent, ref MapUidChangedEvent args)
    {
        var query = EntityQueryEnumerator<ArtilleryConsoleComponent>();
        while (query.MoveNext(out _, out var console))
        {
            if (console.LinkedCannon == ent.Owner)
                ResetSelection(console);
        }
    }

    private void OnConsoleShutdown(Entity<ArtilleryConsoleComponent> ent, ref ComponentShutdown args)
    {
        ClearDisplayGrids(ent.Owner);
    }

    private void OnUiOpened(EntityUid uid, ArtilleryConsoleComponent comp, BoundUIOpenedEvent args)
    {
        if (!Equals(args.UiKey, ArtilleryConsoleUiKey.Key))
            return;

        if (!CanUse(args.Actor, uid))
        {
            _ui.CloseUi(uid, ArtilleryConsoleUiKey.Key, args.Actor);
            return;
        }

        UpdateUi(uid, comp);
    }

    private void OnUiClosed(EntityUid uid, ArtilleryConsoleComponent comp, BoundUIClosedEvent args)
    {
        if (!Equals(args.UiKey, ArtilleryConsoleUiKey.Key))
            return;

        if (_actors.GetSession(args.Actor) is { } session)
            RemoveDisplayViewer(uid, session);
    }

    private void OnSelectMap(EntityUid uid, ArtilleryConsoleComponent comp, ArtilleryConsoleSelectMapMessage msg)
    {
        if (!CanUse(msg.Actor, uid))
            return;

        TrySelectMap((uid, comp), msg.Actor, msg.MapId);
        UpdateUi(uid, comp);
    }

    private void OnSelectTarget(EntityUid uid, ArtilleryConsoleComponent comp, ArtilleryConsoleSelectTargetMessage msg)
    {
        if (!CanUse(msg.Actor, uid))
            return;

        TrySelectTarget((uid, comp), msg.Actor, msg.Target);
        UpdateUi(uid, comp);
        _ui.ServerSendUiMessage(uid, ArtilleryConsoleUiKey.Key,
            new ArtilleryConsoleTargetResultMessage(msg.RequestId, comp.SelectedMap, comp.Target), msg.Actor);
    }

    private void OnFire(EntityUid uid, ArtilleryConsoleComponent comp, ArtilleryConsoleFireMessage msg)
    {
        if (!CanUse(msg.Actor, uid))
            return;

        TryFire((uid, comp), msg.Actor, msg.Target);
        UpdateUi(uid, comp);
    }

    private void OnToggle(EntityUid uid, ArtilleryConsoleComponent comp, ArtilleryConsoleToggleMessage msg)
    {
        if (!CanUse(msg.Actor, uid))
            return;

        TryToggle((uid, comp), msg.Actor);
        UpdateUi(uid, comp);
    }

    public bool TrySelectMap(Entity<ArtilleryConsoleComponent> ent, EntityUid actor, MapId mapId)
    {
        if (!CanUse(actor, ent.Owner) ||
            !TryGetCannon(ent, out _, out var cannon) ||
            !IsMapAllowed(cannon, ent.Comp.CannonMap, mapId))
            return false;

        if (ent.Comp.SelectedMap != mapId)
        {
            ent.Comp.SelectedMap = mapId;
            ent.Comp.Target = null;
        }

        return true;
    }

    public bool TrySelectTarget(Entity<ArtilleryConsoleComponent> ent, EntityUid actor, MapCoordinates? target)
    {
        if (!CanUse(actor, ent.Owner) ||
            !TryGetCannon(ent, out _, out var cannon) ||
            target is { } coordinates && !IsTargetValid(ent.Comp, cannon, coordinates))
            return false;

        ent.Comp.Target = target;
        return true;
    }

    public bool TryFire(Entity<ArtilleryConsoleComponent> ent, EntityUid actor, MapCoordinates target)
    {
        if (!CanUse(actor, ent.Owner) ||
            !TryGetCannon(ent, out var cannonUid, out var cannon) ||
            !IsTargetValid(ent.Comp, cannon, target) ||
            !CanFire(cannonUid, cannon))
            return false;

        ent.Comp.Target = target;
        cannon.NextFireTime = _timing.CurTime + TimeSpan.FromMinutes(cannon.CooldownMinutes);
        var fireEvent = new ArtilleryCannonFireEvent(target);
        RaiseLocalEvent(cannonUid, ref fireEvent);
        return true;
    }

    public bool TryToggle(Entity<ArtilleryConsoleComponent> ent, EntityUid actor)
    {
        if (!CanUse(actor, ent.Owner) ||
            !TryGetCannon(ent, out _, out var cannon) ||
            cannon.IsCharging)
            return false;

        cannon.IsEnabled = !cannon.IsEnabled;
        return true;
    }

    private bool CanFire(EntityUid cannonUid, ArtilleryCannonComponent cannon)
    {
        return !cannon.IsCharging &&
               IsFullyPowered(cannonUid, cannon) &&
               GetCooldownRemaining(cannon) <= TimeSpan.Zero;
    }

    private bool IsFullyPowered(EntityUid cannonUid, ArtilleryCannonComponent cannon)
    {
        return cannon.IsEnabled &&
               TryComp<PowerConsumerComponent>(cannonUid, out var power) &&
               power.ReceivedPower >= cannon.PowerUseActive;
    }

    private void UpdateUi(EntityUid uid, ArtilleryConsoleComponent comp)
    {
        var hasCannon = TryGetCannon((uid, comp), out var cannonUid, out var cannon);
        EntityUid? displayGrid = null;
        var maps = hasCannon ? GetMaps(uid, comp, out displayGrid) : new List<ArtilleryMapEntry>();

        UpdateDisplayGrid(uid, displayGrid);

        var receivedPower = hasCannon && TryComp<PowerConsumerComponent>(cannonUid, out var power)
            ? power.ReceivedPower
            : 0f;

        _ui.SetUiState(uid, ArtilleryConsoleUiKey.Key,
            new ArtilleryConsoleBoundUserInterfaceState(
                maps,
                comp.SelectedMap,
                comp.Target,
                hasCannon ? GetCooldownRemaining(cannon) : TimeSpan.Zero,
                hasCannon,
                hasCannon && CanFire(cannonUid, cannon),
                hasCannon && !cannon.IsCharging,
                hasCannon && cannon.IsEnabled,
                receivedPower,
                hasCannon ? cannon.PowerUseActive : 0f,
                hasCannon && IsFullyPowered(cannonUid, cannon),
                hasCannon && cannon.IsCharging));
    }

    private List<ArtilleryMapEntry> GetMaps(EntityUid uid, ArtilleryConsoleComponent console, out EntityUid? displayGrid)
    {
        displayGrid = null;
        var maps = new List<ArtilleryMapEntry>();
        if (!TryComp<ArtilleryCannonComponent>(console.LinkedCannon, out var cannon))
            return maps;

        var ownStation = _station.GetOwningStation(uid);
        foreach (var mapId in _map.GetAllMapIds())
        {
            if (!IsMapAllowed(cannon, console.CannonMap, mapId) || !_map.TryGetMap(mapId, out var mapUid))
                continue;

            var grid = GetDisplayGrid(mapId, ownStation);
            var station = grid == null ? null : _station.GetOwningStation(grid.Value);
            var name = station is { } stationUid ? MetaData(stationUid).EntityName : MetaData(mapUid.Value).EntityName;
            if (string.IsNullOrWhiteSpace(name))
                name = Loc.GetString("adt-artillery-map-name", ("id", mapId.ToString()));

            maps.Add(new ArtilleryMapEntry(mapId, name, grid is { } gridUid ? GetNetEntity(gridUid) : null));
            if (mapId == console.SelectedMap)
                displayGrid = grid;
        }

        maps.Sort((a, b) => string.Compare(a.Name, b.Name, true, CultureInfo.CurrentCulture));
        return maps;
    }

    private EntityUid? GetDisplayGrid(MapId mapId, EntityUid? ownStation)
    {
        if (ownStation is { } station && _station.GetLargestGrid(station) is { } largest &&
            !TerminatingOrDeleted(largest) && HasComp<NavMapComponent>(largest) && Transform(largest).MapID == mapId)
            return largest;

        EntityUid? selected = null;
        var selectedSize = -1f;
        var selectedOwnStation = false;
        var query = EntityQueryEnumerator<NavMapComponent, MapGridComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var grid, out var xform))
        {
            if (xform.MapID != mapId || TerminatingOrDeleted(uid) || _station.GetOwningStation(uid) is not { } gridStation)
                continue;

            var isOwnStation = gridStation == ownStation;
            var size = grid.LocalAABB.Size.LengthSquared();
            if (selectedOwnStation && !isOwnStation || selectedOwnStation == isOwnStation && size <= selectedSize)
                continue;

            selected = uid;
            selectedSize = size;
            selectedOwnStation = isOwnStation;
        }

        return selected;
    }

    private bool IsMapAllowed(ArtilleryCannonComponent cannon, MapId cannonMap, MapId targetMap)
    {
        return (cannon.MultiMap || targetMap == cannonMap) && IsGameplayMap(targetMap);
    }

    private bool IsGameplayMap(MapId mapId)
    {
        return mapId != MapId.Nullspace &&
               _map.TryGetMap(mapId, out var uid) && !TerminatingOrDeleted(uid.Value) &&
               _map.IsInitialized(mapId) && !_map.IsPaused(mapId) && !HasComp<FTLMapComponent>(uid);
    }

    private bool IsTargetValid(ArtilleryConsoleComponent console, ArtilleryCannonComponent cannon, MapCoordinates target)
    {
        return ArtilleryTargetLimits.IsInBounds(target.Position) &&
               target.MapId == console.SelectedMap && IsMapAllowed(cannon, console.CannonMap, target.MapId);
    }

    private bool TryGetCannon(Entity<ArtilleryConsoleComponent> ent, out EntityUid cannonUid, out ArtilleryCannonComponent cannon)
    {
        if (!TryFindCannon(ent.Owner, out cannonUid, out cannon))
        {
            ResetSelection(ent.Comp);
            return false;
        }

        var cannonMap = Transform(cannonUid).MapID;
        if (ent.Comp.LinkedCannon != cannonUid || ent.Comp.CannonMap != cannonMap)
        {
            ent.Comp.LinkedCannon = cannonUid;
            ent.Comp.CannonMap = cannonMap;
            ent.Comp.SelectedMap = cannonMap;
            ent.Comp.Target = null;
        }

        if (!IsMapAllowed(cannon, cannonMap, ent.Comp.SelectedMap))
        {
            ent.Comp.SelectedMap = IsGameplayMap(cannonMap) ? cannonMap : MapId.Nullspace;
            ent.Comp.Target = null;
        }

        if (ent.Comp.Target is { } target && !IsTargetValid(ent.Comp, cannon, target))
            ent.Comp.Target = null;

        return true;
    }

    private static void ResetSelection(ArtilleryConsoleComponent console)
    {
        console.LinkedCannon = null;
        console.CannonMap = MapId.Nullspace;
        console.SelectedMap = MapId.Nullspace;
        console.Target = null;
    }

    private bool TryFindCannon(EntityUid uid, out EntityUid cannonUid, out ArtilleryCannonComponent cannon)
    {
        cannonUid = default;
        cannon = default!;
        if (TerminatingOrDeleted(uid) || !TryComp<TransformComponent>(uid, out var consoleXform) ||
            !IsGameplayMap(consoleXform.MapID))
            return false;

        var consolePos = _transform.GetWorldPosition(uid);
        var closestDistance = 20f * 20f;
        var query = EntityQueryEnumerator<ArtilleryCannonComponent, TransformComponent>();
        while (query.MoveNext(out var qUid, out var qCannon, out var qXform))
        {
            if (qXform.MapID != consoleXform.MapID || TerminatingOrDeleted(qUid))
                continue;

            var distance = (_transform.GetWorldPosition(qUid) - consolePos).LengthSquared();
            if (!float.IsFinite(distance) || distance > closestDistance)
                continue;

            cannonUid = qUid;
            cannon = qCannon;
            closestDistance = distance;
        }

        return cannonUid != default;
    }

    private void UpdateDisplayGrid(EntityUid uid, EntityUid? grid)
    {
        if (grid is { } targetGrid && TerminatingOrDeleted(targetGrid))
            grid = null;

        var sessions = new HashSet<ICommonSession>();
        foreach (var actor in _ui.GetActors(uid, ArtilleryConsoleUiKey.Key))
        {
            if (CanUse(actor, uid, quiet: true) && _actors.GetSession(actor) is { } session)
                sessions.Add(session);
        }

        if (!_displayGrids.TryGetValue(uid, out var viewers))
        {
            if (grid == null || sessions.Count == 0)
                return;
            viewers = new Dictionary<ICommonSession, EntityUid>();
            _displayGrids.Add(uid, viewers);
        }

        foreach (var (session, previousGrid) in viewers.ToArray())
        {
            if (previousGrid == grid && sessions.Contains(session))
                continue;
            RemoveGridViewer(session, previousGrid);
            viewers.Remove(session);
        }

        if (grid is { } displayGrid && !TerminatingOrDeleted(displayGrid))
        {
            foreach (var session in sessions)
            {
                if (!viewers.TryAdd(session, displayGrid))
                    continue;

                var key = (session, displayGrid);
                if (_gridViewers.TryGetValue(key, out var count))
                    _gridViewers[key] = count + 1;
                else
                {
                    _gridViewers.Add(key, 1);
                    _pvs.AddForceSend(displayGrid, session);
                }
            }
        }

        if (viewers.Count == 0)
            _displayGrids.Remove(uid);
    }

    private void ClearDisplayGrids(EntityUid uid)
    {
        if (!_displayGrids.Remove(uid, out var viewers))
            return;

        foreach (var (session, grid) in viewers)
            RemoveGridViewer(session, grid);
    }

    private void RemoveDisplayViewer(EntityUid uid, ICommonSession session)
    {
        if (!_displayGrids.TryGetValue(uid, out var viewers) || !viewers.Remove(session, out var grid))
            return;

        RemoveGridViewer(session, grid);
        if (viewers.Count == 0)
            _displayGrids.Remove(uid);
    }

    private void RemoveGridViewer(ICommonSession session, EntityUid grid)
    {
        var key = (session, grid);
        if (!_gridViewers.TryGetValue(key, out var count))
            return;

        if (count > 1)
        {
            _gridViewers[key] = count - 1;
            return;
        }

        _gridViewers.Remove(key);
        _pvs.RemoveForceSend(grid, session);
    }

    private TimeSpan GetCooldownRemaining(ArtilleryCannonComponent cannon)
    {
        var remaining = cannon.NextFireTime - _timing.CurTime;
        return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
    }

    private bool CanUse(EntityUid user, EntityUid console, bool quiet = false)
    {
        if (!user.Valid || TerminatingOrDeleted(user))
            return false;

        if (!TryComp<AccessReaderComponent>(console, out var accessReader) || _access.IsAllowed(user, console, accessReader))
            return true;

        if (!quiet)
            _popup.PopupEntity(Loc.GetString("bluespace-artillery-permission-denied"), console, user);
        return false;
    }
}
