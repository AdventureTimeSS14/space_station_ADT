using Content.Shared.ADT.FlamingDrinks;
using Robust.Client.GameObjects;

namespace Content.Client.ADT.FlamingDrinks;

public sealed class ADTFlamingDrinkSystem : SharedADTFlamingDrinkSystem
{
    [Dependency] private SpriteSystem _sprite = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTFlamingDrinkComponent, AfterAutoHandleStateEvent>(OnAfterState);
    }

    private void OnAfterState(Entity<ADTFlamingDrinkComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        UpdateFlame(ent);
    }

    protected override void UpdateFlame(Entity<ADTFlamingDrinkComponent> ent)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        Entity<SpriteComponent?> target = (ent.Owner, sprite);

        if (!_sprite.LayerMapTryGet(target, ADTFlamingDrinkLayers.Flame, out var layer, false))
        {
            if (!ent.Comp.Lit)
                return;

            layer = _sprite.LayerMapReserve(target, ADTFlamingDrinkLayers.Flame);
            _sprite.LayerSetSprite(target, layer, ent.Comp.Flame);
            _sprite.LayerSetOffset(target, layer, ent.Comp.FlameOffset);
            sprite.LayerSetShader(layer, "unshaded");
        }

        _sprite.LayerSetVisible(target, layer, ent.Comp.Lit);
    }
}
