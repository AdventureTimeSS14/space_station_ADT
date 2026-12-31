using Content.Shared.Body;
using Content.Shared.Humanoid;

namespace Content.Shared.ADT.Body.OrganOrigin;

public sealed class OrganOriginSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<DetachableOrganComponent, OrganGotRemovedEvent>(OnGotRemoved);
    }

    private void OnGotRemoved(Entity<DetachableOrganComponent> ent, ref OrganGotRemovedEvent args)
    {
        if (TerminatingOrDeleted(ent) || !TryComp<HumanoidProfileComponent>(args.Target, out var profile))
            return;

        var origin = EnsureComp<OrganOriginComponent>(ent);
        origin.Species ??= profile.Species;
    }
}
