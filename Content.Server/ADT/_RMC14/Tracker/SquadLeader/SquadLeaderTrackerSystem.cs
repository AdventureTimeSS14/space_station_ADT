// SPDX-License-Identifier: MIT
// Copyright (c) 2026 RMC-14, https://github.com/RMC-14/RMC-14

using System.Linq;
using Content.Server._RMC14.Marines.Squads;
using Content.Server.Administration.Logs;
using Content.Shared._RMC14.Marines.Squads;
using Content.Shared._RMC14.Tracker.SquadLeader;
using Content.Shared.Alert;
using Content.Shared.Database;
using Content.Shared.Mind.Components;
using Content.Shared.StatusIcon.Components;
using Robust.Server.GameObjects;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server._RMC14.Tracker.SquadLeader;

public sealed partial class SquadLeaderTrackerSystem : EntitySystem
{
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private TrackerSystem _tracker = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SquadMemberAddedEvent>(OnSquadMemberAdded);
        SubscribeLocalEvent<SquadMemberRemovedEvent>(OnSquadMemberRemoved);
        SubscribeLocalEvent<SquadMemberComponent, MindAddedMessage>(OnMindChanged);
        SubscribeLocalEvent<SquadMemberComponent, MindRemovedMessage>(OnMindChanged);
        SubscribeLocalEvent<SquadLeaderTrackerComponent, SquadLeaderTrackerClickedEvent>(OnTrackerClicked);

