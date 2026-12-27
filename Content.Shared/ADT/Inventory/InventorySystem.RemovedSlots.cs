using System.Linq;
using Content.Shared.ADT.Inventory;

namespace Content.Shared.Inventory;

public partial class InventorySystem
{
    public void RefreshInventorySlots(Entity<InventoryComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return;

        UpdateInventoryTemplate((ent.Owner, ent.Comp));
    }

    private SlotDefinition[] GetAvailableSlots(EntityUid uid, SlotDefinition[] slots)
    {
        if (!TryComp<ADTRemovedInventorySlotsComponent>(uid, out var removed)
            || removed.LifeStage >= ComponentLifeStage.Stopping
            || removed.Slots.Count == 0)
        {
            return slots;
        }

        return slots.Where(s => !removed.Slots.Contains(s.Name)).ToArray();
    }
}
