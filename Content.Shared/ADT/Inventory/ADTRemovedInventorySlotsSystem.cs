using Content.Shared.Inventory;

namespace Content.Shared.ADT.Inventory;

public sealed class ADTRemovedInventorySlotsSystem : EntitySystem
{
    [Dependency] private InventorySystem _inventory = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTRemovedInventorySlotsComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<ADTRemovedInventorySlotsComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<ADTRemovedInventorySlotsComponent, AfterAutoHandleStateEvent>(OnAfterState);
    }

    private void OnStartup(Entity<ADTRemovedInventorySlotsComponent> ent, ref ComponentStartup args)
    {
        _inventory.RefreshInventorySlots(ent.Owner);
    }

    private void OnShutdown(Entity<ADTRemovedInventorySlotsComponent> ent, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(ent))
            return;

        _inventory.RefreshInventorySlots(ent.Owner);
    }

    private void OnAfterState(Entity<ADTRemovedInventorySlotsComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        _inventory.RefreshInventorySlots(ent.Owner);
    }
}
