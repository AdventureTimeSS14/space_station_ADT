using System.Numerics;
using Content.Client.ADT.Humanoid;
using Content.Shared.Sprite;
using Robust.Client.GameObjects;

namespace Content.Client.Sprite;

public sealed partial class ScaleVisualsSystem : SharedScaleVisualsSystem
{
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private ADTCharacterHeightSystem _characterHeight = default!; // ADT-Tweak

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ScaleVisualsComponent, AppearanceChangeEvent>(OnChangeData);
    }

    private void OnChangeData(Entity<ScaleVisualsComponent> ent, ref AppearanceChangeEvent args)
    {
        if (!args.AppearanceData.TryGetValue(ScaleVisuals.Scale, out var scale) ||
            args.Sprite == null) return;

        // save the original scale
        // ADT-Tweak-Start
        ent.Comp.OriginalScale ??= _characterHeight.GetBaseScale(ent.Owner) ?? args.Sprite.Scale;

        var vecScale = (Vector2)scale * _characterHeight.GetHeight(ent.Owner);
        // ADT-Tweak-End
        _sprite.SetScale((ent.Owner, args.Sprite), vecScale);
    }

    // revert to the original scale
    protected override void ResetScale(Entity<ScaleVisualsComponent> ent)
    {
        base.ResetScale(ent);

        if (ent.Comp.OriginalScale != null)
            _sprite.SetScale(ent.Owner, ent.Comp.OriginalScale.Value * _characterHeight.GetHeight(ent.Owner)); // ADT-Tweak
    }
}
