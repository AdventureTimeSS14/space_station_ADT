using Content.Shared.Buckle.Components;

namespace Content.Shared.ADT.Carousel;

public sealed partial class ADTCarouselSeatSystem : EntitySystem
{
    [Dependency] private SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTCarouselSeatComponent, UnstrappedEvent>(OnUnstrapped);
    }

    private void OnUnstrapped(Entity<ADTCarouselSeatComponent> ent, ref UnstrappedEvent args)
    {
        _transform.AttachToGridOrMap(args.Buckle.Owner);
    }
}