        Subs.BuiEvents<SquadLeaderTrackerComponent>(SquadLeaderTrackerUI.Key, subs =>
        {
            subs.Event<SquadLeaderTrackerChangeTrackedMsg>(OnChangeTracked);
            subs.Event<SquadLeaderTrackerSetObjectiveMsg>(OnSetObjective);
        });
    }

    public override void Update(float frameTime)
    {
        var time = _timing.CurTime;
        var query = EntityQueryEnumerator<ActorComponent, SquadLeaderTrackerComponent, SquadMemberComponent>();
        while (query.MoveNext(out var uid, out _, out var tracker, out var member))
        {
            if (time < tracker.UpdateAt)
                continue;

            tracker.UpdateAt = time + tracker.UpdateEvery;
            UpdateDirection((uid, tracker, member));
        }
    }

    private void OnSquadMemberAdded(ref SquadMemberAddedEvent args)
    {
        EnsureComp<AlertsComponent>(args.Member);
        EnsureComp<SquadLeaderTrackerComponent>(args.Member);
        _ui.SetUi(args.Member, SquadLeaderTrackerUI.Key, new InterfaceData("SquadInfoBui", requireInputValidation: false));
        UpdateSquadUi(args.Squad);
    }

    private void OnSquadMemberRemoved(ref SquadMemberRemovedEvent args)
    {
        if (!TerminatingOrDeleted(args.Member))
        {
            _ui.CloseUi(args.Member, SquadLeaderTrackerUI.Key);
            _alerts.ClearAlert(args.Member, args.Squad.Comp.Alert);
            RemComp<SquadLeaderTrackerComponent>(args.Member);
        }

        UpdateSquadUi(args.Squad);
    }

    private void OnMindChanged<T>(Entity<SquadMemberComponent> ent, ref T args) where T : MindEvent
    {
        if (TryComp<SquadTeamComponent>(ent.Comp.Squad, out var team))
            UpdateSquadUi((ent.Comp.Squad, team));
    }

    private void OnTrackerClicked(Entity<SquadLeaderTrackerComponent> ent, ref SquadLeaderTrackerClickedEvent args)
    {
        if (args.Handled || !TryGetSquad(ent.Owner, out var squad))
            return;

        args.Handled = true;
        _ui.TryOpenUi(ent.Owner, SquadLeaderTrackerUI.Key, ent.Owner);
        UpdateUi(ent, squad);
    }

    private void OnChangeTracked(Entity<SquadLeaderTrackerComponent> ent, ref SquadLeaderTrackerChangeTrackedMsg args)
    {
        if (!TryGetSquad(ent.Owner, out var squad))
            return;

        EntityUid? target = null;
        if (args.Target != null && (!TryGetEntity(args.Target, out target) || !squad.Comp.Members.Contains(target.Value)))
            return;

        ent.Comp.Target = target;
        ent.Comp.UpdateAt = TimeSpan.Zero;
        UpdateUi(ent, squad);
    }

    private void OnSetObjective(Entity<SquadLeaderTrackerComponent> ent, ref SquadLeaderTrackerSetObjectiveMsg args)
    {
        if (!TryGetSquad(ent.Owner, out var squad) || squad.Comp.Leader != ent.Owner || !Enum.IsDefined(args.Type))
            return;

        var objective = args.Objective.Trim();
        if (objective.Length > squad.Comp.MaxObjectiveLength)
            objective = objective[..squad.Comp.MaxObjectiveLength];

        if (objective == squad.Comp.Objectives.GetValueOrDefault(args.Type, string.Empty))
            return;

        if (objective.Length == 0)
            squad.Comp.Objectives.Remove(args.Type);
        else
            squad.Comp.Objectives[args.Type] = objective;

        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(ent.Owner):player} set {args.Type} squad objective to \"{objective}\"");
        UpdateSquadUi(squad);
    }

    private bool TryGetSquad(EntityUid uid, out Entity<SquadTeamComponent> squad)
    {
        squad = default;
        if (!TryComp<SquadMemberComponent>(uid, out var member) || !TryComp<SquadTeamComponent>(member.Squad, out var team))
            return false;

        squad = (member.Squad, team);
        return true;
    }

    private EntityUid? GetTarget(SquadLeaderTrackerComponent tracker, SquadTeamComponent team)
    {
        if (tracker.Target is { } target && team.Members.Contains(target))
            return target;

        return team.Leader;
    }

    private void UpdateDirection(Entity<SquadLeaderTrackerComponent, SquadMemberComponent> ent)
    {
        if (!TryComp<SquadTeamComponent>(ent.Comp2.Squad, out var team))
            return;

        var target = GetTarget(ent.Comp1, team);
        _alerts.ShowAlert(ent.Owner, team.Alert, _tracker.GetAlertSeverity(ent.Owner, target));
    }

    private void UpdateSquadUi(Entity<SquadTeamComponent> squad)
    {
        foreach (var member in squad.Comp.Members)
        {
            if (TryComp<SquadLeaderTrackerComponent>(member, out var tracker))
                UpdateUi((member, tracker), squad);
        }
    }

    private void UpdateUi(Entity<SquadLeaderTrackerComponent> ent, Entity<SquadTeamComponent> squad)
    {
        if (!_ui.IsUiOpen(ent.Owner, SquadLeaderTrackerUI.Key))
            return;

        var state = new SquadLeaderTrackerBoundUserInterfaceState(
            Name(squad.Owner),
            GetNetEntity(squad.Comp.Leader),
            GetNetEntity(GetTarget(ent.Comp, squad.Comp)),
            squad.Comp.Leader == ent.Owner,
            squad.Comp.MaxObjectiveLength,
            GetMembers(squad),
            new Dictionary<SquadObjectiveType, string>(squad.Comp.Objectives));
        _ui.SetUiState(ent.Owner, SquadLeaderTrackerUI.Key, state);
    }

    private List<SquadLeaderTrackerMember> GetMembers(Entity<SquadTeamComponent> squad)
    {
        var members = new List<SquadLeaderTrackerMember>();
        foreach (var member in squad.Comp.Members)
        {
            if (TerminatingOrDeleted(member))
                continue;

            if (squad.Comp.HideMindless && squad.Comp.Leader != member && !HasMind(member))
                continue;

            var icon = CompOrNull<JobStatusComponent>(member)?.JobStatusIcon;
            members.Add(new SquadLeaderTrackerMember(GetNetEntity(member), Name(member), icon));
        }

        return members.OrderBy(m => m.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private bool HasMind(EntityUid uid)
    {
        return TryComp<MindContainerComponent>(uid, out var mind) && mind.HasMind;
    }
}
