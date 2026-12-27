using System.Linq;
using Content.Client.ADT.Prediction;
using Content.IntegrationTests.Pair;
using Content.Shared.ADT.CCVar;
using Content.Shared.Mind;
using Content.Shared.Players;
using Robust.Client.GameObjects;
using Robust.Client.Input;
using Robust.Client.Timing;
using Robust.Shared;
using Robust.Shared.GameObjects;
using Robust.Shared.Input;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests.ADT.Prediction;

[TestFixture]
public sealed class AdaptiveNetBufferTest
{
    private static async Task SpawnAndWalk(TestPair pair, int steps)
    {
        var server = pair.Server;
        var client = pair.Client;
        var map = await pair.CreateTestMap();

        await server.WaitPost(() =>
        {
            var session = server.PlayerMan.Sessions.First();
            server.EntMan.System<SharedMindSystem>().WipeMind(session.ContentData()?.Mind);
            var mob = server.EntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            server.PlayerMan.SetAttachedEntity(session, mob);
        });
        await pair.RunTicksSync(10);

        var cTiming = (IClientGameTiming) client.Timing;
        var inputMan = client.ResolveDependency<IInputManager>();
        var inputSys = client.EntMan.System<InputSystem>();
        var keys = new[] { EngineKeyFunctions.MoveLeft, EngineKeyFunctions.MoveRight };

        for (var i = 0; i < steps; i++)
        {
            var key = keys[i % keys.Length];
            foreach (var state in new[] { BoundKeyState.Down, BoundKeyState.Up })
            {
                await client.WaitPost(() =>
                {
                    var msg = new ClientFullInputCmdMessage(cTiming.CurTick, cTiming.TickFraction, inputMan.NetworkBindMap.KeyFunctionID(key))
                    {
                        State = state,
                        Coordinates = EntityCoordinates.Invalid,
                        ScreenCoordinates = default,
                        Uid = EntityUid.Invalid,
                    };
                    inputSys.HandleInputCommand(client.Session!, key, msg);
                });
                await pair.RunTicksSync(pair.SecondsToTicks(0.5f));
            }
        }
    }

    [Test]
    public async Task CalmConnectionShrinksDefaultsAndRestoresOnDisable()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Fresh = true });
        var client = pair.Client;

        var buffer = 0;
        await client.WaitPost(() =>
        {
            Assert.That(client.CfgMan.GetCVar(CVars.NetPredictTickBias), Is.EqualTo(CVars.NetPredictTickBias.DefaultValue));
            buffer = client.CfgMan.GetCVar(CVars.NetBufferSize);
            client.CfgMan.SetCVar(CVars.NetPredictLagBias, 0.2f);
        });

        await SpawnAndWalk(pair, 40);

        await client.WaitPost(() =>
        {
            var system = client.EntMan.System<AdaptiveNetBufferSystem>();
            Assert.That(client.CfgMan.GetCVar(CVars.NetPredictTickBias), Is.LessThan(CVars.NetPredictTickBias.DefaultValue));
            Assert.That(system.BiasPinned, Is.False);
            Assert.That(client.CfgMan.GetCVar(CVars.NetBufferSize), Is.EqualTo(buffer));

        });

        await pair.Server.WaitPost(() => pair.Server.CfgMan.SetCVar(ADTCCVars.AdaptiveNetBuffer, false));
        await pair.RunTicksSync(5);
        await client.WaitPost(() =>
        {
            Assert.That(client.CfgMan.GetCVar(CVars.NetPredictTickBias), Is.EqualTo(CVars.NetPredictTickBias.DefaultValue));
            Assert.That(client.CfgMan.GetCVar(CVars.NetBufferSize), Is.EqualTo(buffer));
            client.CfgMan.SetCVar(CVars.NetPredictLagBias, CVars.NetPredictLagBias.DefaultValue);
        });
        await pair.Server.WaitPost(() => pair.Server.CfgMan.SetCVar(ADTCCVars.AdaptiveNetBuffer, true));
        await pair.RunTicksSync(5);

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ExplicitUserValueIsNeverTouched()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Fresh = true });
        var client = pair.Client;

        await pair.Server.WaitPost(() => pair.Server.CfgMan.SetCVar(ADTCCVars.AdaptiveNetBuffer, false));
        await pair.RunTicksSync(5);
        await client.WaitPost(() => client.CfgMan.SetCVar(CVars.NetPredictTickBias, 3));
        await pair.Server.WaitPost(() => pair.Server.CfgMan.SetCVar(ADTCCVars.AdaptiveNetBuffer, true));
        await pair.RunTicksSync(5);

        await SpawnAndWalk(pair, 40);

        await client.WaitPost(() =>
        {
            Assert.That(client.CfgMan.GetCVar(CVars.NetPredictTickBias), Is.EqualTo(3));
            Assert.That(client.EntMan.System<AdaptiveNetBufferSystem>().BiasPinned, Is.True);
            client.CfgMan.SetCVar(CVars.NetPredictTickBias, CVars.NetPredictTickBias.DefaultValue);
        });

        await pair.CleanReturnAsync();
    }
}
