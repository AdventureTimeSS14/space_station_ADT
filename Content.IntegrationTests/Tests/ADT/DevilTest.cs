using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server.ADT.Conjurer;
using Content.Server.ADT.Devil;
using Content.Server.Antag;
using Content.Server.GameTicking;
using Content.Server.Mind;
using Content.Server.Polymorph.Systems;
using Content.Shared.ADT.Devil;
using Content.Shared.Antag;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Implants;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.ADT;

public sealed class DevilTest : GameTest
{
    private static readonly EntProtoId DevilRule = "ADTDevilRoundstart";
    private static readonly EntProtoId DevilRole = "ADTMindRoleDevil";
    private static readonly ProtoId<AntagSpecifierPrototype> DevilSpecifier = "ADTDevil";
    private static readonly EntProtoId Human = "MobHuman";
    private static readonly EntProtoId Monkey = "MobMonkey";
    private static readonly ProtoId<DamageTypePrototype> Blunt = "Blunt";

    public override PoolSettings PoolSettings => new()
    {
        Connected = true,
        Dirty = true,
        DummyTicker = false,
    };

    [Test]
    public async Task EveryEffectHasCard()
    {
        await Pair.Server.WaitAssertion(() =>
        {
            foreach (var effect in Enum.GetValues<DevilContractEffect>())
            {
                Assert.That(DevilContractRules.TryGetCard(Pair.Server.ProtoMan, effect, out _), Is.True, $"{effect} has no contract card");
            }
        });
    }

