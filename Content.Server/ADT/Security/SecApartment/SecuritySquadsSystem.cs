using System.Linq;
using Content.Server.ADT.Medical.CrewMonitoring;
using Content.Server.DeviceLinking.Components;
using Content.Server.Popups;
using Content.Server.Station.Systems;
using Content.Shared.ADT.Medical.SuitSensors;
using Content.Shared.ADT.Security.SecApartment;
using Content.Shared.GameTicking;
using Content.Shared.Roles;
using Content.Shared.StationRecords;
using Content.Shared.StationRecords.Components;
using Content.Shared.StationRecords.Events;
using Content.Shared.StationRecords.Systems;
using Content.Shared.UserInterface;
using Robust.Server.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Security.SecApartment;

public sealed partial class SecuritySquadsSystem : EntitySystem
{
    [Dependency] private StationSystem _station = default!;
    [Dependency] private StationRecordsSystem _records = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private ADTCrewMonitoringConsoleSystem _monitor = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MetaDataSystem _metadata = default!;
    [Dependency] private PopupSystem _popup = default!;

    private static readonly ProtoId<DepartmentPrototype> Security = "Security";
    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan TimerHistory = TimeSpan.FromMinutes(5);
    private TimeSpan _nextUpdate;
    private TimeSpan _nextWearerSearch;

