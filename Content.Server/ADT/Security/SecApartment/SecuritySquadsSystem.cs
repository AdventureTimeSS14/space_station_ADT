// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using System.Linq;
using Content.Server.Popups;
using Content.Server.Station.Systems;
using Content.Shared.ADT.Security.SecApartment;
using Content.Shared.StationRecords;
using Content.Shared.StationRecords.Components;
using Content.Shared.StationRecords.Events;
using Content.Shared.StationRecords.Systems;
using Content.Shared.UserInterface;
using Robust.Server.GameObjects;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Security.SecApartment;

public sealed partial class SecuritySquadsSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private StationRecordsSystem _records = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private readonly Dictionary<EntityUid, bool> _dirtyStations = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SecuritySquadTabletComponent, ActivatableUIOpenAttemptEvent>(OnOpenAttempt);
        SubscribeLocalEvent<SecuritySquadTabletComponent, EntParentChangedMessage>(OnParentChanged);
        SubscribeLocalEvent<GeneralRecordCreatedEvent>(OnRecordCreated);
        SubscribeLocalEvent<RecordModifiedEvent>(OnRecordModified);
        SubscribeLocalEvent<RecordRemovedEvent>(OnRecordRemoved);

        Subs.BuiEvents<SecuritySquadTabletComponent>(SecApartmentUiKey.Key, subs =>
        {
            subs.Event<BoundUIOpenedEvent>(OnOpened);
            subs.Event<CreateSecuritySquadMessage>(OnCreate);
            subs.Event<RenameSecuritySquadMessage>(OnRename);
            subs.Event<DeleteSecuritySquadMessage>(OnDelete);
            subs.Event<AssignSecuritySquadMessage>(OnAssign);
            subs.Event<SetSecuritySquadCommanderMessage>(OnCommander);
            subs.Event<SetSecuritySquadColorMessage>(OnColor);
            subs.Event<AutoSecuritySquadsMessage>(OnAuto);
        });

        InitializeHud();
        InitializeTimers();
    }

    public override void Update(float frameTime)
    {
        if (_dirtyStations.Count == 0)
            return;

        foreach (var (uid, refreshMembers) in _dirtyStations)
        {
            if (!TryComp<SecuritySquadsComponent>(uid, out var squads))
                continue;

            var station = new Entity<SecuritySquadsComponent>(uid, squads);
            if (RemoveInvalidAssignments(station) || refreshMembers)
                RefreshMembers();

            UpdateTablets(station);
        }

        _dirtyStations.Clear();
    }

    private void MarkDirty(EntityUid station, bool refreshMembers = false)
    {
        _dirtyStations[station] = refreshMembers || _dirtyStations.GetValueOrDefault(station);
    }

    private EntityUid? GetStation(EntityUid uid)
    {
        var station = _station.GetOwningStation(uid);
        return HasComp<StationRecordsComponent>(station) ? station : null;
    }

    private void OnOpenAttempt(Entity<SecuritySquadTabletComponent> ent, ref ActivatableUIOpenAttemptEvent args)
    {
        if (args.Cancelled || GetStation(ent.Owner) != null)
            return;

        args.Cancel();
        if (!args.Silent)
            _popup.PopupEntity(Loc.GetString("security-squads-no-station"), ent.Owner, args.User);
    }

    private void OnParentChanged(Entity<SecuritySquadTabletComponent> ent, ref EntParentChangedMessage args)
    {
        if (!_ui.IsUiOpen(ent.Owner, SecApartmentUiKey.Key))
            return;

        if (GetStation(ent.Owner) is not { } station)
        {
            _ui.CloseUi(ent.Owner, SecApartmentUiKey.Key);
            return;
        }

        if (ent.Comp.Station == station)
            return;

        var squads = EnsureComp<SecuritySquadsComponent>(station);
        UpdateTablet(ent, station, BuildState((station, squads)));
    }

    private void OnOpened(Entity<SecuritySquadTabletComponent> ent, ref BoundUIOpenedEvent args)
    {
        if (GetStation(ent.Owner) is not { } station)
        {
            _ui.CloseUi(ent.Owner, SecApartmentUiKey.Key);
            return;
        }

        var squads = EnsureComp<SecuritySquadsComponent>(station);
        UpdateTablet(ent, station, BuildState((station, squads)));
    }

    private void OnRecordCreated(ref GeneralRecordCreatedEvent args)
    {
        MarkDirty(args.Station);
    }

    private void OnRecordModified(ref RecordModifiedEvent args)
    {
        if (!TryComp<SecuritySquadsComponent>(args.Station, out var squads))
            return;

        MarkDirty(args.Station, squads.Assignments.ContainsKey(args.Key.Id));
    }

    private void OnRecordRemoved(ref RecordRemovedEvent args)
    {
        MarkDirty(args.Station);
    }

    private bool TryGetSquads(
        Entity<SecuritySquadTabletComponent> tablet,
        EntityUid actor,
        int? revision,
        out Entity<SecuritySquadsComponent> station)
    {
        station = default;
        if (GetStation(tablet.Owner) is not { } owner)
        {
            _ui.CloseUi(tablet.Owner, SecApartmentUiKey.Key);
            return false;
        }

        station = (owner, EnsureComp<SecuritySquadsComponent>(owner));
        if (tablet.Comp.Station == owner && (revision == null || revision == station.Comp.Revision))
            return true;

        UpdateTablet(tablet, owner, BuildState(station));
        _popup.PopupEntity(Loc.GetString("security-squads-outdated"), tablet.Owner, actor);
        return false;
    }

    private void OnCreate(Entity<SecuritySquadTabletComponent> ent, ref CreateSecuritySquadMessage args)
    {
        if (!TryGetSquads(ent, args.Actor, null, out var station))
            return;

        var squads = station.Comp.Squads;
        if (squads.Count >= station.Comp.NumberIcons.Count
            || !SecuritySquadRules.IsNameAvailable(args.Name, squads.Values))
        {
            _popup.PopupEntity(Loc.GetString("security-squads-invalid-name-or-limit"), ent.Owner, args.Actor);
            return;
        }

        var number = 1;
        while (squads.ContainsKey(number))
        {
            number++;
        }

        AddSquad(station, number, args.Name.Trim(), null);
        station.Comp.Revision++;
        MarkDirty(station);
    }

    private void OnRename(Entity<SecuritySquadTabletComponent> ent, ref RenameSecuritySquadMessage args)
    {
        if (!TryGetSquads(ent, args.Actor, args.Revision, out var station) || !station.Comp.Squads.TryGetValue(args.Squad, out var squad))
            return;

        if (!SecuritySquadRules.IsNameAvailable(args.Name, station.Comp.Squads.Values, args.Squad))
        {
            _popup.PopupEntity(Loc.GetString("security-squads-invalid-name"), ent.Owner, args.Actor);
            return;
        }

        station.Comp.Squads[args.Squad] = squad with
        {
            Name = args.Name.Trim(),
        };
        MarkDirty(station);
    }

    private void OnDelete(Entity<SecuritySquadTabletComponent> ent, ref DeleteSecuritySquadMessage args)
    {
        if (!TryGetSquads(ent, args.Actor, args.Revision, out var station) || !station.Comp.Squads.Remove(args.Squad))
            return;

        foreach (var (id, number) in station.Comp.Assignments.ToArray())
        {
            if (number == args.Squad)
                station.Comp.Assignments.Remove(id);
        }

        station.Comp.Revision++;
        MarkDirty(station, true);
    }

    private void OnAssign(Entity<SecuritySquadTabletComponent> ent, ref AssignSecuritySquadMessage args)
    {
        if (!TryGetSquads(ent, args.Actor, args.Revision, out var station) || !IsInDepartment(station, args.CrewId))
            return;

        if (args.Squad != 0 && !station.Comp.Squads.ContainsKey(args.Squad))
            return;

        if (station.Comp.Assignments.GetValueOrDefault(args.CrewId) == args.Squad)
            return;

        RemoveAssignment(station, args.CrewId);
        if (args.Squad != 0)
            station.Comp.Assignments.Add(args.CrewId, args.Squad);

        MarkDirty(station, true);
    }

    private void OnCommander(Entity<SecuritySquadTabletComponent> ent, ref SetSecuritySquadCommanderMessage args)
    {
        if (!TryGetSquads(ent, args.Actor, args.Revision, out var station) || !station.Comp.Squads.TryGetValue(args.Squad, out var squad))
            return;

        if (args.Commander is { } commander && station.Comp.Assignments.GetValueOrDefault(commander) != args.Squad)
            return;

        station.Comp.Squads[args.Squad] = squad with
        {
            Commander = args.Commander,
        };
        MarkDirty(station);
    }

    private void OnColor(Entity<SecuritySquadTabletComponent> ent, ref SetSecuritySquadColorMessage args)
    {
        if (!TryGetSquads(ent, args.Actor, args.Revision, out var station) || !station.Comp.Squads.TryGetValue(args.Squad, out var squad))
            return;

        var color = new Color(args.Color.RByte, args.Color.GByte, args.Color.BByte);
        if (squad.Color == color)
            return;

        station.Comp.Squads[args.Squad] = squad with
        {
            Color = color,
        };
        MarkDirty(station, true);
    }

    private void OnAuto(Entity<SecuritySquadTabletComponent> ent, ref AutoSecuritySquadsMessage args)
    {
        if (!TryGetSquads(ent, args.Actor, null, out var station))
            return;

        var plans = PlanSquads(station.Comp, GetCrew(station));
        if (plans.Count == 0)
        {
            _popup.PopupEntity(Loc.GetString("security-squads-no-crew"), ent.Owner, args.Actor);
            return;
        }

        station.Comp.Assignments.Clear();
        station.Comp.Squads.Clear();

        for (var i = 0; i < plans.Count; i++)
        {
            var plan = plans[i];
            var number = i + 1;
            var name = Loc.GetString(plan.Name);
            if (plans.Count(p => p.Name == plan.Name) > 1)
                name = $"{name} {number}";

            AddSquad(station, number, name, plan.Members[0]);
            foreach (var member in plan.Members)
            {
                station.Comp.Assignments.Add(member, number);
            }
        }

        station.Comp.Revision++;
        MarkDirty(station, true);
    }

    private void AddSquad(Entity<SecuritySquadsComponent> station, int number, string name, uint? commander)
    {
        var icon = station.Comp.NumberIcons[number - 1];
        var color = ProtoMan.Index(icon).Color;
        station.Comp.Squads.Add(number, new SecuritySquadView(number, icon, color, name, commander));
    }

    private bool IsInDepartment(Entity<SecuritySquadsComponent> station, uint id)
    {
        return _records.TryGetRecord<GeneralStationRecord>(new StationRecordKey(id, station.Owner), out var record)
            && ProtoMan.Index(station.Comp.Department).Roles.Contains(record.JobPrototype);
    }

    private List<(uint Id, GeneralStationRecord Record)> GetCrew(Entity<SecuritySquadsComponent> station)
    {
        var department = ProtoMan.Index(station.Comp.Department);
        return _records.GetRecordsOfType<GeneralStationRecord>(station.Owner)
            .Where(r => department.Roles.Contains(r.Item2.JobPrototype))
            .OrderByDescending(r => r.Item2.DisplayPriority)
            .ThenBy(r => r.Item2.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private bool RemoveInvalidAssignments(Entity<SecuritySquadsComponent> station)
    {
        var removed = false;
        foreach (var id in station.Comp.Assignments.Keys.ToArray())
        {
            if (IsInDepartment(station, id))
                continue;

            RemoveAssignment(station, id);
            removed = true;
        }

        return removed;
    }

    private void RemoveAssignment(Entity<SecuritySquadsComponent> station, uint id)
    {
        if (!station.Comp.Assignments.Remove(id, out var number))
            return;

        if (!station.Comp.Squads.TryGetValue(number, out var squad) || squad.Commander != id)
            return;

        station.Comp.Squads[number] = squad with
        {
            Commander = null,
        };
    }

    private SecuritySquadState BuildState(Entity<SecuritySquadsComponent> station)
    {
        var crew = new List<SecuritySquadCrew>();
        foreach (var (id, record) in GetCrew(station))
        {
            var squad = station.Comp.Assignments.GetValueOrDefault(id);
            crew.Add(new SecuritySquadCrew(id, record.Name, record.JobTitle, record.JobIcon, squad));
        }

        return new SecuritySquadState(
            station.Comp.Revision,
            station.Comp.NumberIcons.Count,
            station.Comp.Squads.Values.ToList(),
            crew,
            GetTimers(station.Owner));
    }

    private void UpdateTablets(Entity<SecuritySquadsComponent> station)
    {
        SecuritySquadState? state = null;
        var query = EntityQueryEnumerator<SecuritySquadTabletComponent>();
        while (query.MoveNext(out var uid, out var tablet))
        {
            if (!_ui.IsUiOpen(uid, SecApartmentUiKey.Key) || GetStation(uid) != station.Owner)
                continue;

            state ??= BuildState(station);
            UpdateTablet((uid, tablet), station.Owner, state);
        }
    }

    private void UpdateTablet(Entity<SecuritySquadTabletComponent> tablet, EntityUid station, SecuritySquadState state)
    {
        tablet.Comp.Station = station;
        _ui.SetUiState(tablet.Owner, SecApartmentUiKey.Key, state);
    }
}
