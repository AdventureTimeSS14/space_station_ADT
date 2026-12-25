using Content.Shared.ADT.Droppods.Components;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Spawners;

namespace Content.Shared.ADT.Droppods.EntitySystems;

public sealed partial class DroppodSystem : EntitySystem
{
    private static readonly EntProtoId<DroppodComponent> DefaultDroppod = "ADTDroppodDropping";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<DroppodComponent, TimedDespawnEvent>(OnDespawn);
    }

    private void OnDespawn(Entity<DroppodComponent> ent, ref TimedDespawnEvent args)
    {
        var coordinates = Transform(ent).Coordinates;
        foreach (var prototype in ent.Comp.Prototypes)
            SpawnAttachedTo(prototype, coordinates);
    }

    public void CreateDroppod(EntityCoordinates coords, IEnumerable<EntProtoId> spawns,
        EntProtoId<DroppodComponent>? prototype = null)
    {
        var pod = SpawnAttachedTo(prototype ?? DefaultDroppod, coords);
        Comp<DroppodComponent>(pod).Prototypes.AddRange(spawns);
    }
}
