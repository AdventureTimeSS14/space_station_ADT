using Content.Shared.ADT.Heretic.Components;
using Content.Shared.ADT.Heretic.Systems;
using Content.Shared.Clothing.Components;
using Content.Shared.Clothing.EntitySystems;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Shared.Serialization.TypeSerializers.Implementations;

namespace Content.Client.ADT.Heretic;

public sealed class SandSystem : SharedSandSystem
{
    [Dependency] private readonly IOverlayManager _overlay = default!;
    [Dependency] private readonly IResourceCache _cache = default!;
    [Dependency] private readonly ClothingSystem _clothing = default!;
    [Dependency] private readonly SpriteSystem _sprite = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SandArmorComponent, ComponentStartup>(OnArmorStartup);
        SubscribeLocalEvent<SandArmorComponent, AfterAutoHandleStateEvent>(OnArmorState);

        _overlay.AddOverlay(new SandRecallOverlay());
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _overlay.RemoveOverlay<SandRecallOverlay>();
    }

    private void OnArmorStartup(Entity<SandArmorComponent> ent, ref ComponentStartup args)
    {
        UpdateArmorVisuals(ent);
    }

    private void OnArmorState(Entity<SandArmorComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        UpdateArmorVisuals(ent);
    }

    private void UpdateArmorVisuals(Entity<SandArmorComponent> ent)
    {
        SetRsi(ent, ent.Comp.OldForm ? ent.Comp.OldRsi : ent.Comp.Rsi);

        if (TryComp<ToggleableClothingComponent>(ent, out var toggle) &&
            (toggle.ClothingUid ?? toggle.Container?.ContainedEntity) is { } hood)
        {
            SetRsi(hood, ent.Comp.OldForm ? ent.Comp.OldHoodRsi : ent.Comp.HoodRsi);
        }
    }

    private void SetRsi(EntityUid uid, string path)
    {
        if (!_cache.TryGetResource<RSIResource>(SpriteSpecifierSerializer.TextureRoot / path, out var rsi))
            return;

        if (TryComp<SpriteComponent>(uid, out var sprite))
            _sprite.SetBaseRsi((uid, sprite), rsi.RSI);

        _clothing.SetRsiPath(uid, path);
    }
}
