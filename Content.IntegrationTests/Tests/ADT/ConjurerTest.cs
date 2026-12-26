using System.Linq;
using Content.IntegrationTests.Pair;
using Content.Server.ADT.Conjurer;
using Content.Shared.ADT.Conjurer;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.ADT;

[TestFixture]
public sealed class ConjurerTest
{
    private static readonly ProtoId<ConjurerFilterPrototype> Safety = "ADTConjurerSafety";

    private static readonly string[] Forbidden =
    {
        "MobHuman",
        "Singularity",
        "Supermatter",
        "NukeDisk",
        "CaptainIDCard",
        "ClothingBackpackDuffelSyndicateFilledMedical",
        "WeaponPistolDebug",
        "SpawnMobMouse",
        "ExGrenade",
        "AdminPDA",
        "ADTERTEngineerVoucher",
        "ADTBriefcaseCentcomm",
        "ADTEmagHandMade",
        "ADTMagazine40mmGrenadeDrumBlast",
        "ArtilleryComputerCircuitboard",
        "ADTMachinePowerTransmissionLaserFlatpack",
        "WeaponRifleLecterXL8",
        "ADTMomsimovCircuitBoard",
        "Telecrystal10",
        "Productunit1",
        "ChameleonProjector",
        "AgentIDCard",
    };

    private static readonly string[] Allowed =
    {
        "Crowbar",
        "ClothingHeadHatCatEars",
        "ClothingUniformJumpsuitChameleon",
        "SpaceCash30000",
        "SpaceCash1000",
        "SheetPlasteel",
        "SpaceCash1000000",
        "IngotGold",
    };

    [Test]
    public async Task CatalogRespectsSafetyTest()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();

        var protoMan = server.ResolveDependency<IPrototypeManager>();
        var conjurer = server.System<ConjurerSystem>();
        Entity<ConjurerComponent> ent = default;

        await server.WaitPost(() =>
        {
            var user = server.EntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            var comp = server.EntMan.AddComponent<ConjurerComponent>(user);
            comp.Filters.Add("ADTConjurerItems");
            ent = (user, comp);
        });

        var catalog = await WaitForCatalog(pair, conjurer, ent);

        await server.WaitAssertion(() =>
        {
            var safety = protoMan.Index(Safety).Filter;

            foreach (var id in Allowed)
            {
                Assert.That(catalog.Items.ContainsKey(id), Is.True, $"{id} must be in the conjurer catalog");
            }

            foreach (var id in Forbidden)
            {
                Assert.That(protoMan.HasIndex<EntityPrototype>(id), Is.True, $"Test prototype {id} does not exist");
                Assert.That(catalog.Items.ContainsKey(id), Is.False, $"{id} must not be in the conjurer catalog");
            }

            Assert.That(catalog.Items["SpaceCash30000"].Groups, Does.Contain(0));
            Assert.That(catalog.Items["ClothingHeadHatCatEars"].Groups, Does.Contain(0));
            Assert.That(catalog.Items["SpaceCash1000000"].Groups, Does.Contain(0));
            Assert.That(catalog.Items["IngotGold"].Groups, Is.Empty);
            Assert.That(catalog.Items["Crowbar"].Groups, Is.Empty);

            foreach (var id in catalog.Items.Keys)
            {
                var proto = protoMan.Index<EntityPrototype>(id);
                Assert.That(proto.Abstract || proto.HideSpawnMenu, Is.False, $"{id} is hidden or abstract");
                Assert.That(proto.Components.ContainsKey("Item"), Is.True, $"{id} is not an item");

                var bad = safety.ForbiddenComponents.FirstOrDefault(proto.Components.ContainsKey);
                Assert.That(bad, Is.Null, $"{id} has forbidden component {bad}");
            }
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ConjureValidationTest()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();

        var conjurer = server.System<ConjurerSystem>();
        Entity<ConjurerComponent> ent = default;

        await server.WaitPost(() =>
        {
            var user = server.EntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            var comp = server.EntMan.AddComponent<ConjurerComponent>(user);
            comp.Filters.Add("ADTConjurerItems");
            comp.MaxPerPrototype = 1;
            ent = (user, comp);
        });

        await WaitForCatalog(pair, conjurer, ent);

        await server.WaitAssertion(() =>
        {
            var comp = ent.Comp;

            Assert.That(conjurer.TryConjure(ent, "Singularity", ConjurerSpawnMode.Nearby, out _), Is.False);
            Assert.That(comp.Spawned, Is.Empty);

            comp.NextSpawn = TimeSpan.Zero;
            Assert.That(conjurer.TryConjure(ent, "Crowbar", ConjurerSpawnMode.Hand, out var reason), Is.True, reason);
            Assert.That(comp.Spawned, Has.Count.EqualTo(1));
            Assert.That(server.EntMan.HasComponent<ConjuredComponent>(comp.Spawned[0]), Is.True);

            Assert.That(conjurer.TryConjure(ent, "Crowbar", ConjurerSpawnMode.Nearby, out reason), Is.False);
            Assert.That(reason, Is.EqualTo("conjurer-fail-cooldown"));

            comp.NextSpawn = TimeSpan.Zero;
            Assert.That(conjurer.TryConjure(ent, "Crowbar", ConjurerSpawnMode.Nearby, out reason), Is.False);
            Assert.That(reason, Is.EqualTo("conjurer-fail-prototype"));

            comp.NextSpawn = TimeSpan.Zero;
            Assert.That(conjurer.TryConjure(ent, "SpaceCash30000", ConjurerSpawnMode.Hand, out reason), Is.True, reason);

            comp.NextSpawn = TimeSpan.Zero;
            Assert.That(conjurer.TryConjure(ent, "SpaceCash1000", ConjurerSpawnMode.Hand, out reason), Is.False);
            Assert.That(reason, Is.EqualTo("conjurer-fail-group-cooldown"));

            comp.NextSpawn = TimeSpan.Zero;
            comp.GroupProgress["valuables"].NextSpawn = TimeSpan.Zero;
            Assert.That(conjurer.TryConjure(ent, "ClothingHeadHatCatEars", ConjurerSpawnMode.Hand, out reason), Is.False);
            Assert.That(reason, Is.EqualTo("conjurer-fail-group-alive"));

            server.EntMan.RemoveComponent<ConjurerComponent>(ent);
        });

        await pair.RunTicksSync(5);
        await pair.CleanReturnAsync();
    }

    private static async Task<ConjurerCatalog> WaitForCatalog(TestPair pair, ConjurerSystem conjurer, Entity<ConjurerComponent> ent)
    {
        ConjurerCatalog catalog = null!;
        var ready = false;

        for (var i = 0; i < 1200 && !ready; i++)
        {
            await pair.RunTicksSync(1);
            await pair.Server.WaitPost(() => ready = conjurer.TryGetCatalog(ent, out catalog!));

            if (!ready)
                await Task.Delay(50);
        }

        Assert.That(ready, Is.True, "Conjurer catalog was not built in time");
        Assert.That(catalog.Items, Is.Not.Empty);
        return catalog;
    }
}
