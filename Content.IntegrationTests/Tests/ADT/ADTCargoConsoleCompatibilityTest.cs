using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server.Construction.Components;
using Content.Shared.ADT.Cargo.Components;
using Content.Shared.Cargo;
using Content.Shared.Cargo.Components;
using Content.Shared.CCVar;
using Content.Shared.Construction.Components;
using Content.Shared.Wires;
using Robust.Shared.ContentPack;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests.ADT;

[TestFixture]
public sealed class ADTCargoConsoleCompatibilityTest : GameTest
{
    private static readonly (string Console, string Board)[] Variants =
    [
        ("ComputerCargoOrders", "CargoRequestComputerCircuitboard"),
        ("ComputerCargoOrdersEngineering", "CargoRequestEngineeringComputerCircuitboard"),
        ("ComputerCargoOrdersMedical", "CargoRequestMedicalComputerCircuitboard"),
        ("ComputerCargoOrdersScience", "CargoRequestScienceComputerCircuitboard"),
        ("ComputerCargoOrdersSecurity", "CargoRequestSecurityComputerCircuitboard"),
        ("ComputerCargoOrdersService", "CargoRequestServiceComputerCircuitboard"),
        ("ComputerCargoBounty", "CargoBountyComputerCircuitboard"),
    ];

    [Test]
    public async Task ConsoleVariantsKeepTheirOwnUiAndBoardRoundTrips()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var ui = SEntMan.System<SharedUserInterfaceSystem>();
            foreach (var (consoleId, boardId) in Variants)
            {
                var vanilla = SSpawnAtPosition(consoleId, Pair.TestMap!.GridCoords);
                var adt = SSpawnAtPosition("ADT" + consoleId, Pair.TestMap.GridCoords);
                var bounty = consoleId == "ComputerCargoBounty";
                var vanillaKey = bounty ? CargoConsoleUiKey.Bounty : CargoConsoleUiKey.Orders;
                System.Enum adtKey = bounty ? ADTCargoBountyConsoleUiKey.Key : ADTCargoOrderConsoleUiKey.Key;
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(ui.HasUi(vanilla, vanillaKey), Is.True, consoleId);
                    Assert.That(ui.HasUi(vanilla, ADTCargoOrderConsoleUiKey.Key), Is.False, consoleId);
                    Assert.That(ui.HasUi(vanilla, ADTCargoBountyConsoleUiKey.Key), Is.False, consoleId);
                    Assert.That(ui.HasUi(adt, adtKey), Is.True, consoleId);
                    Assert.That(ui.HasUi(adt, WiresUiKey.Key), Is.True, consoleId);
                    Assert.That(ui.HasUi(adt, CargoConsoleUiKey.Orders), Is.False, consoleId);
                    Assert.That(ui.HasUi(adt, CargoConsoleUiKey.Bounty), Is.False, consoleId);
                    Assert.That(SEntMan.HasComponent<ADTCargoOrderConsoleComponent>(vanilla), Is.False, consoleId);
                    Assert.That(SEntMan.HasComponent<ADTCargoBountyConsoleComponent>(vanilla), Is.False, consoleId);
                    Assert.That(SEntMan.HasComponent<ADTCargoOrderConsoleComponent>(adt), Is.EqualTo(!bounty), consoleId);
                    Assert.That(SEntMan.HasComponent<ADTCargoBountyConsoleComponent>(adt), Is.EqualTo(bounty), consoleId);
                    Assert.That(SEntMan.HasComponent<CargoBountyConsoleComponent>(adt), Is.False, consoleId);
                    Assert.That(SEntMan.GetComponent<ComputerComponent>(adt).BoardPrototype?.Id,
                        Is.EqualTo("ADT" + boardId), consoleId);
                }

                foreach (var id in new[] { boardId, "ADT" + boardId })
                {
                    var board = SProtoMan.Index<EntityPrototype>(id);
                    Assert.That(board.TryComp<ComputerBoardComponent>(out var component, SEntMan.ComponentFactory), Is.True, id);
                    Assert.That(component!.Prototype?.Id, Is.EqualTo("ADT" + consoleId), id);
                }

