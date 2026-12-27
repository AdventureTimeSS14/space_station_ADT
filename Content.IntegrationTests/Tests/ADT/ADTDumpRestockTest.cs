using Content.IntegrationTests.Fixtures;
using Content.Server.ADT.Destructible.Thresholds.Behaviors;
using Content.Server.Stack;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Item;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.ADT;

[TestFixture]
[TestOf(typeof(ADTDumpRestock))]
public sealed class ADTDumpRestockTest : GameTest
{
    [TestPrototypes]
    private const string Prototypes = @"
- type: vendingMachineInventory
  id: ADTTestStackInventory
  startingInventory:
    SheetSteel: 4
    SheetGlass: 4
    SheetPlastic: 4

- type: entity
  parent: BaseVendingMachineRestock
  id: ADTTestStackRestock
  components:
  - type: VendingMachineRestock
    canRestock:
    - ADTTestStackInventory
";

    [TestCase("VendingMachineRestockTankDispenser")]
    [TestCase("ADTTestStackRestock")]
    public async Task DestructionDropsTwoToFiveItemsInTotal(string prototype)
    {
        var map = await Pair.CreateTestMap();
        EntityUid box = default;
        await Server.WaitPost(() =>
        {
            box = SSpawnAtPosition(prototype, map.GridCoords);
            var damage = new DamageSpecifier(SProtoMan.Index<DamageTypePrototype>("Blunt"), 100);
            Server.System<DamageableSystem>().ChangeDamage(box, damage);
        });

        await Server.WaitRunTicks(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.Deleted(box), Is.True);

            var stacks = Server.System<StackSystem>();
            var total = 0;
            var query = SEntMan.EntityQueryEnumerator<ItemComponent, TransformComponent>();
            while (query.MoveNext(out var uid, out _, out var transform))
            {
                if (transform.MapID == map.MapId)
                    total += stacks.GetCount(uid);
            }

            Assert.That(total, Is.InRange(2, 5));
        });
    }
}