    public override void Initialize()
    {
        SubscribeLocalEvent<SecuritySquadTabletComponent, ActivatableUIOpenAttemptEvent>(OnOpenAttempt);
        SubscribeLocalEvent<SecuritySquadTabletComponent, BoundUIOpenedEvent>(OnOpened);
        SubscribeLocalEvent<SecuritySquadTabletComponent, BoundUIClosedEvent>(OnClosed);
        SubscribeLocalEvent<SecuritySquadTabletComponent, ComponentShutdown>(OnTabletShutdown);
        SubscribeLocalEvent<SecuritySquadsComponent, ComponentShutdown>(OnStationShutdown);

        SubscribeLocalEvent<SecuritySquadTabletComponent, CreateSecuritySquadMessage>(OnCreate);
        SubscribeLocalEvent<SecuritySquadTabletComponent, RenameSecuritySquadMessage>(OnRename);
        SubscribeLocalEvent<SecuritySquadTabletComponent, DeleteSecuritySquadMessage>(OnDelete);
        SubscribeLocalEvent<SecuritySquadTabletComponent, SetSecuritySquadIconMessage>(OnIcon);
        SubscribeLocalEvent<SecuritySquadTabletComponent, AssignSecuritySquadMessage>(OnAssign);
        SubscribeLocalEvent<SecuritySquadTabletComponent, SetSecuritySquadCommanderMessage>(OnCommander);
        SubscribeLocalEvent<SecuritySquadTabletComponent, AutoSecuritySquadsMessage>(OnAuto);

        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);
        SubscribeLocalEvent<RecordRemovedEvent>(OnRecordRemoved);
        SubscribeLocalEvent<RecordModifiedEvent>(OnRecordModified);
        SubscribeLocalEvent<ActiveSignalTimerComponent, ComponentStartup>(OnTimerStarted);
        SubscribeLocalEvent<ActiveSignalTimerComponent, ComponentShutdown>(OnTimerStopped);
        SubscribeLocalEvent<SignalTimerComponent, ComponentShutdown>(OnTimerRemoved);
    }

    public override void Update(float frameTime)
    {
        if (_timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + UpdateInterval;
        var stations = EntityQueryEnumerator<SecuritySquadsComponent>();
        while (stations.MoveNext(out var station, out var data))
        {
            foreach (var id in data.Assignments.Keys.ToArray())
            {
                if (!IsSecurity(new StationRecordKey(id, station)))
                    RemoveAssignment(data, id);
            }

            foreach (var (timer, stopped) in data.StoppedTimers.ToArray())
            {
                if (_timing.CurTime - stopped >= TimerHistory || GetStation(timer) != station)
                    data.StoppedTimers.Remove(timer);
            }
        }

        RefreshWearers();
        var snapshots = new Dictionary<EntityUid, StationSnapshot>();
        var tablets = EntityQueryEnumerator<SecuritySquadTabletComponent>();
        while (tablets.MoveNext(out var tablet, out _))
        {
            if (!_ui.IsUiOpen(tablet, SecApartmentUiKey.Key))
                continue;

            if (GetStation(tablet) is not { } owner)
            {
                _ui.CloseUi(tablet, SecApartmentUiKey.Key);
                continue;
            }

            if (!snapshots.TryGetValue(owner, out var snapshot))
            {
                snapshot = BuildSnapshot(owner, EnsureComp<SecuritySquadsComponent>(owner));
                snapshots.Add(owner, snapshot);
            }

            UpdateTablet(tablet, owner, snapshot);
        }
    }

    private EntityUid? GetStation(EntityUid uid)
    {
        if (TerminatingOrDeleted(uid))
            return null;

        var station = _station.GetOwningStation(uid);
        return HasComp<StationRecordsComponent>(station) ? station : null;
    }

    private void OnOpenAttempt(Entity<SecuritySquadTabletComponent> ent, ref ActivatableUIOpenAttemptEvent args)
    {
        if (GetStation(ent.Owner) == null)
            args.Cancel();
    }

    private void OnOpened(Entity<SecuritySquadTabletComponent> ent, ref BoundUIOpenedEvent args)
    {
        if (Equals(args.UiKey, SecApartmentUiKey.Key)
            && _ui.IsUiOpen(ent.Owner, SecApartmentUiKey.Key)
            && GetStation(ent.Owner) is { } station)
            UpdateTablet(ent.Owner, station, BuildSnapshot(station, EnsureComp<SecuritySquadsComponent>(station)));
    }

    private void OnClosed(Entity<SecuritySquadTabletComponent> ent, ref BoundUIClosedEvent args)
    {
        if (Equals(args.UiKey, SecApartmentUiKey.Key) && !_ui.IsUiOpen(ent.Owner, SecApartmentUiKey.Key))
            _monitor.DisconnectSquadTablet(ent.Owner);
    }

    private void OnTabletShutdown(Entity<SecuritySquadTabletComponent> ent, ref ComponentShutdown args)
        => _monitor.DisconnectSquadTablet(ent.Owner);

    private void OnStationShutdown(Entity<SecuritySquadsComponent> ent, ref ComponentShutdown args)
    {
        foreach (var wearer in ent.Comp.Wearers.Values)
            RemoveIcon(wearer);
    }

    private void OnRoundRestart(RoundRestartCleanupEvent args)
    {
        var query = EntityQueryEnumerator<SecuritySquadsComponent>();
        while (query.MoveNext(out var data))
        {
            foreach (var wearer in data.Wearers.Values)
                RemoveIcon(wearer);

            data.Wearers.Clear();
            data.Assignments.Clear();
            data.Squads.Clear();
            data.StoppedTimers.Clear();
            data.Revision++;
        }

        _nextUpdate = TimeSpan.Zero;
        _nextWearerSearch = TimeSpan.Zero;
    }

    private bool TryGetData(EntityUid tablet, SecuritySquadMessage msg, out EntityUid station, out SecuritySquadsComponent data)
    {
        station = default;
        data = default!;
        if (!Equals(msg.UiKey, SecApartmentUiKey.Key)
            || !_ui.IsUiOpen(tablet, SecApartmentUiKey.Key, msg.Actor)
            || GetStation(tablet) is not { } owner
            || msg.Station != GetNetEntity(owner))
            return false;

        station = owner;
        data = EnsureComp<SecuritySquadsComponent>(station);
        if (msg.Revision == data.Revision)
            return true;

        _popup.PopupEntity(Loc.GetString("security-squads-changed"), tablet, msg.Actor);
        UpdateTablet(tablet, station, BuildSnapshot(station, data));
        return false;
    }

    private static bool IsAvailableName(SecuritySquadsComponent data, string? name, int except = 0)
        => !string.IsNullOrWhiteSpace(name)
            && name.Length <= SecuritySquadLimits.MaxNameLength
            && !name.Any(char.IsControl)
            && !data.Squads.Values.Any(s => s.Id != except && string.Equals(s.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));

    private void OnCreate(EntityUid uid, SecuritySquadTabletComponent comp, CreateSecuritySquadMessage msg)
    {
        if (!TryGetData(uid, msg, out var station, out var data))
            return;

        if (data.Squads.Count >= SecuritySquadLimits.Icons.Length || !IsAvailableName(data, msg.Name))
        {
            _popup.PopupEntity(Loc.GetString("security-squads-invalid-name-or-limit"), uid, msg.Actor);
            return;
        }

        var name = msg.Name.Trim();
        var icon = SecuritySquadLimits.Icons.First(i => data.Squads.Values.All(s => s.Icon != i));
        if ((string.Equals(name, "Бриг", StringComparison.OrdinalIgnoreCase)
             || string.Equals(name, "Brig", StringComparison.OrdinalIgnoreCase))
            && data.Squads.Values.All(s => s.Icon != SecuritySquadIcon.Omicron))
            icon = SecuritySquadIcon.Omicron;
        var id = data.NextId++;
        data.Squads.Add(id, new(id, name, icon, null));
        Changed(station, data);
    }

    private void OnRename(EntityUid uid, SecuritySquadTabletComponent comp, RenameSecuritySquadMessage msg)
    {
        if (!TryGetData(uid, msg, out var station, out var data) || !data.Squads.TryGetValue(msg.Id, out var squad))
            return;

        if (!IsAvailableName(data, msg.Name, msg.Id))
        {
            _popup.PopupEntity(Loc.GetString("security-squads-invalid-name"), uid, msg.Actor);
            return;
        }

        var name = msg.Name.Trim();
        if (squad.Name == name)
            return;

        data.Squads[msg.Id] = squad with { Name = name };
        Changed(station, data);
    }

    private void OnDelete(EntityUid uid, SecuritySquadTabletComponent comp, DeleteSecuritySquadMessage msg)
    {
        if (!TryGetData(uid, msg, out var station, out var data) || !data.Squads.Remove(msg.Id))
            return;

        foreach (var id in data.Assignments.Where(a => a.Value == msg.Id).Select(a => a.Key).ToArray())
            RemoveAssignment(data, id);

        Changed(station, data);
    }

    private void OnIcon(EntityUid uid, SecuritySquadTabletComponent comp, SetSecuritySquadIconMessage msg)
    {
        if (!TryGetData(uid, msg, out var station, out var data)
            || !data.Squads.TryGetValue(msg.Id, out var squad)
            || !Enum.IsDefined(msg.Icon)
            || squad.Icon == msg.Icon
            || data.Squads.Values.Any(s => s.Id != msg.Id && s.Icon == msg.Icon))
            return;

        data.Squads[msg.Id] = squad with { Icon = msg.Icon };
        Changed(station, data);
    }

    private void OnAssign(EntityUid uid, SecuritySquadTabletComponent comp, AssignSecuritySquadMessage msg)
    {
        if (!TryGetData(uid, msg, out var station, out var data)
            || !IsSecurity(new StationRecordKey(msg.CrewId, station))
            || (msg.SquadId != 0 && !data.Squads.ContainsKey(msg.SquadId))
            || data.Assignments.GetValueOrDefault(msg.CrewId) == msg.SquadId)
            return;

        if (msg.SquadId == 0)
        {
            RemoveAssignment(data, msg.CrewId);
        }
        else
        {
            if (data.Assignments.TryGetValue(msg.CrewId, out var previous)
                && data.Squads.TryGetValue(previous, out var previousSquad)
                && previousSquad.Commander == msg.CrewId)
                data.Squads[previous] = previousSquad with { Commander = null };

            data.Assignments[msg.CrewId] = msg.SquadId;
        }

        Changed(station, data, searchImmediately: msg.SquadId != 0 && !data.Wearers.ContainsKey(msg.CrewId));
    }

    private void OnCommander(EntityUid uid, SecuritySquadTabletComponent comp, SetSecuritySquadCommanderMessage msg)
    {
        if (!TryGetData(uid, msg, out var station, out var data)
            || !data.Squads.TryGetValue(msg.Id, out var squad)
            || squad.Commander == msg.Commander
            || (msg.Commander is { } commander && (data.Assignments.GetValueOrDefault(commander) != msg.Id
                || !IsSecurity(new StationRecordKey(commander, station)))))
            return;

        data.Squads[msg.Id] = squad with { Commander = msg.Commander };
        Changed(station, data);
    }

    private void OnAuto(EntityUid uid, SecuritySquadTabletComponent comp, AutoSecuritySquadsMessage msg)
    {
        if (!TryGetData(uid, msg, out var station, out var data))
            return;

        var plan = SecuritySquadPlanner.Plan(GetSecurityCrew(station)
            .Select(c => new SecuritySquadPlanner.Crew(c.Id, c.Record.JobPrototype, c.Record.Species)));
        if (plan.Count == 0 || plan.Count > SecuritySquadLimits.Icons.Length)
        {
            _popup.PopupEntity(Loc.GetString(plan.Count == 0 ? "security-squads-no-crew" : "security-squads-auto-limit"), uid, msg.Actor);
            return;
        }

        data.Assignments.Clear();
        data.Squads.Clear();

        var names = new Dictionary<string, int>();
        var hasInvestigation = plan.Any(s => s.NameKey == "security-squads-auto-detective");
        var hasBrig = plan.Any(s => s.NameKey == "security-squads-auto-brig");
        var availableIcons = new Queue<SecuritySquadIcon>(SecuritySquadLimits.Icons
            .Where(icon => (!hasInvestigation || icon != SecuritySquadIcon.Delta)
                && (!hasBrig || icon != SecuritySquadIcon.Omicron)));

        for (var i = 0; i < plan.Count; i++)
        {
            var group = plan[i];
            var number = names.GetValueOrDefault(group.NameKey) + 1;
            names[group.NameKey] = number;
            var name = Loc.GetString(group.NameKey);
            if (plan.Count(s => s.NameKey == group.NameKey) > 1)
                name = $"{name} {number}";

            var id = data.NextId++;
            var icon = group.NameKey switch
            {
                "security-squads-auto-detective" => SecuritySquadIcon.Delta,
                "security-squads-auto-brig" => SecuritySquadIcon.Omicron,
                _ => availableIcons.Dequeue(),
            };
            data.Squads.Add(id, new(id, name, icon, group.Commander));
            foreach (var member in group.Members)
                data.Assignments.Add(member.Id, id);
        }

        Changed(station, data, searchImmediately: true);
    }

    private void Changed(EntityUid station, SecuritySquadsComponent data, bool searchImmediately = false)
    {
        data.Revision++;
        RefreshWearers(searchImmediately);
        StationSnapshot? snapshot = null;
        var query = EntityQueryEnumerator<SecuritySquadTabletComponent>();
        while (query.MoveNext(out var tablet, out _))
        {
            if (_ui.IsUiOpen(tablet, SecApartmentUiKey.Key) && GetStation(tablet) == station)
                UpdateTablet(tablet, station, snapshot ??= BuildSnapshot(station, data));
        }
    }

    private bool IsSecurity(StationRecordKey key)
        => _records.TryGetRecord<GeneralStationRecord>(key, out var record)
            && ProtoMan.TryIndex(Security, out var department)
            && department.Roles.Contains(record.JobPrototype);

    private List<(uint Id, GeneralStationRecord Record)> GetSecurityCrew(EntityUid station)
    {
        if (!ProtoMan.TryIndex(Security, out var department))
            return new();

        return _records.GetRecordsOfType<GeneralStationRecord>(station)
            .Where(r => department.Roles.Contains(r.Item2.JobPrototype))
            .OrderByDescending(r => r.Item2.DisplayPriority)
            .ThenBy(r => r.Item2.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private void OnRecordRemoved(ref RecordRemovedEvent args)
    {
        if (TryComp<SecuritySquadsComponent>(args.Station, out var data))
            RemoveAssignment(data, args.Key.Id);
    }

    private void OnRecordModified(ref RecordModifiedEvent args)
    {
        if (TryComp<SecuritySquadsComponent>(args.Station, out var data) && !IsSecurity(args.Key))
            RemoveAssignment(data, args.Key.Id);
    }

    private void RemoveAssignment(SecuritySquadsComponent data, uint id)
    {
        if (!data.Assignments.Remove(id, out var squadId))
            return;

        if (data.Squads.TryGetValue(squadId, out var squad) && squad.Commander == id)
            data.Squads[squadId] = squad with { Commander = null };

        if (data.Wearers.Remove(id, out var wearer))
            RemoveIcon(wearer);

        data.Revision++;
    }

    private void OnTimerStarted(Entity<ActiveSignalTimerComponent> ent, ref ComponentStartup args)
    {
        if (GetStation(ent.Owner) is { } station && TryComp<SecuritySquadsComponent>(station, out var data))
            data.StoppedTimers.Remove(ent.Owner);
    }

    private void OnTimerStopped(Entity<ActiveSignalTimerComponent> ent, ref ComponentShutdown args)
    {
        if (GetStation(ent.Owner) is { } station && HasComp<SignalTimerComponent>(ent.Owner))
            EnsureComp<SecuritySquadsComponent>(station).StoppedTimers[ent.Owner] = _timing.CurTime;
    }

    private void OnTimerRemoved(Entity<SignalTimerComponent> ent, ref ComponentShutdown args)
    {
        if (GetStation(ent.Owner) is { } station && TryComp<SecuritySquadsComponent>(station, out var data))
            data.StoppedTimers.Remove(ent.Owner);
    }

    private List<SecuritySquadTimer> GetTimers(EntityUid station, SecuritySquadsComponent data)
    {
        var result = new List<SecuritySquadTimer>();
        var query = EntityQueryEnumerator<SignalTimerComponent, ActiveSignalTimerComponent>();
        while (query.MoveNext(out var uid, out var timer, out var active))
        {
            if (GetStation(uid) != station)
                continue;

            var remaining = active.TriggerTime - (_timing.CurTime - _metadata.GetPauseTime(uid));
            int? duration = active.RunDuration is { } delay ? Seconds(delay) : null;
            result.Add(new(GetNetEntity(uid), TimerName(uid, timer), true, Seconds(remaining), duration));
        }

        foreach (var (uid, stopped) in data.StoppedTimers)
        {
            if (TryComp<SignalTimerComponent>(uid, out var timer) && !HasComp<ActiveSignalTimerComponent>(uid)
                && GetStation(uid) == station && _timing.CurTime - stopped < TimerHistory)
                result.Add(new(GetNetEntity(uid), TimerName(uid, timer), false, Seconds(_timing.CurTime - stopped, false), null));
        }

        return result.OrderByDescending(t => t.Active).ThenBy(t => t.Seconds)
            .ThenBy(t => t.Label).ToList();
    }

    private string TimerName(EntityUid uid, SignalTimerComponent timer)
        => string.IsNullOrWhiteSpace(timer.Label) ? Name(uid) : timer.Label;

    private static int Seconds(TimeSpan time, bool roundUp = true)
        => (int)Math.Clamp(roundUp ? Math.Ceiling(time.TotalSeconds) : Math.Floor(time.TotalSeconds), 0, int.MaxValue);

    private sealed record StationSnapshot(
        SecuritySquadsComponent Data,
        List<SecuritySquadView> Squads,
        List<SecuritySquadCrew> Crew,
        List<SecuritySquadTimer> Timers);

    private StationSnapshot BuildSnapshot(EntityUid station, SecuritySquadsComponent data)
    {
        var crew = GetSecurityCrew(station).Select(c => new SecuritySquadCrew(
            c.Id, c.Record.Name, c.Record.JobTitle, c.Record.JobIcon,
            data.Assignments.GetValueOrDefault(c.Id), SquadHealth.Unknown)).ToList();

        return new(data, data.Squads.Values.OrderBy(s => s.Id).ToList(), crew, GetTimers(station, data));
    }

    private void UpdateTablet(EntityUid tablet, EntityUid station, StationSnapshot snapshot)
    {
        var health = new Dictionary<uint, ADTSuitSensorStatus>();
        var sensors = _monitor.GetSquadTabletSensors(tablet, station, out var online, out var connected);
        var component = Comp<SecuritySquadTabletComponent>(tablet);
        if (connected)
            component.SensorWarmupUntil = _timing.CurTime + TimeSpan.FromSeconds(2);

        foreach (var sensor in sensors)
        {
            if (!sensor.IsActive || sensor.Mode == ADTSuitSensorMode.SensorOff
                || !TryGetEntity(sensor.OwnerUid, out var owner)
                || !TryGetWornRecord(owner.Value, out var key) || key.OriginStation != station
                || (snapshot.Data.Wearers.TryGetValue(key.Id, out var wearer) && wearer != owner.Value))
                continue;

            if (health.TryGetValue(key.Id, out var previousSensor))
            {
                var hasVitals = sensor.Mode != ADTSuitSensorMode.SensorBinary;
                var previousHasVitals = previousSensor.Mode != ADTSuitSensorMode.SensorBinary;
                if ((previousHasVitals && !hasVitals)
                    || (previousHasVitals == hasVitals && previousSensor.Timestamp >= sensor.Timestamp))
                    continue;
            }

            health[key.Id] = sensor;
        }

        var missingHealth = online && _timing.CurTime < component.SensorWarmupUntil
            ? SquadHealth.Pending
            : SquadHealth.Unknown;
        var crew = snapshot.Crew.Select(c => c with
        {
            Health = health.TryGetValue(c.Id, out var sensor) ? GetHealth(sensor) : missingHealth,
        }).ToList();
        var state = new SecuritySquadState(GetNetEntity(station), Name(station),
            snapshot.Data.Revision, snapshot.Squads, crew, snapshot.Timers);

        if (_ui.TryGetUiState<SecuritySquadState>(tablet, SecApartmentUiKey.Key, out var previous)
            && previous.Station == state.Station && previous.StationName == state.StationName
            && previous.Revision == state.Revision && previous.Squads.SequenceEqual(state.Squads)
            && previous.Crew.SequenceEqual(state.Crew) && previous.Timers.SequenceEqual(state.Timers))
            return;

        _ui.SetUiState(tablet, SecApartmentUiKey.Key, state);
    }
}
