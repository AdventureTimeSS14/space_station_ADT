using System.Globalization;
using System.Numerics;
using Content.Client.Alerts;
using Content.Shared.ADT.Devil;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Utility;

namespace Content.Client.ADT.Devil;

public sealed partial class DevilCounterAlertSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprites = default!;

    private static readonly ResPath Digits = new("/Textures/ADT/Interface/Devil/digits.rsi");
    private (EntityUid View, long Value, int LayerCount) _souls;

    public override void Initialize()
    {
        SubscribeLocalEvent<ADTDevilResourcesComponent, UpdateAlertSpriteEvent>(OnUpdateAlert);
    }

    private void OnUpdateAlert(Entity<ADTDevilResourcesComponent> ent, ref UpdateAlertSpriteEvent args)
    {
        if (args.Alert.ID == ADTDevilResourcesComponent.SoulsAlert.Id)
            DrawCounter((args.SpriteViewEnt.Owner, args.SpriteViewEnt.Comp), ent.Comp.Souls, ref _souls);
    }

    private void DrawCounter(
        Entity<SpriteComponent?> view,
        long value,
        ref (EntityUid View, long Value, int LayerCount) previous)
    {
        var layerCount = previous.View == view.Owner ? previous.LayerCount : 0;
        if (layerCount != 0 && value == previous.Value)
            return;

        var text = value.ToString(CultureInfo.InvariantCulture);
        var stride = MathF.Min(4, 25f / text.Length);
        var scale = new Vector2(stride / 4f, 1);
        for (var i = 0; i < text.Length; i++)
        {
            var state = text[i].ToString();
            var layer = i + 1; // Layer zero is the frame.
            if (i < layerCount)
                _sprites.LayerSetRsiState(view, layer, state);
            else
                _sprites.AddRsiLayer(view, state, Digits);

            var x = (i - (text.Length - 1) / 2f) * stride;
            _sprites.LayerSetOffset(view, layer, new Vector2(x, -8.5f) / EyeManager.PixelsPerMeter);
            _sprites.LayerSetScale(view, layer, scale);
            _sprites.LayerSetVisible(view, layer, true);
        }

        for (var i = text.Length; i < layerCount; i++)
            _sprites.LayerSetVisible(view, i + 1, false);

        previous = (view.Owner, value, Math.Max(layerCount, text.Length));
    }
}