                if (!bounty)
                {
                    var vanillaOrder = SEntMan.GetComponent<CargoOrderConsoleComponent>(vanilla);
                    var adtOrder = SEntMan.GetComponent<CargoOrderConsoleComponent>(adt);
                    Assert.That(adtOrder.Account, Is.EqualTo(vanillaOrder.Account), consoleId);
                    Assert.That(adtOrder.Mode, Is.EqualTo(vanillaOrder.Mode), consoleId);
                    if (consoleId != "ComputerCargoOrders")
                    {
                        var flatpack = SProtoMan.Index<EntityPrototype>("ADT" + consoleId + "Flatpack");
                        Assert.That(flatpack.TryComp<FlatpackComponent>(out var component, SEntMan.ComponentFactory), Is.True, consoleId);
                        Assert.That(component!.Entity?.Id, Is.EqualTo("ADT" + consoleId), consoleId);
                    }
                }
            }
        });
    }

    [Test]
    [EnsureCVar(Side.Server, typeof(CCVars), nameof(CCVars.GridFill), false)]
    public async Task LegacyMapConsolesAndLooseBoardsLoadAsAdtVariants()
    {
        var path = new ResPath("/Maps/Test/ADTCargoConsoleMigration.yml");
        var maps = SEntMan.System<SharedMapSystem>();
        var loader = SEntMan.System<MapLoaderSystem>();
        var resources = Server.ResolveDependency<IResourceManager>();
        MapId loadedMap = default;

        await Server.WaitAssertion(() =>
        {
            resources.UserData.CreateDir(path.Directory);
            maps.CreateMap(out var mapId);
            var grid = maps.CreateGridEntity(mapId);
            for (var i = 0; i < Variants.Length; i++)
            {
                maps.SetTile(grid, new Vector2i(i, 0), new Tile(typeId: 1, flags: 1, variant: 255));
                maps.SetTile(grid, new Vector2i(i, 1), new Tile(typeId: 1, flags: 1, variant: 255));
                SEntMan.SpawnEntity(Variants[i].Console, new EntityCoordinates(grid.Owner, new Vector2(i + 0.5f, 0.5f)));
                SEntMan.SpawnEntity(Variants[i].Board, new EntityCoordinates(grid.Owner, new Vector2(i + 0.5f, 1.5f)));
            }

            Assert.That(loader.TrySaveMap(mapId, path), Is.True);
            maps.DeleteMap(mapId);
        });
        await Server.WaitIdleAsync();
        await Server.WaitAssertion(() =>
        {
            Assert.That(loader.TryLoadMap(path, out var map, out _), Is.True);
            loadedMap = map!.Value.Comp.MapId;
        });
        await Server.WaitIdleAsync();
        await Server.WaitAssertion(() =>
        {
            var loaded = new Dictionary<string, List<EntityUid>>();
            var query = SEntMan.EntityQueryEnumerator<MetaDataComponent, TransformComponent>();
            while (query.MoveNext(out var uid, out var metadata, out var transform))
            {
                if (transform.MapID != loadedMap || metadata.EntityPrototype == null)
                    continue;
                var id = metadata.EntityPrototype.ID;
                if (!loaded.TryGetValue(id, out var entities))
                    loaded[id] = entities = new List<EntityUid>();
                entities.Add(uid);
            }

            var ui = SEntMan.System<SharedUserInterfaceSystem>();
            foreach (var (consoleId, boardId) in Variants)
            {
                Assert.That(loaded.ContainsKey(consoleId), Is.False, consoleId);
                Assert.That(loaded.ContainsKey(boardId), Is.False, boardId);
                Assert.That(loaded.TryGetValue("ADT" + consoleId, out var consoles), Is.True, consoleId);
                Assert.That(loaded.ContainsKey("ADT" + boardId), Is.True, boardId);
                var console = consoles!.Single();
                Assert.That(ui.HasUi(console, CargoConsoleUiKey.Orders), Is.False, consoleId);
                Assert.That(ui.HasUi(console, CargoConsoleUiKey.Bounty), Is.False, consoleId);
                Assert.That(ui.HasUi(console, WiresUiKey.Key), Is.True, consoleId);
                Assert.That(SEntMan.GetComponent<ComputerComponent>(console).BoardPrototype?.Id,
                    Is.EqualTo("ADT" + boardId), consoleId);
            }
            maps.DeleteMap(loadedMap);
        });
    }
}
