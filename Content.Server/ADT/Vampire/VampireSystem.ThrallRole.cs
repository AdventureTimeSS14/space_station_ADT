using Content.Server.Objectives.Systems;
using Content.Server.Roles;
using Content.Shared.ADT.Vampire;
using Content.Shared.ADT.Vampire.Components;
using Content.Shared.Mind;
using Content.Shared.Objectives.Components;

namespace Content.Server.ADT.Vampire;

public sealed partial class VampireSystem
{
    [Dependency] private RoleSystem _role = default!;
    [Dependency] private TargetObjectiveSystem _targetObjective = default!;

    private void InitializeThrallRole()
    {
        SubscribeLocalEvent<VampireComponent, VampireThrallEnslavedEvent>(OnThrallEnslaved);
        SubscribeLocalEvent<VampireThrallObjectiveComponent, ObjectiveAssignedEvent>(OnThrallObjectiveAssigned);
    }

    private void OnThrallEnslaved(Entity<VampireComponent> vampire, ref VampireThrallEnslavedEvent args)
    {
        if (TryComp<ThrallOwnerComponent>(vampire, out var owner)
            && TryComp<ThrallComponent>(args.Thrall, out var thrall)
            && Mind.TryGetMind(args.Thrall, out var mindId, out var mind))
        {
            thrall.Mind = mindId;
            RemoveThrallRole((mindId, mind));
            _role.MindAddRole(mindId, owner.ThrallMindRole, mind, true);
            Mind.TryAddObjective(mindId, mind, owner.ThrallObjective);
        }

        _antag.SendBriefing(args.Thrall, Loc.GetString("thrall-greeting"), Color.Red, vampire.Comp.ConversionSound);
    }

    private void OnThrallObjectiveAssigned(Entity<VampireThrallObjectiveComponent> ent, ref ObjectiveAssignedEvent args)
    {
        if (!TryComp<ThrallComponent>(args.Mind.OwnedEntity, out var thrall)
            || thrall.VampireOwner is not { } vampire
            || !Mind.TryGetMind(vampire, out var vampireMind, out _))
        {
            args.Cancelled = true;
            return;
        }

        _targetObjective.SetTarget(ent, vampireMind);
    }

    protected override void OnThrallFreed(Entity<ThrallComponent> thrall)
    {
        if (thrall.Comp.Mind is not { } mindId || !TryComp<MindComponent>(mindId, out var mind))
            return;

        RemoveThrallRole((mindId, mind));

        if (PlayerManager.TryGetSessionById(mind.UserId, out var session))
            _antag.SendBriefing(session, Loc.GetString("thrall-freed"), Color.LightGreen, null);
    }

    private void RemoveThrallRole(Entity<MindComponent> mind)
    {
        if (_role.MindHasRole<VampireThrallRoleComponent>(mind.Owner))
            _role.MindRemoveRole<VampireThrallRoleComponent>(mind.Owner);

        for (var i = mind.Comp.Objectives.Count - 1; i >= 0; i--)
        {
            if (HasComp<VampireThrallObjectiveComponent>(mind.Comp.Objectives[i]))
                Mind.TryRemoveObjective(mind, mind.Comp, i);
        }
    }
}
