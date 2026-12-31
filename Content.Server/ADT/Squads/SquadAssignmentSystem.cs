using Content.Server._RMC14.Marines.Squads;
using Content.Server.Antag;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Squads;

public sealed partial class SquadAssignmentSystem : EntitySystem
{
    [Dependency] private SquadSystem _squad = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SquadJoinOnSpawnComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<AntagSquadRuleComponent, AfterAntagEntitySelectedEvent>(OnAntagSelected);
        SubscribeLocalEvent<SquadMemberComponent, DragonRiftMobSpawnedEvent>(OnRiftMobSpawned);
    }

    private void OnMapInit(Entity<SquadJoinOnSpawnComponent> ent, ref MapInitEvent args)
    {
        var squad = ent.Comp.Scope switch
        {
            SquadJoinScope.Grid => GetGridSquad(ent),
            SquadJoinScope.Global => GetGlobalSquad(ent.Comp.Squad),
            _ => _squad.CreateSquad(ent.Comp.Squad).Owner,
        };

        _squad.AddMember(squad, ent.Owner, ent.Comp.Leader);
    }

    private void OnAntagSelected(Entity<AntagSquadRuleComponent> ent, ref AfterAntagEntitySelectedEvent args)
    {
        if (ent.Comp.SquadUid is not { } squad || TerminatingOrDeleted(squad))
        {
            squad = _squad.CreateSquad(ent.Comp.Squad);
            ent.Comp.SquadUid = squad;
        }

        _squad.AddMember(squad, args.EntityUid, ent.Comp.Leaders.Contains(args.Def.ID));
    }

    private void OnRiftMobSpawned(Entity<SquadMemberComponent> ent, ref DragonRiftMobSpawnedEvent args)
    {
        _squad.AddMember(ent.Comp.Squad, args.Mob);
    }

    private EntityUid GetGridSquad(Entity<SquadJoinOnSpawnComponent> ent)
    {
        if (Transform(ent.Owner).GridUid is not { } grid)
            return _squad.CreateSquad(ent.Comp.Squad);

        var squads = EnsureComp<GridSquadsComponent>(grid).Squads;
        if (squads.TryGetValue(ent.Comp.Squad, out var squad)
            && !TerminatingOrDeleted(squad)
            && TryComp<SquadTeamComponent>(squad, out var team)
            && (!ent.Comp.Leader || team.Leader == null))
            return squad;

        squad = _squad.CreateSquad(ent.Comp.Squad);
        squads[ent.Comp.Squad] = squad;
        return squad;
    }

    private EntityUid GetGlobalSquad(EntProtoId prototype)
    {
        var query = EntityQueryEnumerator<SquadTeamComponent, MetaDataComponent>();
        while (query.MoveNext(out var uid, out _, out var meta))
        {
            if (meta.EntityPrototype?.ID == prototype.Id && !TerminatingOrDeleted(uid))
                return uid;
        }

        return _squad.CreateSquad(prototype);
    }
}
