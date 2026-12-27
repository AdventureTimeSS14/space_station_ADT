using Content.Client.Silicons.Borgs;
using Content.Shared.ADT.Silicons.Borgs;
using Content.Shared.ADT.Silicons.Borgs.Components;
using Content.Shared.Silicons.Borgs.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations;
using Robust.Shared.Utility;

namespace Content.Client.ADT.Silicons.Borgs;

public sealed partial class BorgSwitchableSubtypeSystem : SharedBorgSwitchableSubtypeSystem
{
    [Dependency] private IResourceCache _resourceCache = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private AppearanceSystem _appearance = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private BorgSystem _borgSystem = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BorgSwitchableSubtypeComponent, ComponentStartup>(OnComponentStartup);
        SubscribeLocalEvent<BorgSwitchableSubtypeComponent, AfterAutoHandleStateEvent>(AfterStateHandler);
    }

    private void OnComponentStartup(Entity<BorgSwitchableSubtypeComponent> ent, ref ComponentStartup args)
    {
        UpdateVisuals(ent);
    }

    private void AfterStateHandler(Entity<BorgSwitchableSubtypeComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        UpdateVisuals(ent);

        if (ent.Comp.BorgSubtype == null)
            ResetToBaseVisuals(ent);
    }

    private void ResetToBaseVisuals(Entity<BorgSwitchableSubtypeComponent> ent)
    {
        if (!TryComp(ent, out SpriteComponent? sprite)
            || !_resourceCache.TryGetResource<RSIResource>(SpriteSpecifierSerializer.TextureRoot / BorgChassisBaseVisuals.Rsi, out var resource))
            return;

        ApplyVisuals(
            ent,
            sprite,
            resource.RSI,
            BorgChassisBaseVisuals.BodyState,
            BorgChassisBaseVisuals.HasMindState,
            BorgChassisBaseVisuals.NoMindState,
            BorgChassisBaseVisuals.ToggleLightState);
    }

    protected override void SetAppearanceFromSubtype(Entity<BorgSwitchableSubtypeComponent> ent, ProtoId<BorgSubtypePrototype> subtype)
    {
        if (!_prototypeManager.TryIndex(subtype, out var subtypePrototype)
            || !_prototypeManager.TryIndex(subtypePrototype.ParentBorgType, out var borgType)
            || !TryComp(ent, out SpriteComponent? sprite))
            return;

        var rsiPath = SpriteSpecifierSerializer.TextureRoot / subtypePrototype.Sprite;

        if (_resourceCache.TryGetResource<RSIResource>(rsiPath, out var resource))
        {
            subtypePrototype.SpriteBodyState = borgType.SpriteBodyState;
            subtypePrototype.SpriteToggleLightState = borgType.SpriteToggleLightState;
            subtypePrototype.SpriteHasMindState = borgType.SpriteHasMindState;
            subtypePrototype.SpriteNoMindState = borgType.SpriteNoMindState;

            ApplyVisuals(
                ent,
                sprite,
                resource.RSI,
                subtypePrototype.SpriteBodyState,
                subtypePrototype.SpriteHasMindState,
                subtypePrototype.SpriteNoMindState,
                subtypePrototype.SpriteToggleLightState);
        }
    }

    private void ApplyVisuals(
        Entity<BorgSwitchableSubtypeComponent> ent,
        SpriteComponent sprite,
        RSI rsi,
        string bodyState,
        string hasMindState,
        string noMindState,
        string toggleLightState)
    {
        if (!_appearance.TryGetData<bool>(ent, BorgVisuals.HasPlayer, out var hasPlayer))
            hasPlayer = false;

        _sprite.LayerSetRsi((ent, sprite), BorgVisualLayers.Body.GetHashCode(), rsi, bodyState);
        _sprite.LayerSetRsi((ent, sprite), BorgVisualLayers.Light.GetHashCode(), rsi, hasPlayer ? hasMindState : noMindState);
        _sprite.LayerSetRsi((ent, sprite), BorgVisualLayers.LightStatus.GetHashCode(), rsi, toggleLightState);

        if (!TryComp(ent, out BorgChassisComponent? chassis))
            return;

        _borgSystem.SetMindStates((ent.Owner, chassis), hasMindState, noMindState);

        if (TryComp(ent, out AppearanceComponent? appearance))
            _appearance.QueueUpdate(ent, appearance);
    }
}
