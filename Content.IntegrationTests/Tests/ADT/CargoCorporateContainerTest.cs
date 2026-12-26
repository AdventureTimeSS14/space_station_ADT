using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.Containers;
using Content.Shared.EntityTable.EntitySelectors;
using Content.Shared.EntityTable.ValueSelector;
using Content.Shared.Storage;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.ADT;

public sealed class CargoCorporateContainerTest : GameTest
{
    [SidedDependency(Side.Server)]
    private readonly IComponentFactory _componentFactory = null!;

    [Test]
    public async Task CorporateCratesAndWeaponCasesKeepTheirContents()
    {
        await Pair.CreateTestMap();
        var coordinates = Pair.TestMap!.GridCoords;

        await Server.WaitAssertion(() =>
        {
            var checkedContainers = 0;
            using (Assert.EnterMultipleScope())
            {
                foreach (var product in SProtoMan.EnumeratePrototypes<CargoProductPrototype>())
                {
                    if (product.Abstract || product.Corporation == null || !IsCatalogueProduct(product))
                        continue;

                    var crate = SSpawnAtPosition(product.Product, coordinates);
                    CheckContents(crate, product.ID, ref checkedContainers);
                    SDeleteNow(crate);
                }

                Assert.That(checkedContainers, Is.GreaterThan(0), "No deterministic corporate cargo containers were checked.");
            }
        });
    }

    private static bool IsCatalogueProduct(CargoProductPrototype product)
    {
        return product.Product.Id.StartsWith("ADTCrate", StringComparison.Ordinal) &&
               (product.RequiredReputationLevel >= 0 ||
                product.ID.StartsWith(product.Corporation!.Value.Id, StringComparison.Ordinal)) ||
               product.ID.Contains("Restock", StringComparison.OrdinalIgnoreCase) ||
               product.ID is "ADTFunJukeBoxPlayer" or "MinimoogInstrument" or "ServiceBureaucracy" or
                   "ServicePersonnel" or "ServiceFaxMachine" or "FunBoxing" or "JanitorialJanitorialTrolley" or
                   "ADTFunSprayPaints" or "HydroponicsTray" or "ADTFunATV" or "HydroponicsTools" or
                   "JanitorialSupplies" or "MaterialPlasteel" or "MaterialGold" or "MaterialSilver" or
                   "MaterialPlasma" or "EmergencyAdvancedKit";
    }

    private void CheckContents(EntityUid uid, string context, ref int checkedContainers)
    {
        var prototype = SEntMan.GetComponent<MetaDataComponent>(uid).EntityPrototype;
        if (prototype == null ||
            !prototype.TryComp<EntityTableContainerFillComponent>(out var fill, _componentFactory))
            return;

        Assert.That(SEntMan.TryGetComponent<ContainerManagerComponent>(uid, out var manager), Is.True, context);
        if (manager == null)
            return;

        foreach (var (containerId, selector) in fill.Containers)
        {
            var expected = new List<string>();
            if (!TryGetContents(selector, expected))
                continue;

            checkedContainers++;
            Assert.That(manager.Containers.TryGetValue(containerId, out var container), Is.True, $"{context}: {containerId}");
            if (container == null)
                continue;

            var actual = container.ContainedEntities
                .Select(child => SEntMan.GetComponent<MetaDataComponent>(child).EntityPrototype?.ID)
                .ToArray();
            Assert.That(actual, Is.EquivalentTo(expected), $"{context}: {prototype.ID}/{containerId} lost cargo during filling.");

            foreach (var child in container.ContainedEntities)
            {
                if (SEntMan.HasComponent<StorageComponent>(child))
                    CheckContents(child, context, ref checkedContainers);
            }
        }
    }

    private static bool TryGetContents(EntityTableSelector selector, List<string> contents)
    {
        if (selector.Prob != 1 || selector.Conditions.Count != 0 ||
            selector.Rolls is not ConstantNumberSelector rolls)
            return false;

        var items = new List<string>();
        switch (selector)
        {
            case EntSelector entity when entity.Amount is ConstantNumberSelector amount:
                for (var i = 0; i < amount.Value; i++)
                    items.Add(entity.Id.Id);
                break;

            case AllSelector all:
                foreach (var child in all.Children)
                {
                    if (!TryGetContents(child, items))
                        return false;
                }
                break;

            default:
                return false;
        }

        for (var i = 0; i < rolls.Value; i++)
            contents.AddRange(items);
        return true;
    }
}
