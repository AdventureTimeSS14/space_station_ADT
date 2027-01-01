using System.Linq;
using Content.Shared.ADT.Heretic.Components.Moon;
using Content.Shared.Clothing;
using Robust.Client.GameObjects;

namespace Content.Client.ADT.Heretic.SpriteOverlay;

public sealed class MoonInsanityOverlaySystem : SpriteOverlaySystem<MoonInsanityOverlayComponent>
{
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<EquipmentVisualsUpdatedEvent>(OnEquipmentVisualsUpdated);
    }

    private void OnEquipmentVisualsUpdated(EquipmentVisualsUpdatedEvent ev)
    {
        if (TryComp<MoonInsanityOverlayComponent>(ev.Equipee, out var comp))
            AddOverlay(ev.Equipee, comp);
    }

    protected override int? GetLayerIndex(Entity<SpriteComponent> ent, MoonInsanityOverlayComponent comp)
    {
        var count = ent.Comp.AllLayers.Count();
        if (count == 0)
            return null;

        return Sprite.LayerMapTryGet(ent.AsNullable(), comp.Key, out _, false)
            ? count - 1
            : null;
    }
}