    [Test]
    public async Task RoundstartSkipsChaplainAndMindshield()
    {
        await Pair.CreateTestMap();
        var server = Pair.Server;
        var entities = server.EntMan;
        var players = new List<ICommonSession> { Pair.Player! };
        players.AddRange(await server.AddDummySessions(3));
        await Pair.RunTicksSync(5);

        foreach (var player in players)
        {
            await Pair.SetAntagPreference("ADTDevil", true, player.UserId);
        }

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
            entities.EventBus.RaiseEvent(EventSource.Local, new RulePlayerSpawningEvent(players, profiles, false));

            for (var i = 0; i < players.Count; i++)
            {
                var body = entities.SpawnAtPosition(Human, Pair.TestMap!.GridCoords);
                var mind = minds.CreateMind(players[i].UserId, players[i].Name);
                minds.TransferTo(mind, body, mind: mind.Comp);
                server.PlayerMan.SetAttachedEntity(players[i], body);
                roles.MindAddJobRole(mind, mind.Comp, silent: true, jobPrototype: i == 2 ? "Chaplain" : "Passenger");

                if (i == 3)
                    implants.AddImplant(body, "MindShieldImplant");
            }

            Assert.That(antags.IsEntityValid(players[0], specifier), Is.True);
            Assert.That(antags.IsEntityValid(players[2], specifier), Is.False, "Chaplain must be ineligible");
            Assert.That(antags.IsEntityValid(players[3], specifier), Is.False, "Mindshield must make a candidate ineligible");

            entities.EventBus.RaiseEvent(EventSource.Local, new RulePlayerJobsAssignedEvent(players.ToArray(), profiles, false));

            var devils = players.Where(player => entities.HasComponent<ADTDevilStatusComponent>(player.AttachedEntity)).ToArray();
            Assert.That(devils, Has.Length.EqualTo(1));
            Assert.That(players.Take(2), Does.Contain(devils[0]));
        });

        await RunUntilSynced();
    }

    [Test]
    public async Task ContractSellsSoulAndClaimsIt()
    {
        await Pair.CreateTestMap();
        var server = Pair.Server;
        var entities = server.EntMan;
        var sellerPlayer = await server.AddDummySession();
        await Pair.RunTicksSync(5);

        EntityUid author = default;
        EntityUid authorMind = default;
        EntityUid seller = default;
        EntityUid sellerMind = default;

        await server.WaitAssertion(() =>
        {
            var minds = entities.System<MindSystem>();
            author = entities.SpawnAtPosition(Human, Pair.TestMap!.GridCoords);
            seller = entities.SpawnAtPosition(Human, Pair.TestMap.GridCoords);

            var authorState = minds.CreateMind(Pair.Player!.UserId, Pair.Player.Name);
            var sellerState = minds.CreateMind(sellerPlayer.UserId, sellerPlayer.Name);
            authorMind = authorState.Owner;
            sellerMind = sellerState.Owner;

            minds.TransferTo(authorState, author, mind: authorState.Comp);
            minds.TransferTo(sellerState, seller, mind: sellerState.Comp);
            server.PlayerMan.SetAttachedEntity(Pair.Player, author);
            server.PlayerMan.SetAttachedEntity(sellerPlayer, seller);
            entities.System<SharedRoleSystem>().MindAddRole(authorState, DevilRole, authorState.Comp);

            Assert.That(entities.HasComponent<ADTDevilStatusComponent>(author), Is.True);
            Assert.That(entities.GetComponent<ADTDevilResourcesComponent>(author).Souls, Is.EqualTo(1));
            Assert.That(entities.System<ADTDevilSystem>().SetSouls(author, 8), Is.True);
        });

        await WaitForItemCatalog(author);

        await server.WaitAssertion(() =>
        {
            var devil = entities.System<ADTDevilSystem>();
            var crowbar = new DevilContractChoice(DevilContractEffect.SummonItem, NetEntity.Invalid, ItemId: "Crowbar");

            Assert.That(devil.ValidateChoice(author, seller, crowbar), Is.True);
            Assert.That(devil.ValidateChoice(author, seller, crowbar with { ItemId = "MobHuman" }), Is.False);
            Assert.That(devil.ValidateChoice(author, seller, crowbar with { ItemId = "Singularity" }), Is.False);

            var choices = new List<DevilContractChoice>
            {
                crowbar,
                new(DevilContractEffect.Sparks, NetEntity.Invalid, DevilContractTrigger.Damage, 10),
                new(DevilContractEffect.Roleplay, NetEntity.Invalid, DevilContractTrigger.Death, RoleplayText: "[roleplay]", RoleplayTitle: "Title"),
            };

            Assert.That(devil.DescribeContract(author, seller, choices, string.Empty).Lines[^1].Description, Does.Contain("Title").And.Not.Contain("[roleplay]"));
            Assert.That(devil.SignContract(author, seller, choices), Is.Empty);
            Assert.That(devil.SignContract(author, seller, choices), Is.Not.Empty, "A soul can be sold only once");
            Assert.That(entities.GetComponent<ADTDevilEconomyComponent>(authorMind).Souls, Is.EqualTo(9));
            Assert.That(entities.EntityQuery<MetaDataComponent>().Count(meta => meta.EntityPrototype?.ID == "Crowbar"), Is.EqualTo(1));

            var sale = entities.GetComponent<ADTDevilSoulComponent>(entities.GetComponent<ADTDevilSoulSoldComponent>(seller).Contract);
            Assert.That(sale.PendingTerms, Has.Count.EqualTo(2));

            entities.System<DamageableSystem>().TryChangeDamage(seller, new DamageSpecifier(server.ProtoMan.Index(Blunt), 10), ignoreResistances: true);
            Assert.That(sale.PendingTerms.Single(term => term.Choice.Trigger == DevilContractTrigger.Damage).ReadyAt, Is.Not.Null);

            entities.System<MobStateSystem>().ChangeMobState(seller, MobState.Dead);
        });

        await Pair.RunSeconds(8);

        await server.WaitAssertion(() =>
        {
            var devil = entities.System<ADTDevilSystem>();
            var sale = entities.GetComponent<ADTDevilSoulComponent>(entities.GetComponent<ADTDevilSoulSoldComponent>(seller).Contract);

            Assert.That(sale.PendingTerms, Is.Empty);
            Assert.That(sale.Claimed, Is.True);
            Assert.That(devil.IsSoulClaimed(sellerMind), Is.True);
            Assert.That(devil.IsSoulClaimed(sellerPlayer), Is.True);

            var minds = entities.System<MindSystem>();
            var body = entities.SpawnAtPosition(Human, Pair.TestMap!.GridCoords);
            minds.TransferTo(sellerMind, body);
            Assert.That(entities.GetComponent<MindComponent>(sellerMind).OwnedEntity, Is.Not.EqualTo(body), "A claimed soul must not enter a living body");
        });
    }

    [Test]
    public async Task PhaseAndDisguiseKeepDevilState()
    {
        var map = await Pair.CreateTestMap();
        var server = Pair.Server;
        var entities = server.EntMan;

        await server.WaitAssertion(() =>
        {
            var minds = entities.System<MindSystem>();
            var devil = entities.System<ADTDevilSystem>();
            var author = entities.SpawnAtPosition(Human, map.GridCoords);
            var mind = minds.CreateMind(Pair.Player!.UserId, Pair.Player.Name);
            minds.TransferTo(mind, author, mind: mind.Comp);
            server.PlayerMan.SetAttachedEntity(Pair.Player, author);
            entities.System<SharedRoleSystem>().MindAddRole(mind, DevilRole, mind.Comp);

            var phase = new ADTDevilPhaseActionEvent();
            entities.EventBus.RaiseLocalEvent(author, phase);
            Assert.That(phase.Handled, Is.True);

            var spirit = mind.Comp.OwnedEntity!.Value;
            Assert.That(entities.HasComponent<ADTDevilPhaseComponent>(spirit), Is.True);

            var blocked = new EntityCoordinates(map.Grid, 1.5f, 0.5f);
            entities.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, blocked, map.Tile.Tile);
            var wall = entities.SpawnAtPosition("WallSolid", blocked);
            entities.System<SharedTransformSystem>().SetCoordinates(spirit, blocked);

            Assert.That(entities.System<PolymorphSystem>().Revert(spirit), Is.EqualTo(author));
            Assert.That(entities.GetComponent<TransformComponent>(author).Coordinates, Is.Not.EqualTo(blocked));
            Assert.That(entities.HasComponent<ADTDevilStatusComponent>(author), Is.True);
            entities.DeleteEntity(wall);

            entities.System<DamageableSystem>().SetDamage(author, new DamageSpecifier(server.ProtoMan.Index(Blunt), 17));

            var monkey = entities.SpawnAtPosition(Monkey, map.GridCoords);
            var target = entities.GetNetEntity(monkey);
            Assert.That(devil.GetDisguiseTargets(author).Any(candidate => candidate.Entity == target), Is.True);
            Assert.That(devil.TryDisguise(author, target), Is.True);

            var body = mind.Comp.OwnedEntity!.Value;
            Assert.That(body, Is.Not.EqualTo(monkey));
            Assert.That(entities.GetComponent<MetaDataComponent>(body).EntityPrototype?.ID, Is.EqualTo(Monkey.Id));
            Assert.That(entities.HasComponent<ADTDevilStatusComponent>(body), Is.True);
            var total = entities.GetComponent<DamageableComponent>(body).TotalDamage;
            Assert.That(total.Int(), Is.EqualTo(17));

            var thresholds = entities.System<MobThresholdSystem>();
            Assert.That(thresholds.TryGetThresholdForState(body, MobState.Dead, out var limit), Is.True);
            Assert.That(thresholds.TryGetThresholdForState(entities.SpawnAtPosition(Human, map.GridCoords), MobState.Dead, out var humanLimit), Is.True);
            Assert.That(limit, Is.EqualTo(humanLimit));
        });

        await RunUntilSynced();
    }

    private async Task WaitForItemCatalog(EntityUid author)
    {
        var ready = false;
        for (var i = 0; i < 1200 && !ready; i++)
        {
            await Pair.RunTicksSync(1);
            await Pair.Server.WaitPost(() =>
            {
                var role = Pair.Server.ProtoMan.Index(DevilRole).Components["ADTDevilRole"].Component as ADTDevilRoleComponent;
                ready = Pair.Server.System<ConjurerSystem>().TryGetCatalog(role!.ItemSafety, role.ItemFilters, out _);
            });

            if (!ready)
                await Task.Delay(50);
        }

        Assert.That(ready, Is.True, "Devil item catalog was not built in time");
    }
}
