using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Pair;
using Content.Shared.ADT.CCVar;
using Content.Shared.Metabolism;
using Content.Shared.Mind;
using Content.Shared.Players;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests.ADT.Prediction;

[TestFixture]
public sealed class PredictionScopeNetGateTest
{
    private static List<EntityUid> Metabolizers(IEntityManager entMan, EntityUid root)
    {
        var result = new List<EntityUid>();
        var stack = new Stack<EntityUid>();
        stack.Push(root);
        while (stack.TryPop(out var uid))
        {
            if (entMan.HasComponent<MetabolizerComponent>(uid))
                result.Add(uid);

            var children = entMan.GetComponent<TransformComponent>(uid).ChildEnumerator;
            while (children.MoveNext(out var child))
            {
                stack.Push(child);
            }
        }

        return result;
    }

    [Test]
    public async Task HiddenStateArrivesOnAttach()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var server = pair.Server;
        var client = pair.Client;
        var map = await pair.CreateTestMap();

        await server.WaitPost(() => server.CfgMan.SetCVar(ADTCCVars.PredictionScopeNetGate, true));

        EntityUid mob = default;
        List<EntityUid> organs = new();
        await server.WaitPost(() =>
        {
            mob = server.EntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            organs = Metabolizers(server.EntMan, mob);
            var meta = server.EntMan.System<MetaDataSystem>();
            foreach (var organ in organs)
            {
                meta.SetEntityPaused(organ, true);
            }
        });
        await pair.RunTicksSync(10);

        Assert.That(organs, Is.Not.Empty);

        var nets = new List<NetEntity>();
        await server.WaitPost(() => nets.AddRange(organs.Select(o => server.EntMan.GetNetEntity(o))));
        await client.WaitPost(() =>
        {
            foreach (var net in nets)
            {
                var cOrgan = client.EntMan.GetEntity(net);
                Assert.That(client.EntMan.GetComponent<MetabolizerComponent>(cOrgan).NextUpdate, Is.EqualTo(TimeSpan.Zero), "Состояние не должно уходить чужому клиенту");
            }
        });

        await server.WaitPost(() =>
        {
            var session = server.PlayerMan.Sessions.First();
            server.EntMan.System<SharedMindSystem>().WipeMind(session.ContentData()?.Mind);
            server.PlayerMan.SetAttachedEntity(session, mob);
        });
        await pair.RunTicksSync(3);

        var expected = new List<(NetEntity Net, TimeSpan Next)>();
        await server.WaitPost(() =>
        {
            foreach (var organ in organs)
            {
                expected.Add((server.EntMan.GetNetEntity(organ), server.EntMan.GetComponent<MetabolizerComponent>(organ).NextUpdate));
            }
        });

        await client.WaitPost(() =>
        {
            foreach (var (net, next) in expected)
            {
                Assert.That(next, Is.Not.EqualTo(TimeSpan.Zero));
                var cOrgan = client.EntMan.GetEntity(net);
                Assert.That(client.EntMan.GetComponent<MetabolizerComponent>(cOrgan).NextUpdate, Is.EqualTo(next), "Состояние должно прийти сразу после вселения");
            }
        });

        await server.WaitPost(() =>
        {
            var meta = server.EntMan.System<MetaDataSystem>();
            foreach (var organ in organs)
            {
                meta.SetEntityPaused(organ, false);
            }

            server.EntMan.DeleteEntity(mob);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task DisablingScopeReleasesHiddenState()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var server = pair.Server;
        var client = pair.Client;
        var map = await pair.CreateTestMap();

        await server.WaitPost(() =>
        {
            server.CfgMan.SetCVar(ADTCCVars.PredictionScopeNetGate, true);
            server.CfgMan.SetCVar(ADTCCVars.PredictionScope, true);
        });

        EntityUid mob = default;
        List<EntityUid> organs = new();
        await server.WaitPost(() =>
        {
            mob = server.EntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            organs = Metabolizers(server.EntMan, mob);
            var meta = server.EntMan.System<MetaDataSystem>();
            foreach (var organ in organs)
            {
                meta.SetEntityPaused(organ, true);
            }
        });
        await pair.RunTicksSync(10);

        Assert.That(organs, Is.Not.Empty);

        var expected = new List<(NetEntity Net, TimeSpan Next)>();
        await server.WaitPost(() =>
        {
            foreach (var organ in organs)
            {
                expected.Add((server.EntMan.GetNetEntity(organ), server.EntMan.GetComponent<MetabolizerComponent>(organ).NextUpdate));
            }
        });

        await client.WaitPost(() =>
        {
            foreach (var (net, _) in expected)
            {
                Assert.That(client.EntMan.GetComponent<MetabolizerComponent>(client.EntMan.GetEntity(net)).NextUpdate, Is.EqualTo(TimeSpan.Zero));
            }
        });

        await server.WaitPost(() => server.CfgMan.SetCVar(ADTCCVars.PredictionScope, false));
        await pair.RunTicksSync(3);

        await client.WaitPost(() =>
        {
            foreach (var (net, next) in expected)
            {
                Assert.That(next, Is.Not.EqualTo(TimeSpan.Zero));
                Assert.That(client.EntMan.GetComponent<MetabolizerComponent>(client.EntMan.GetEntity(net)).NextUpdate, Is.EqualTo(next), "Без области предсказания состояние должно приходить всем");
            }
        });

        await server.WaitPost(() =>
        {
            server.CfgMan.SetCVar(ADTCCVars.PredictionScope, true);
            var meta = server.EntMan.System<MetaDataSystem>();
            foreach (var organ in organs)
            {
                meta.SetEntityPaused(organ, false);
            }

            server.EntMan.DeleteEntity(mob);
        });
        await pair.CleanReturnAsync();
    }
}
