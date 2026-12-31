using Content.Shared.ADT.Underfloor;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;

namespace Content.Client.ADT.Underfloor;

public sealed class ADTUnderfloorVisualSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlay = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTUnderfloorComponent, AfterAutoHandleStateEvent>(OnHandleState);

        _overlay.AddOverlay(new ADTUnderfloorOverlay(EntityManager));
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _overlay.RemoveOverlay<ADTUnderfloorOverlay>();
    }

    private void OnHandleState(Entity<ADTUnderfloorComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (ent.Comp.Hidden == ent.Comp.Below || !TryComp<SpriteComponent>(ent, out var sprite))
            return;

        ent.Comp.Hidden = ent.Comp.Below;
        _sprite.SetVisible((ent.Owner, sprite), !ent.Comp.Below);
    }
}
