using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server.Antag;
using Content.Server.GameTicking;
using Content.Server.Mind;
using Content.Shared.ADT.Devil;
using Content.Shared.Antag;
using Content.Shared.Implants;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Robust.Shared.GameObjects;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.GameRules;

public sealed class DevilRoundstartTest : GameTest
{
    private static readonly EntProtoId DevilRule = "ADTDevilRoundstart";
    private static readonly ProtoId<AntagSpecifierPrototype> DevilSpecifier = "ADTDevil";

    public override PoolSettings PoolSettings => new()
    {
        Connected = true,
        Dirty = true,
        DummyTicker = false,
        InLobby = true,
    };

    [Test]
    public async Task RoundstartSelectsOneEligibleDevil()
    {
        await Pair.CreateTestMap();
        var server = Pair.Server;
        var entities = server.EntMan;
        ICommonSession[] players = [Pair.Player!, .. await server.AddDummySessions(3)];
        await Pair.RunTicksSync(5);
        foreach (var player in players)
            await Pair.SetAntagPreference("ADTDevil", true, player.UserId);

        await server.WaitAssertion(() =>
        {
            var ticker = entities.System<GameTicker>();
            var minds = entities.System<MindSystem>();
            var roles = entities.System<SharedRoleSystem>();
            var implants = entities.System<SharedSubdermalImplantSystem>();
            var antags = entities.System<AntagSelectionSystem>();
            var specifier = server.ProtoMan.Index(DevilSpecifier);
            var profiles = players.ToDictionary(player => player.UserId, _ => HumanoidCharacterProfile.DefaultWithSpecies());

            Assert.That(ticker.StartGameRule(DevilRule), Is.True);
            entities.EventBus.RaiseEvent(EventSource.Local, new RulePlayerSpawningEvent(players.ToList(), profiles, false));

            for (var i = 0; i < players.Length; i++)
            {
                var player = players[i];
                var body = entities.SpawnEntity("MobHuman", Pair.TestMap!.GridCoords);
                var mind = minds.CreateMind(player.UserId, player.Name);
                minds.TransferTo(mind, body, mind: mind.Comp);
                server.PlayerMan.SetAttachedEntity(player, body);
                roles.MindAddJobRole(mind, mind.Comp, silent: true, jobPrototype: i == 2 ? "Chaplain" : "Passenger");

                if (i == 3)
                    implants.AddImplant(body, "MindShieldImplant");

                Assert.That(entities.HasComponent<ADTDevilStatusComponent>(body), Is.False);
            }

            Assert.That(antags.IsEntityValid(players[0], specifier), Is.True);
            Assert.That(antags.IsEntityValid(players[1], specifier), Is.True);
            Assert.That(antags.IsEntityValid(players[2], specifier), Is.False, "Chaplain must be ineligible.");
            Assert.That(antags.IsEntityValid(players[3], specifier), Is.False, "Mindshield must make a candidate ineligible.");

            entities.EventBus.RaiseEvent(EventSource.Local, new RulePlayerJobsAssignedEvent(players, profiles, false));

            var devils = players.Where(player => entities.HasComponent<ADTDevilStatusComponent>(player.AttachedEntity)).ToArray();
            Assert.That(devils, Has.Length.EqualTo(1));
            Assert.That(players.Take(2), Does.Contain(devils[0]));
        });

        await RunUntilSynced();
    }
}
