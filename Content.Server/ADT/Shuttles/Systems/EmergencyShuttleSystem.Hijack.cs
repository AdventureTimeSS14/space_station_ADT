using System.Numerics;
using Content.Server.ADT.Objectives.Components;
using Content.Server.Power.EntitySystems;
using Content.Server.Screens.Components;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Events;
using Content.Shared.Database;
using Content.Shared.DeviceNetwork;
using Content.Shared.DeviceNetwork.Components;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Mind;
using Content.Shared.Popups;
using Content.Shared.Shuttles.Components;
using Content.Shared.Shuttles.Events;
using Content.Shared.Shuttles.Systems;
using Content.Shared.Timing;
using Content.Shared.Verbs;
using Robust.Shared.EntitySerialization;
using Robust.Shared.Map;

namespace Content.Server.Shuttles.Systems;

public sealed partial class EmergencyShuttleSystem
{
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private ShuttleConsoleSystem _shuttleConsoles = default!;

    private EntityUid? _syndicateBaseGrid;
    private EntityUid? _syndicateBaseMap;

    public bool HijackedShuttleArrived { get; private set; }

    private void InitializeHijack()
    {
        SubscribeLocalEvent<EmergencyShuttleConsoleComponent, GetVerbsEvent<AlternativeVerb>>(OnConsoleGetHijackVerb);
        SubscribeLocalEvent<EmergencyShuttleConsoleComponent, ExaminedEvent>(OnConsoleExamined);
        SubscribeLocalEvent<EmergencyShuttleConsoleComponent, ShuttleHijackDoAfterEvent>(OnHijackDoAfter);
        SubscribeLocalEvent<ADTShuttleHijackComponent, FTLStartedEvent>(OnHijackedFtlStarted);
        SubscribeLocalEvent<ADTShuttleHijackComponent, FTLCompletedEvent>(OnHijackedFtlCompleted);
    }

    private void OnHijackedFtlStarted(Entity<ADTShuttleHijackComponent> ent, ref FTLStartedEvent args)
    {
        if (!ent.Comp.Hijacked)
            return;

        UpdateEmergencyFlightTimers(ent, args.FromMapUid);
        UpdateAllEmergencyConsoles();
    }

    private void OnHijackedFtlCompleted(Entity<ADTShuttleHijackComponent> ent, ref FTLCompletedEvent args)
    {
        if (!ent.Comp.Hijacked)
            return;

        if (args.MapUid == _syndicateBaseMap)
            HijackedShuttleArrived = true;

        UpdateAllEmergencyConsoles();
    }

    private void OnConsoleGetHijackVerb(EntityUid uid, EmergencyShuttleConsoleComponent component, GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanComplexInteract || !CanHijackConsole(uid, args.User, out var shuttle))
            return;

