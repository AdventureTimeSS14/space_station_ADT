using System.Linq;
using System.Numerics;
using Content.Client.ADT.Physics;
using Content.IntegrationTests.Pair;
using Content.Shared.ADT.CCVar;
using Content.Shared.Mind;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Players;
using Robust.Client.GameObjects;
using Robust.Client.Input;
using Robust.Client.Timing;
using Robust.Shared.GameObjects;
using Robust.Shared.Input;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Collision.Shapes;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;

namespace Content.IntegrationTests.Tests.ADT.Physics;

[TestFixture]
public sealed class ContactCullingTest
{
    private const int TestLayer = 1 << 30;

    private static EntityUid SpawnSensorBody(IEntityManager entMan, EntityCoordinates coords)
    {
        var uid = entMan.SpawnAtPosition(null, coords);
        var physicsSystem = entMan.System<SharedPhysicsSystem>();
        var fixtures = entMan.System<FixtureSystem>();
        var body = entMan.EnsureComponent<PhysicsComponent>(uid);
        entMan.EnsureComponent<FixturesComponent>(uid);
        physicsSystem.SetBodyType(uid, BodyType.Dynamic, body: body);
        fixtures.TryCreateFixture(uid, new PhysShapeCircle(0.3f), "contact_culling_test", hard: false, collisionLayer: TestLayer, collisionMask: TestLayer, body: body);
        physicsSystem.SetCanCollide(uid, true, body: body);
        physicsSystem.SetSleepingAllowed(uid, body, false);
        return uid;
    }

    private static async Task SetCulling(TestPair pair, bool value)
    {
        await pair.Server.WaitPost(() => pair.Server.CfgMan.SetCVar(ADTCCVars.ContactCulling, value));
        await pair.RunTicksSync(5);
        await pair.Client.WaitPost(() => Assert.That(pair.Client.CfgMan.GetCVar(ADTCCVars.ContactCulling), Is.EqualTo(value)));
    }

    private static bool ServerContact(TestPair pair, EntityUid a, EntityUid b)
    {
        var physics = pair.Server.EntMan.System<SharedPhysicsSystem>();
        return physics.GetContactingEntities(a, approximate: true).Contains(b);
    }

    private static bool ClientContact(TestPair pair, EntityUid serverA, EntityUid serverB)
    {
        var sEnt = pair.Server.EntMan;
        var cEnt = pair.Client.EntMan;
        var a = cEnt.GetEntity(sEnt.GetNetEntity(serverA));
        var b = cEnt.GetEntity(sEnt.GetNetEntity(serverB));
        Assert.That(cEnt.EntityExists(a) && cEnt.EntityExists(b), "Тела не дошли до клиента");
        return cEnt.System<SharedPhysicsSystem>().GetContactingEntities(a, approximate: true).Contains(b);
    }

    private static async Task<(EntityUid A, EntityUid B, TestMapData Map)> SpawnOverlappingPair(TestPair pair)
    {
        var map = await pair.CreateTestMap();
        EntityUid a = default;
        EntityUid b = default;
        await pair.Server.WaitPost(() =>
        {
            a = SpawnSensorBody(pair.Server.EntMan, map.GridCoords.Offset(new Vector2(0.5f, 0.5f)));
            b = SpawnSensorBody(pair.Server.EntMan, map.GridCoords.Offset(new Vector2(0.6f, 0.5f)));
        });
        await pair.RunTicksSync(15);
        return (a, b, map);
    }

    [Test]
    public async Task UnpredictedPairIsCulledOnlyOnClient()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        await SetCulling(pair, true);
        var (a, b, _) = await SpawnOverlappingPair(pair);

