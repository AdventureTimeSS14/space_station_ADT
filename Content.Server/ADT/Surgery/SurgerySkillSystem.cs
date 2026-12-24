using Content.Shared.ADT.Surgery.Components;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Roles;

namespace Content.Server.ADT.Surgery;

public sealed partial class SurgerySkillSystem : EntitySystem
{
    [Dependency] private SharedRoleSystem _role = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RoleAddedEvent>(OnRoleAdded);
        SubscribeLocalEvent<MindComponent, MindGotAddedEvent>(OnMindAdded);
    }

    private void OnRoleAdded(RoleAddedEvent args)
    {
        if (args.Mind.OwnedEntity is { } body && _role.MindIsAntagonist(args.MindId))
            EnsureComp<SurgerySkillComponent>(body);
    }

    private void OnMindAdded(Entity<MindComponent> ent, ref MindGotAddedEvent args)
    {
        if (_role.MindIsAntagonist(ent.Owner))
            EnsureComp<SurgerySkillComponent>(args.Container);
    }
}
