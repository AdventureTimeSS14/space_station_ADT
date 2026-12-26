using Robust.Shared.Physics.Events;

namespace Content.Shared.ADT.Dissociative;

public sealed class DissociativeAlterCollisionSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<DissociativeAlterBodyComponent, PreventCollideEvent>(OnPreventCollide);
    }

    private void OnPreventCollide(Entity<DissociativeAlterBodyComponent> ent, ref PreventCollideEvent args)
    {
        if (!args.OtherFixture.Hard)
            args.Cancelled = true;
    }
}
