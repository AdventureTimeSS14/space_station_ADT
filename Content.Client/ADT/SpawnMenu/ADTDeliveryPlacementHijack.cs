using Content.Shared.ADT.SpawnMenu;
using Robust.Client.GameObjects;
using Robust.Client.Placement;
using Robust.Shared.Map;

namespace Content.Client.ADT.SpawnMenu;

public sealed class ADTDeliveryPlacementHijack(Action<EntityCoordinates> deliver) : PlacementHijack
{
    public override bool CanRotate => false;

    public override void StartHijack(PlacementManager manager)
    {
        base.StartHijack(manager);

        var sprites = manager.EntityManager.System<SpriteSystem>();
        manager.CurrentTextures = [sprites.GetPrototypeIcon(ADTSpawnDeliveryPrototypes.Droppod).Default];
    }

    public override bool HijackPlacementRequest(EntityCoordinates coordinates)
    {
        deliver(coordinates);
        return true;
    }
}
