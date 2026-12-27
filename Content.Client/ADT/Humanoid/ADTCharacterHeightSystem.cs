using System.Numerics;
using Content.Shared.ADT.Humanoid;
using Content.Shared.Sprite;
using Robust.Client.GameObjects;

namespace Content.Client.ADT.Humanoid;

public sealed class ADTCharacterHeightSystem : SharedADTCharacterHeightSystem
{
    [Dependency] private AppearanceSystem _appearance = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTCharacterHeightComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<ADTCharacterHeightComponent, AfterAutoHandleStateEvent>(OnHandleState);
        SubscribeLocalEvent<ADTCharacterHeightComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnStartup(Entity<ADTCharacterHeightComponent> ent, ref ComponentStartup args)
    {
        UpdateVisuals(ent);
    }

    private void OnHandleState(Entity<ADTCharacterHeightComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        UpdateVisuals(ent);
    }

    private void OnShutdown(Entity<ADTCharacterHeightComponent> ent, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(ent) || !TryComp<SpriteComponent>(ent, out var sprite))
            return;

        _sprite.SetScale((ent.Owner, sprite), GetUnscaled(ent, sprite));
    }

    protected override void UpdateVisuals(Entity<ADTCharacterHeightComponent> ent)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        _sprite.SetScale((ent.Owner, sprite), GetUnscaled(ent, sprite) * ent.Comp.Height);
    }

    public Vector2? GetBaseScale(EntityUid uid)
    {
        if (!TryComp<ADTCharacterHeightComponent>(uid, out var comp))
            return null;

        return comp.BaseScale;
    }

    private Vector2 GetUnscaled(Entity<ADTCharacterHeightComponent> ent, SpriteComponent sprite)
    {
        if (ent.Comp.BaseScale == null)
        {
            Vector2? original = null;
            if (TryComp<ScaleVisualsComponent>(ent, out var scaleVisuals))
                original = scaleVisuals.OriginalScale;

            ent.Comp.BaseScale = original ?? sprite.Scale;
        }

        if (_appearance.TryGetData<Vector2>(ent.Owner, ScaleVisuals.Scale, out var visualScale))
            return visualScale;

        return ent.Comp.BaseScale.Value;
    }
}
