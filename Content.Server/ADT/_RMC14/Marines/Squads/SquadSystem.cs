// SPDX-License-Identifier: MIT
// Copyright (c) 2026 RMC-14, https://github.com/RMC-14/RMC-14

using Robust.Shared.Prototypes;

namespace Content.Server._RMC14.Marines.Squads;

public sealed partial class SquadSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SquadMemberComponent, ComponentShutdown>(OnMemberShutdown);
    }

    private void OnMemberShutdown(Entity<SquadMemberComponent> ent, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(ent.Comp.Squad) || !TryComp<SquadTeamComponent>(ent.Comp.Squad, out var team))
            return;

        team.Members.Remove(ent.Owner);
        if (team.Leader == ent.Owner)
            team.Leader = null;

        var ev = new SquadMemberRemovedEvent((ent.Comp.Squad, team), ent.Owner);
        RaiseLocalEvent(ref ev);

        if (team.Members.Count == 0)
            QueueDel(ent.Comp.Squad);
    }

    public Entity<SquadTeamComponent> CreateSquad(EntProtoId prototype)
    {
        var squad = Spawn(prototype);
        return (squad, EnsureComp<SquadTeamComponent>(squad));
    }

    public void AddMember(Entity<SquadTeamComponent?> squad, EntityUid uid, bool leader = false)
    {
        if (!Resolve(squad.Owner, ref squad.Comp))
            return;

        if (squad.Comp.Members.Contains(uid))
            return;

        RemComp<SquadMemberComponent>(uid);
        var member = EnsureComp<SquadMemberComponent>(uid);
        member.Squad = squad.Owner;
        squad.Comp.Members.Add(uid);
        if (leader)
            squad.Comp.Leader ??= uid;

        var ev = new SquadMemberAddedEvent((squad.Owner, squad.Comp), uid);
        RaiseLocalEvent(ref ev);
    }
}
