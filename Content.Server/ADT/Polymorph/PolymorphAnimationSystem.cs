using Content.Shared.ADT.Polymorph;
using Content.Shared.Polymorph;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Polymorph;

public sealed partial class PolymorphAnimationSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PolymorphAnimationComponent, PolymorphedEvent>(OnPolymorphed);
    }

    private void OnPolymorphed(Entity<PolymorphAnimationComponent> ent, ref PolymorphedEvent args)
    {
        if (!TryComp<PolymorphAnimationComponent>(args.NewEntity, out var animation))
            return;

        animation.StartTime = _timing.CurTime;
        Dirty(args.NewEntity, animation);
    }
}
