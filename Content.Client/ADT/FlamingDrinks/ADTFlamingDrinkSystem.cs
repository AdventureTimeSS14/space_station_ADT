using System.Numerics;
using Content.Client.Chemistry.Visualizers;
using Content.Shared.ADT.FlamingDrinks;
using Content.Shared.Chemistry;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Serialization.TypeSerializers.Implementations;
using Robust.Shared.Utility;

namespace Content.Client.ADT.FlamingDrinks;

public sealed class ADTFlamingDrinkSystem : SharedADTFlamingDrinkSystem
{
    [Dependency] private SpriteSystem _sprite = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTFlamingDrinkComponent, AfterAutoHandleStateEvent>(OnAfterState);
        SubscribeLocalEvent<ADTFlamingDrinkComponent, AppearanceChangeEvent>(OnAppearanceChange, after: [typeof(SolutionContainerVisualsSystem)]);
    }

    private void OnAfterState(Entity<ADTFlamingDrinkComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        UpdateFlame(ent);
    }

    private void OnAppearanceChange(Entity<ADTFlamingDrinkComponent> ent, ref AppearanceChangeEvent args)
    {
        if (ent.Comp.Lit)
            UpdateFlame(ent);
    }

    protected override void UpdateFlame(Entity<ADTFlamingDrinkComponent> ent)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        Entity<SpriteComponent?> target = (ent.Owner, sprite);

        if (!ent.Comp.Lit)
        {
            if (_sprite.LayerMapTryGet(target, ADTFlamingDrinkLayers.Flame, out var oldLayer, false))
                _sprite.LayerSetVisible(target, oldLayer, false);

            return;
        }

        if (!ProtoMan.Resolve(ent.Comp.Visuals, out var visuals))
            return;

        var fit = FindFit(target, visuals);
        var offset = fit?.Offset ?? Vector2i.Zero;
        var layer = _sprite.LayerMapReserve(target, ADTFlamingDrinkLayers.Flame);

        _sprite.LayerSetSprite(target, layer, new SpriteSpecifier.Rsi(visuals.Sprite, fit?.State ?? visuals.DefaultState));
        _sprite.LayerSetOffset(target, layer, new Vector2(offset.X, offset.Y) / EyeManager.PixelsPerMeter);
        _sprite.LayerSetVisible(target, layer, true);
        sprite.LayerSetShader(layer, "unshaded");
    }

    private ADTFlamingDrinkFit? FindFit(Entity<SpriteComponent?> target, ADTFlamingDrinkVisualsPrototype visuals)
    {
        if (!_sprite.LayerMapTryGet(target, SolutionContainerLayers.Base, out var layer, false))
            return null;

        if (_sprite.LayerGetEffectiveRsi(target, layer) is not { } glass)
            return null;

        foreach (var fit in visuals.Fits)
        {
            foreach (var path in fit.Glasses)
            {
                if (SpriteSpecifierSerializer.TextureRoot / path == glass.Path)
                    return fit;
            }
        }

        return null;
    }
}
