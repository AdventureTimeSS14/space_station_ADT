using Content.Shared.ADT.Surgery.Components;
using Robust.Client.GameObjects;

namespace Content.Client.ADT.Surgery;

public sealed partial class ADTOperatingTableVisualizerSystem : VisualizerSystem<ADTOperatingTableInternalsComponent>
{
    protected override void OnAppearanceChange(EntityUid uid, ADTOperatingTableInternalsComponent component, ref AppearanceChangeEvent args)
    {
        if (args.Sprite == null ||
            !SpriteSystem.LayerMapTryGet((uid, args.Sprite), ADTOperatingTableVisuals.Tank, out var layer, false))
            return;

        if (!AppearanceSystem.TryGetData<string>(uid, ADTOperatingTableVisuals.Tank, out var state, args.Component)
            || string.IsNullOrEmpty(state))
        {
            SpriteSystem.LayerSetVisible((uid, args.Sprite), layer, false);
            return;
        }

        SpriteSystem.LayerSetRsiState((uid, args.Sprite), layer, state);
        SpriteSystem.LayerSetVisible((uid, args.Sprite), layer, true);
    }
}
