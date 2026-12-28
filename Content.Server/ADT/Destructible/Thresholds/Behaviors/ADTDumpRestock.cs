using System.Linq;
using Content.Server.Destructible;
using Content.Server.Destructible.Thresholds.Behaviors;
using Content.Shared.ADT.VendingMachines;
using Content.Shared.Destructible.Thresholds;
using Content.Shared.Stacks;
using Content.Shared.VendingMachines.Components;
using Robust.Shared.Random;

namespace Content.Server.ADT.Destructible.Thresholds.Behaviors;

[Serializable, DataDefinition]
public sealed partial class ADTDumpRestock : IThresholdBehavior
{
    [DataField]
    public MinMax Count = new(2, 5);

    [DataField]
    public float Offset = 0.5f;

    public void Execute(EntityUid owner, DestructibleSystem system, EntityUid? cause = null)
    {
        var entities = system.EntityManager;
        if (!entities.TryGetComponent<VendingMachineRestockComponent>(owner, out var restock) ||
            restock.CanRestock.Count == 0 ||
            !entities.TryGetComponent<TransformComponent>(owner, out var transform))
            return;

        var random = system.Random;
        if (!system.PrototypeManager.TryIndex(random.Pick(restock.CanRestock), out var inventory))
            return;

        var items = VendingMachineInventoryData.Flatten(inventory.StartingInventory)
            .Where(item => item.Amount > 0)
            .Select(item => item.Id)
            .ToList();
        if (items.Count == 0)
            return;

        var count = Count.Next(random);
        for (var i = 0; i < count; i++)
        {
            var coordinates = transform.Coordinates.Offset(random.NextVector2(-Offset, Offset));
            var spawned = entities.SpawnAttachedTo(random.Pick(items), coordinates, rotation: random.NextAngle());
            if (entities.TryGetComponent<StackComponent>(spawned, out var stack))
                system.StackSystem.SetCount((spawned, stack), 1);
        }
    }
}
