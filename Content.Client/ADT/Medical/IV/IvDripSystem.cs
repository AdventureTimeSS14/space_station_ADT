using Content.Shared.ADT.Medical.IV;
using Robust.Client.GameObjects;

namespace Content.Client.ADT.Medical.IV;

public sealed class IvDripSystem : SharedIvDripSystem
{
    [Dependency] private SpriteSystem _sprite = default!;

    protected override void UpdateIVAppearance(Entity<IVDripComponent> iv)
    {
        if (!TryComp(iv, out SpriteComponent? sprite))
            return;

        var hookedState = iv.Comp.AttachedTo is null
            ? iv.Comp.UnattachedState
            : iv.Comp.AttachedState;
        _sprite.LayerSetRsiState((iv.Owner, sprite), IVDripVisualLayers.Base, hookedState);

        string? reagentState = null;
        for (var i = iv.Comp.ReagentStates.Count - 1; i >= 0; i--)
        {
            var (amount, state) = iv.Comp.ReagentStates[i];
            if (amount <= iv.Comp.FillPercentage)
            {
                reagentState = state;
                break;
            }
        }

        if (reagentState == null)
        {
            _sprite.LayerSetVisible((iv.Owner, sprite), IVDripVisualLayers.Reagent, false);
            return;
        }

        _sprite.LayerSetVisible((iv.Owner, sprite), IVDripVisualLayers.Reagent, true);
        _sprite.LayerSetRsiState((iv.Owner, sprite), IVDripVisualLayers.Reagent, reagentState);
        _sprite.LayerSetColor((iv.Owner, sprite), IVDripVisualLayers.Reagent, iv.Comp.FillColor);
    }

    protected override void UpdatePackAppearance(Entity<BloodPackComponent> pack)
    {
        if (!TryComp(pack, out SpriteComponent? sprite))
            return;

        if (!_sprite.LayerMapTryGet((pack.Owner, sprite), BloodPackVisuals.Label, out _, false))
            return;

        _sprite.LayerSetVisible((pack.Owner, sprite), BloodPackVisuals.Label, pack.Comp.Label != null);

        if (pack.Comp.Label != null)
            _sprite.LayerSetRsiState((pack.Owner, sprite), BloodPackVisuals.Label, pack.Comp.Label);
    }
}
