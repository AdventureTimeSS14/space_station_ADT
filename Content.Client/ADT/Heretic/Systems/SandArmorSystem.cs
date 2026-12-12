using Content.Shared.ADT.Heretic.Components;
using Content.Shared.Clothing.EntitySystems;
using Robust.Client.GameObjects;
using Robust.Client.ResourceManagement;
using Robust.Shared.Serialization.TypeSerializers.Implementations;

namespace Content.Client.ADT.Heretic.Systems;

public sealed class SandArmorSystem : EntitySystem
{
    private const string NewRsi = "ADT/Heretic/HereticRobes/sand_armor.rsi";
    private const string OldRsi = "ADT/Heretic/HereticRobes/sand_armor_old.rsi";

    [Dependency] private readonly IResourceCache _cache = default!;
    [Dependency] private readonly ClothingSystem _clothing = default!;
    [Dependency] private readonly SpriteSystem _sprite = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SandArmorComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<SandArmorComponent, AfterAutoHandleStateEvent>(OnHandleState);
    }

    private void OnStartup(Entity<SandArmorComponent> ent, ref ComponentStartup args)
    {
        UpdateVisuals(ent);
    }

    private void OnHandleState(Entity<SandArmorComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        UpdateVisuals(ent);
    }

    private void UpdateVisuals(Entity<SandArmorComponent> ent)
    {
        var path = ent.Comp.OldForm ? OldRsi : NewRsi;
        if (!_cache.TryGetResource<RSIResource>(SpriteSpecifierSerializer.TextureRoot / path, out var rsi))
            return;

        if (TryComp<SpriteComponent>(ent, out var sprite))
            _sprite.SetBaseRsi((ent.Owner, sprite), rsi.RSI);

        _clothing.SetRsiPath(ent.Owner, path);
    }
}