        await pair.Server.WaitPost(() => Assert.That(ServerContact(pair, a, b), Is.True));
        await pair.Client.WaitPost(() =>
        {
            Assert.That(ClientContact(pair, a, b), Is.False);
            Assert.That(pair.Client.EntMan.System<ContactCullingSystem>().Culled, Is.GreaterThan(0));
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task DisablingCullingRestoresContacts()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        await SetCulling(pair, true);
        var (a, b, _) = await SpawnOverlappingPair(pair);

        await pair.Client.WaitPost(() => Assert.That(ClientContact(pair, a, b), Is.False));
        await SetCulling(pair, false);
        await pair.RunTicksSync(5);
        await pair.Client.WaitPost(() => Assert.That(ClientContact(pair, a, b), Is.True));

        await SetCulling(pair, true);
        await pair.RunTicksSync(5);
        await pair.Client.WaitPost(() => Assert.That(ClientContact(pair, a, b), Is.True, "Включение отсечения не должно рвать уже существующие контакты"));

        var (c, d, _) = await SpawnOverlappingPair(pair);
        await pair.Client.WaitPost(() => Assert.That(ClientContact(pair, c, d), Is.False));

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task LocalEntityPairIsKept()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        await SetCulling(pair, true);
        var (a, b, _) = await SpawnOverlappingPair(pair);

        await pair.Client.WaitPost(() => Assert.That(ClientContact(pair, a, b), Is.False));

        await pair.Server.WaitPost(() =>
        {
            var session = pair.Server.PlayerMan.Sessions.First();
            pair.Server.EntMan.System<SharedMindSystem>().WipeMind(session.ContentData()?.Mind);
            pair.Server.PlayerMan.SetAttachedEntity(session, a);
        });
        await pair.RunTicksSync(10);

        await pair.Client.WaitPost(() => Assert.That(ClientContact(pair, a, b), Is.True));

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PredictedMobPairIsKept()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        await SetCulling(pair, true);
        var map = await pair.CreateTestMap();

        EntityUid mob = default;
        EntityUid sensor = default;
        await pair.Server.WaitPost(() =>
        {
            var coords = map.GridCoords.Offset(new Vector2(0.5f, 0.5f));
            mob = pair.Server.EntMan.SpawnAtPosition("MobHuman", coords);
            sensor = pair.Server.EntMan.SpawnAtPosition(null, coords);
            var physicsSystem = pair.Server.EntMan.System<SharedPhysicsSystem>();
            var body = pair.Server.EntMan.EnsureComponent<PhysicsComponent>(sensor);
            pair.Server.EntMan.EnsureComponent<FixturesComponent>(sensor);
            physicsSystem.SetBodyType(sensor, BodyType.Static, body: body);
            pair.Server.EntMan.System<FixtureSystem>().TryCreateFixture(sensor, new PhysShapeCircle(0.4f), "contact_culling_test", hard: false, collisionLayer: int.MaxValue, collisionMask: int.MaxValue, body: body);
            physicsSystem.SetCanCollide(sensor, true, body: body);
        });
        await pair.RunTicksSync(15);

        await pair.Client.WaitPost(() => Assert.That(ClientContact(pair, mob, sensor), Is.False));

        await pair.Server.WaitPost(() =>
        {
            var session = pair.Server.PlayerMan.Sessions.First();
            pair.Server.EntMan.System<SharedMindSystem>().WipeMind(session.ContentData()?.Mind);
            pair.Server.PlayerMan.SetAttachedEntity(session, mob);
        });
        await pair.RunTicksSync(10);

        await pair.Client.WaitPost(() =>
        {
            var cMob = pair.Client.EntMan.GetEntity(pair.Server.EntMan.GetNetEntity(mob));
            Assert.That(pair.Client.EntMan.GetComponent<PhysicsComponent>(cMob).Predict, Is.True);
            Assert.That(ClientContact(pair, mob, sensor), Is.True);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PulledBodyPairIsKept()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        await SetCulling(pair, true);
        var map = await pair.CreateTestMap();

        EntityUid mob = default;
        EntityUid crate = default;
        EntityUid sensor = default;
        await pair.Server.WaitPost(() =>
        {
            var entMan = pair.Server.EntMan;
            mob = entMan.SpawnAtPosition("MobHuman", map.GridCoords.Offset(new Vector2(0.5f, 0.5f)));
            crate = entMan.SpawnAtPosition("CrateGenericSteel", map.GridCoords.Offset(new Vector2(1.5f, 0.5f)));
            sensor = entMan.SpawnAtPosition(null, map.GridCoords.Offset(new Vector2(1.5f, 0.5f)));
            var physicsSystem = entMan.System<SharedPhysicsSystem>();
            var body = entMan.EnsureComponent<PhysicsComponent>(sensor);
            entMan.EnsureComponent<FixturesComponent>(sensor);
            physicsSystem.SetBodyType(sensor, BodyType.Static, body: body);
            entMan.System<FixtureSystem>().TryCreateFixture(sensor, new PhysShapeCircle(0.4f), "contact_culling_test", hard: false, collisionLayer: int.MaxValue, collisionMask: int.MaxValue, body: body);
            physicsSystem.SetCanCollide(sensor, true, body: body);

            var session = pair.Server.PlayerMan.Sessions.First();
            entMan.System<SharedMindSystem>().WipeMind(session.ContentData()?.Mind);
            pair.Server.PlayerMan.SetAttachedEntity(session, mob);
        });
        await pair.RunTicksSync(15);

        await pair.Client.WaitPost(() => Assert.That(ClientContact(pair, crate, sensor), Is.False));

        await pair.Server.WaitPost(() => Assert.That(pair.Server.EntMan.System<PullingSystem>().TryStartPull(mob, crate), Is.True));
        await pair.RunTicksSync(15);

        await pair.Client.WaitPost(() =>
        {
            var cCrate = pair.Client.EntMan.GetEntity(pair.Server.EntMan.GetNetEntity(crate));
            Assert.That(pair.Client.EntMan.GetComponent<PhysicsComponent>(cCrate).Predict, Is.True);
            Assert.That(ClientContact(pair, crate, sensor), Is.True);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task TurnstilePairIsKept()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        await SetCulling(pair, true);
        var map = await pair.CreateTestMap();

        EntityUid turnstile = default;
        EntityUid body = default;
        await pair.Server.WaitPost(() =>
        {
            turnstile = pair.Server.EntMan.SpawnAtPosition("Turnstile", map.GridCoords.Offset(new Vector2(0.5f, 0.5f)));
            body = pair.Server.EntMan.SpawnAtPosition(null, map.GridCoords.Offset(new Vector2(0.5f, 0.5f)));
            var physicsSystem = pair.Server.EntMan.System<SharedPhysicsSystem>();
            var phys = pair.Server.EntMan.EnsureComponent<PhysicsComponent>(body);
            pair.Server.EntMan.EnsureComponent<FixturesComponent>(body);
            physicsSystem.SetBodyType(body, BodyType.Dynamic, body: phys);
            pair.Server.EntMan.System<FixtureSystem>().TryCreateFixture(body, new PhysShapeCircle(0.3f), "contact_culling_test", hard: false, collisionLayer: int.MaxValue, collisionMask: int.MaxValue, body: phys);
            physicsSystem.SetCanCollide(body, true, body: phys);
            physicsSystem.SetSleepingAllowed(body, phys, false);
        });
        await pair.RunTicksSync(15);

        await pair.Server.WaitPost(() => Assert.That(ServerContact(pair, turnstile, body), Is.True));
        await pair.Client.WaitPost(() => Assert.That(ClientContact(pair, turnstile, body), Is.True));

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ClientSideEntityPairIsKept()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        await SetCulling(pair, true);
        var (a, _, map) = await SpawnOverlappingPair(pair);

        EntityUid clientSide = default;
        await pair.Client.WaitPost(() =>
        {
            clientSide = SpawnSensorBody(pair.Client.EntMan, map.CGridCoords.Offset(new Vector2(0.5f, 0.5f)));
            Assert.That(pair.Client.EntMan.IsClientSide(clientSide));
        });
        await pair.RunTicksSync(5);

        await pair.Client.WaitPost(() =>
        {
            var cA = pair.Client.EntMan.GetEntity(pair.Server.EntMan.GetNetEntity(a));
            var contacts = pair.Client.EntMan.System<SharedPhysicsSystem>().GetContactingEntities(cA, approximate: true);
            Assert.That(contacts, Does.Contain(clientSide));
            pair.Client.EntMan.DeleteEntity(clientSide);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PlayerIsStillBlockedByWallWithPrediction()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        await SetCulling(pair, true);
        var map = await pair.CreateTestMap();

        EntityUid player = default;
        await pair.Server.WaitPost(() =>
        {
            var mapSystem = pair.Server.EntMan.System<SharedMapSystem>();
            for (var x = -1; x <= 4; x++)
            {
                for (var y = -1; y <= 1; y++)
                {
                    mapSystem.SetTile(map.Grid, new Vector2i(x, y), map.Tile.Tile);
                }
            }

            pair.Server.EntMan.SpawnAtPosition("WallSolid", new EntityCoordinates(map.Grid, new Vector2(3.5f, 0.5f)));
            player = pair.Server.EntMan.SpawnAtPosition("MobHuman", new EntityCoordinates(map.Grid, new Vector2(0.5f, 0.5f)));
            var session = pair.Server.PlayerMan.Sessions.First();
            pair.Server.EntMan.System<SharedMindSystem>().WipeMind(session.ContentData()?.Mind);
            pair.Server.PlayerMan.SetAttachedEntity(session, player);
        });
        await pair.RunTicksSync(15);

        var client = pair.Client;
        var cTiming = (IClientGameTiming) client.Timing;
        var inputMan = client.ResolveDependency<IInputManager>();
        var inputSys = client.EntMan.System<InputSystem>();

        async Task SetKey(BoundKeyState state)
        {
            await client.WaitPost(() =>
            {
                var msg = new ClientFullInputCmdMessage(cTiming.CurTick, cTiming.TickFraction, inputMan.NetworkBindMap.KeyFunctionID(EngineKeyFunctions.MoveRight))
                {
                    State = state,
                    Coordinates = EntityCoordinates.Invalid,
                    ScreenCoordinates = default,
                    Uid = EntityUid.Invalid,
                };
                inputSys.HandleInputCommand(client.Session!, EngineKeyFunctions.MoveRight, msg);
            });
        }

        await SetKey(BoundKeyState.Down);
        await pair.RunTicksSync(pair.SecondsToTicks(3));
        await SetKey(BoundKeyState.Up);
        await pair.RunTicksSync(pair.SecondsToTicks(1));

        var serverX = 0f;
        await pair.Server.WaitPost(() => serverX = pair.Server.EntMan.GetComponent<TransformComponent>(player).LocalPosition.X);
        await client.WaitPost(() =>
        {
            var cPlayer = client.EntMan.GetEntity(pair.Server.EntMan.GetNetEntity(player));
            var clientX = client.EntMan.GetComponent<TransformComponent>(cPlayer).LocalPosition.X;
            Assert.That(serverX, Is.GreaterThan(1.5f), "Игрок не сдвинулся");
            Assert.That(serverX, Is.LessThan(3.0f), "Игрок прошёл сквозь стену на сервере");
            Assert.That(clientX, Is.LessThan(3.0f), "Игрок прошёл сквозь стену на клиенте");
            Assert.That(clientX, Is.EqualTo(serverX).Within(0.05f), "Предсказание разошлось с сервером");
        });

        await pair.CleanReturnAsync();
    }
}