        var hijacked = TryComp<ADTShuttleHijackComponent>(shuttle, out var hijack) && hijack.Hijacked;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("adt-shuttle-hijack-verb"),
            Disabled = hijacked,
            Message = hijacked
                ? Loc.GetString("adt-shuttle-hijack-already")
                : null,
            Act = () => TryStartHijack(uid, args.User),
            Impact = LogImpact.Extreme,
        });
    }

    private void OnConsoleExamined(EntityUid uid, EmergencyShuttleConsoleComponent component, ExaminedEvent args)
    {
        if (!args.IsInDetailsRange || !IsHijacker(args.Examiner))
            return;

        if (!TryGetHijackShuttle(uid, out var shuttle))
            return;

        if (!TryComp<ADTShuttleHijackComponent>(shuttle, out var hijack))
        {
            args.PushMarkup(Loc.GetString("adt-shuttle-hijack-examine-available"));
        }
        else if (hijack.Hijacked)
        {
            args.PushMarkup(Loc.GetString("adt-shuttle-hijack-examine-complete"));
        }
        else
        {
            args.PushMarkup(Loc.GetString(
                "adt-shuttle-hijack-examine-stage",
                ("stage", hijack.Stage),
                ("max", hijack.StageAnnouncements.Count)));
        }
    }

    public bool TryStartHijack(EntityUid console, EntityUid user)
    {
        if (!CanHijackConsole(console, user, out var shuttle))
            return false;

        var hijack = EnsureComp<ADTShuttleHijackComponent>(shuttle);
        if (hijack.Hijacked)
        {
            Popup.PopupEntity(Loc.GetString("adt-shuttle-hijack-already"), console, user, PopupType.Medium);
            return false;
        }

        var doAfter = new DoAfterArgs(EntityManager, user, hijack.StageTime,
            new ShuttleHijackDoAfterEvent { Stage = hijack.Stage, Shuttle = GetNetEntity(shuttle) }, console, target: console)
        {
            BreakOnDamage = true,
            BreakOnMove = true,
            MovementThreshold = 0.5f,
            NeedHand = true,
            CancelDuplicate = false,
        };

        if (!_doAfter.TryStartDoAfter(doAfter))
            return false;

        Popup.PopupEntity(Loc.GetString("adt-shuttle-hijack-start"), console, user, PopupType.MediumCaution);
        return true;
    }

    private void OnHijackDoAfter(EntityUid uid, EmergencyShuttleConsoleComponent component, ShuttleHijackDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        if (!CanHijackConsole(uid, args.User, out var shuttle) || GetEntity(args.Shuttle) != shuttle)
        {
            return;
        }

        if (!TryComp<ADTShuttleHijackComponent>(shuttle, out var hijack) || hijack.Hijacked || hijack.Stage != args.Stage)
            return;

        if (hijack.Stage == hijack.StageAnnouncements.Count - 1 && !TryRedirectHijackedShuttle(shuttle, hijack))
        {
            Popup.PopupEntity(Loc.GetString("adt-shuttle-hijack-destination-unavailable"), uid, args.User, PopupType.MediumCaution);
            return;
        }

        hijack.Stage++;

        _logger.Add(
            LogType.EmergencyShuttle,
            LogImpact.Extreme,
            $"{ToPrettyString(args.User):player} hijacked emergency shuttle navigation stage {hijack.Stage}/{hijack.StageAnnouncements.Count} via {ToPrettyString(uid)}");

        AnnounceHijackStage(hijack);

        var arrivalTime = TryComp<FTLComponent>(shuttle, out var ftl) &&
                          ftl.State is FTLState.Travelling or FTLState.Arriving
            ? GetEmergencyArrivalTime(ftl)
            : null;
        var inFlight = arrivalTime != null;
        if (hijack.Hijacked && !inFlight)
            ForceHijackLaunch((float) hijack.ForceDelay.TotalSeconds);
        else
            UpdateAllEmergencyConsoles();

        var countdown = arrivalTime is { } arrival ? arrival - _timing.CurTime : hijack.ForceDelay;
        Popup.PopupEntity(
            hijack.Hijacked
                ? Loc.GetString(inFlight ? "adt-shuttle-hijack-flight-complete" : "adt-shuttle-hijack-complete",
                    ("seconds", (int) Math.Ceiling(countdown.TotalSeconds)))
                : Loc.GetString("adt-shuttle-hijack-stage-complete"),
            uid,
            args.User,
            PopupType.Medium);

        args.Handled = true;
    }

    private void AnnounceHijackStage(ADTShuttleHijackComponent hijack)
    {
        var hex = _random.Next(0x10000000, 0x7FFFFFFF).ToString("X8");
        var message = Loc.GetString(hijack.StageAnnouncements[hijack.Stage - 1], ("hex", hex));

        _chatSystem.DispatchGlobalAnnouncement(
            message,
            Loc.GetString("adt-shuttle-hijack-sender"),
            playSound: true,
            colorOverride: hijack.Hijacked ? Color.Red : Color.OrangeRed);
    }

    private bool CanHijackConsole(EntityUid console, EntityUid user, out EntityUid shuttle)
    {
        return TryGetHijackShuttle(console, out shuttle) &&
               HasComp<EmergencyShuttleConsoleComponent>(console) &&
               Transform(user).GridUid == shuttle &&
               this.IsPowered(console, EntityManager) && IsHijacker(user);
    }

    private bool IsHijacker(EntityUid user)
    {
        if (!_mind.TryGetMind(user, out _, out var mind) || mind.OwnedEntity != user || _mind.IsCharacterDeadIc(mind))
            return false;

        foreach (var objective in mind.Objectives)
        {
            if (HasComp<ADTHijackShuttleConditionComponent>(objective))
                return true;
        }

        return false;
    }

    private bool TryGetShuttleForConsole(EntityUid console, out EntityUid shuttle)
    {
        shuttle = default;

        var xform = Transform(console);
        if (xform.GridUid is { } grid && HasComp<EmergencyShuttleComponent>(grid))
        {
            shuttle = grid;
            return true;
        }

        var station = _station.GetOwningStation(console);
        if (TryComp<StationEmergencyShuttleComponent>(station, out var stationShuttle) &&
            stationShuttle.EmergencyShuttle is { } evac &&
            HasComp<EmergencyShuttleComponent>(evac))
        {
            shuttle = evac;
            return true;
        }

        return false;
    }

    private bool TryGetHijackShuttle(EntityUid console, out EntityUid shuttle)
    {
        shuttle = default;

        if (!EmergencyShuttleArrived)
            return false;

        var xform = Transform(console);
        if (xform.GridUid is not { } grid || !HasComp<EmergencyShuttleComponent>(grid))
            return false;

        if (_launchedShuttles &&
            (!TryComp<FTLComponent>(grid, out var ftl) ||
             ftl.State is not (FTLState.Starting or FTLState.Travelling or FTLState.Arriving)))
        {
            return false;
        }

        shuttle = grid;
        return true;
    }

    private bool TryRedirectHijackedShuttle(EntityUid shuttle, ADTShuttleHijackComponent hijack)
    {
        var baseGrid = EnsureSyndicateBase(hijack);
        if (baseGrid == null)
        {
            Log.Error($"Unable to load the Syndicate base for {ToPrettyString(shuttle)}.");
            return false;
        }

        if (!TryComp<FTLComponent>(shuttle, out var ftl) ||
            ftl.State is not (FTLState.Starting or FTLState.Travelling or FTLState.Arriving))
        {
            return true;
        }

        var config = _dock.GetDockingConfig(shuttle, baseGrid.Value);

        ftl.TargetCoordinates = config?.Coordinates ?? new EntityCoordinates(baseGrid.Value, Vector2.Zero);
        ftl.TargetAngle = config?.Angle ?? Angle.Zero;
        ftl.PriorityTag = null;

        if (ftl.State is FTLState.Travelling or FTLState.Arriving)
        {
            var remaining = (float) hijack.ForceDelay.TotalSeconds;
            if (ftl.State == FTLState.Travelling)
            {
                remaining = Math.Max(0f, remaining - _shuttle.DefaultArrivalTime);
            }
            else if (ftl.VisualizerEntity is { } visualizer && !TerminatingOrDeleted(visualizer))
            {
                _transformSystem.SetCoordinates(visualizer, ftl.TargetCoordinates);
                _transformSystem.SetLocalRotation(visualizer, ftl.TargetAngle);
            }

            remaining = Math.Max(0f, Math.Min(remaining, (float) (ftl.StateTime.End - _timing.CurTime).TotalSeconds));
            ftl.StateTime = StartEndTime.FromCurTime(_timing, remaining);
            Dirty(shuttle, ftl);
            _shuttleConsoles.RefreshShuttleConsoles(shuttle);
            UpdateEmergencyFlightTimers(shuttle, _roundEnd.GetStation());
        }

        return true;
    }

    private void ForceHijackLaunch(float delay)
    {
        if (!EmergencyShuttleArrived || ShuttlesLeft)
            return;

        _logger.Add(LogType.EmergencyShuttle, LogImpact.High, $"Emergency shuttle launch forced by hijack");
        _consoleAccumulator = delay;
        if (!EarlyLaunchAuthorized)
        {
            EarlyLaunchAuthorized = true;
            RaiseLocalEvent(new EmergencyShuttleAuthorizedEvent());
        }

        if (_launchedShuttles)
        {
            var query = AllEntityQuery<EmergencyShuttleComponent, FTLComponent>();
            while (query.MoveNext(out var uid, out _, out var ftl))
            {
                if (ftl.State != FTLState.Starting)
                    continue;

                ftl.StartupTime = delay;
                ftl.StateTime = StartEndTime.FromCurTime(_timing, delay);
                Dirty(uid, ftl);
                _shuttleConsoles.RefreshShuttleConsoles(uid);
            }
        }

        _announced = false;
        AnnounceLaunch();
        UpdateAllEmergencyConsoles();

        var shuttle = GetShuttle();
        if (shuttle == null || !TryComp<DeviceNetworkComponent>(shuttle, out var net))
            return;

        var time = TimeSpan.FromSeconds(delay);
        var payload = new NetworkPayload
        {
            [ShuttleTimerMasks.ShuttleMap] = shuttle,
            [ShuttleTimerMasks.SourceMap] = _roundEnd.GetStation(),
            [ShuttleTimerMasks.DestMap] = _syndicateBaseMap,
            [ShuttleTimerMasks.ShuttleTime] = time,
            [ShuttleTimerMasks.SourceTime] = time,
            [ShuttleTimerMasks.DestTime] = time + TimeSpan.FromSeconds(TransitTime),
            [ShuttleTimerMasks.Docked] = true,
        };
        _deviceNetworkSystem.QueuePacket(shuttle.Value, null, payload, net.TransmitFrequency);
    }

    private bool TryFtlHijackedShuttle(EntityUid? shuttleUid)
    {
        if (!TryComp<ADTShuttleHijackComponent>(shuttleUid, out var hijack) ||
            !hijack.Hijacked ||
            !TryComp<ShuttleComponent>(shuttleUid, out var shuttle))
        {
            return false;
        }

        if (EnsureSyndicateBase(hijack) is not { } syndicateBase)
        {
            Log.Error($"Unable to send hijacked emergency shuttle {ToPrettyString(shuttleUid)} to the Syndicate base, falling back to CentComm.");
            return false;
        }

        _shuttle.FTLToDock(shuttleUid.Value, shuttle, syndicateBase, _consoleAccumulator, TransitTime);
        return true;
    }

    private bool IsEmergencyShuttleHijacked()
    {
        return TryComp<ADTShuttleHijackComponent>(GetShuttle(), out var hijack) && hijack.Hijacked;
    }

    private int GetRoundEndDelay()
    {
        if (!IsEmergencyShuttleHijacked())
            return (int)(TransitTime * 1000) + _bufferTime.Milliseconds;

        var delay = TimeSpan.FromSeconds(TransitTime + _shuttle.DefaultArrivalTime) + _bufferTime;
        return (int)delay.TotalMilliseconds;
    }

    private Entity<ADTShuttleHijackComponent>? GetConsoleHijack(EntityUid console)
    {
        if (!TryGetShuttleForConsole(console, out var shuttle) || !TryComp<ADTShuttleHijackComponent>(shuttle, out var hijack))
            return null;

        return (shuttle, hijack);
    }

    private TimeSpan? GetHijackArrivalTime(Entity<ADTShuttleHijackComponent>? hijack)
    {
        if (hijack is not { } ent ||
            !ent.Comp.Hijacked ||
            !TryComp<FTLComponent>(ent, out var ftl) ||
            ftl.State is not (FTLState.Travelling or FTLState.Arriving))
        {
            return null;
        }

        return GetEmergencyArrivalTime(ftl);
    }

    private void UpdateEmergencyFlightTimers(EntityUid shuttle, EntityUid? sourceMap)
    {
        if (!TryComp<DeviceNetworkComponent>(shuttle, out var net) ||
            !TryComp<FTLComponent>(shuttle, out var ftl) || GetEmergencyArrivalTime(ftl) is not { } arrivalTime)
        {
            return;
        }

        var remaining = arrivalTime - _timing.CurTime;
        var payload = new NetworkPayload
        {
            [ShuttleTimerMasks.ShuttleMap] = shuttle,
            [ShuttleTimerMasks.SourceMap] = sourceMap,
            [ShuttleTimerMasks.DestMap] = _transformSystem.GetMap(ftl.TargetCoordinates),
            [ShuttleTimerMasks.ShuttleTime] = remaining,
            [ShuttleTimerMasks.SourceTime] = remaining,
            [ShuttleTimerMasks.DestTime] = remaining,
        };
        _deviceNetworkSystem.QueuePacket(shuttle, null, payload, net.TransmitFrequency);
    }

    private TimeSpan? GetEmergencyArrivalTime(FTLComponent ftl)
    {
        return ftl.State switch
        {
            FTLState.Travelling => ftl.StateTime.End + TimeSpan.FromSeconds(_shuttle.DefaultArrivalTime),
            FTLState.Arriving => ftl.StateTime.End,
            FTLState.Cooldown => ftl.StateTime.Start,
            _ => null,
        };
    }

    private EntityUid? EnsureSyndicateBase(ADTShuttleHijackComponent hijack)
    {
        if (Exists(_syndicateBaseGrid))
            return _syndicateBaseGrid;

        if (!_loader.TryLoadMap(hijack.DestinationMap, out var map, out var grids, DeserializationOptions.Default))
        {
            Log.Error($"Failed to load the Syndicate base from {hijack.DestinationMap}.");
            return null;
        }

        var fills = AllEntityQuery<GridFillComponent, TransformComponent>();
        while (fills.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapUid == map.Value.Owner)
                RemComp<GridFillComponent>(uid);
        }

        EntityUid? bestGrid = null;
        var bestArea = 0f;

        foreach (var grid in grids)
        {
            var area = grid.Comp.LocalAABB.Width * grid.Comp.LocalAABB.Height;
            if (bestGrid != null && area <= bestArea)
                continue;

            bestGrid = grid.Owner;
            bestArea = area;
        }

        if (bestGrid == null)
        {
            Log.Error($"The Syndicate base map {hijack.DestinationMap} has no grids.");
            QueueDel(map.Value.Owner);
            return null;
        }

        foreach (var grid in grids)
        {
            if (grid.Owner == bestGrid || !HasComp<ShuttleComponent>(grid))
                continue;

            _dock.UndockDocks(grid);
            Del(grid.Owner);
        }

        _mapSystem.InitializeMap(map.Value.Comp.MapId);

        _syndicateBaseMap = map.Value.Owner;
        _syndicateBaseGrid = bestGrid;
        _metaData.SetEntityName(map.Value.Owner, Loc.GetString("adt-shuttle-hijack-map-name"));
        Log.Info($"Loaded the Syndicate base {ToPrettyString(bestGrid.Value)} from {hijack.DestinationMap}.");
        return bestGrid;
    }

    private void CleanupSyndicateBase()
    {
        HijackedShuttleArrived = false;

        if (Exists(_syndicateBaseMap))
            QueueDel(_syndicateBaseMap);

        _syndicateBaseMap = null;
        _syndicateBaseGrid = null;
    }
}
