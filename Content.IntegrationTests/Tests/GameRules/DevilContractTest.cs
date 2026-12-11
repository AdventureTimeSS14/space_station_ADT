using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Client.Alerts;
using Content.Client.UserInterface.Systems.Alerts.Controls;
using Content.IntegrationTests.Fixtures;
using Content.Server.ADT.Devil;
using Content.Server.Body.Systems;
using Content.Shared.Atmos;
using Content.Shared.Temperature;
using Content.Server.GameTicking;
using Content.Server.Ghost.Roles.Components;
using Content.Server.Ghost;
using Content.Shared.Ghost.Components;
using Content.Shared.Follower.Components;
using Content.Server.Mind;
using Content.Server.NPC.HTN;
using Content.Server.Polymorph.Components;
using Content.Server.Polymorph.Systems;
using Content.Shared.Access.Systems;
using Content.Shared.ADT.Chaplain.Components;
using Content.Shared.ADT.Devil;
using Content.Shared.ADT.Language;
using Content.Shared.ADT.Shadowling;
using Content.Shared.Actions;
using Content.Shared.Alert;
using Content.Shared.Antag;
using Content.Shared.Body;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Eye;
using Content.Shared.Inventory;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Storage;
using Robust.Shared.Containers;
using Content.Shared.Movement.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.PDA;
using Content.Shared.Roles;
using Content.Shared.StatusIcon.Components;
using Robust.Client.ResourceManagement;
using Robust.Client.GameObjects;
using Robust.Shared.Console;
using Robust.Shared.GameObjects;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.Map;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests.GameRules;

public sealed class DevilContractTest : GameTest
{
    private static readonly EntProtoId DevilRole = "ADTMindRoleDevil";
    private static readonly EntProtoId Human = "MobHuman";
    private static readonly EntProtoId Monkey = "MobMonkey";
    private static readonly EntProtoId Shadowling = "ADTMobShadowling";
    private static readonly EntProtoId Pda = "PassengerPDA";
    private static readonly EntProtoId Id = "PassengerIDCard";

    public override PoolSettings PoolSettings => new()
    {
        Connected = true,
        Dirty = true,
        DummyTicker = false,
    };

    [Test]
    public async Task ContractTermsFireOnceAndSkipAnUnavailableTarget()
    {
        await Pair.CreateTestMap();
        var server = Pair.Server;
        var sellerPlayer = await server.AddDummySession();
        await Pair.RunTicksSync(5);

        EntityUid author = default;
        EntityUid seller = default;
        EntityUid sellerMind = default;
        EntityUid authorMind = default;
        var entities = server.EntMan;
        var map = Pair.TestMap!;
        await server.WaitAssertion(() =>
        {
            var minds = entities.System<MindSystem>();
            var devil = entities.System<ADTDevilSystem>();
            var authorPlayer = Pair.Player!;
            author = entities.SpawnEntity(Human, map.GridCoords);
            seller = entities.SpawnEntity(Human, map.GridCoords);
            var victim = entities.SpawnEntity(Human, map.GridCoords);
            var authorState = minds.CreateMind(authorPlayer.UserId, authorPlayer.Name);
            var sellerState = minds.CreateMind(sellerPlayer.UserId, sellerPlayer.Name);
            authorMind = authorState.Owner;
            sellerMind = sellerState.Owner;
            minds.TransferTo(authorState, author, mind: authorState.Comp);
            minds.TransferTo(sellerState, seller, mind: sellerState.Comp);
            server.PlayerMan.SetAttachedEntity(authorPlayer, author);
            server.PlayerMan.SetAttachedEntity(sellerPlayer, seller);
            entities.System<SharedRoleSystem>().MindAddRole(authorState, DevilRole, authorState.Comp);
            var console = server.ResolveDependency<IConsoleHost>();
            console.ExecuteCommand($"devilsetsouls {entities.GetNetEntity(author)} 8");
            Assert.That(devil.DescribeContract(author, seller, [], true, "").SelectedSeller.CanOffer, Is.True);
            Assert.That(devil.DescribeContract(author, victim, [], true, "").SelectedSeller.CanOffer, Is.False);
            Assert.That(devil.ValidateChoice(author, seller,
                new DevilContractChoice(DevilContractEffect.SummonItem, NetEntity.Invalid, ItemId: "MobHuman")), Is.False);
            entities.System<MobStateSystem>().ChangeMobState(seller, MobState.Critical);
            Assert.That(devil.DescribeContract(author, seller, [], true, "").SelectedSeller.CanOffer, Is.True);

            var anatomy = entities.System<BodySystem>();
            var oldHand = anatomy.EnumerateOrgans<OrganComponent>(seller)
                .Single(organ => organ.Comp1.Category?.Id == "HandLeft").Owner;
            entities.DeleteEntity(oldHand);
            Assert.That(devil.ValidateChoice(author, seller,
                new DevilContractChoice(DevilContractEffect.Flash, NetEntity.Invalid, DevilContractTrigger.Damage, 0)), Is.False);
            List<DevilContractChoice> choices =
            [
                new(DevilContractEffect.SummonItem, NetEntity.Invalid, ItemId: "MedkitFilled"),
                new(DevilContractEffect.Burn, entities.GetNetEntity(victim), DevilContractTrigger.Delay, 1),
                new(DevilContractEffect.RestoreLeftHand, NetEntity.Invalid, DevilContractTrigger.Damage, 10),
                new(DevilContractEffect.SummonItem, NetEntity.Invalid, DevilContractTrigger.Death, ItemId: "FlashlightLantern"),
                new(DevilContractEffect.Roleplay, NetEntity.Invalid, DevilContractTrigger.Death, RoleplayText: "[roleplay]", RoleplayTitle: "Заголовок"),
            ];
            Assert.That(devil.DescribeContract(author, seller, choices, false, "").Lines[^1].Description,
                Does.Contain("Заголовок").And.Not.Contain("[roleplay]"));
            Assert.That(devil.SignContract(author, seller, choices), Is.Empty);
            Assert.That(CountSpawned("MedkitFilled"), Is.EqualTo(1));
            Assert.That(CountSpawned("FlashlightLantern"), Is.Zero);
            var sale = entities.GetComponent<ADTDevilSoulComponent>(entities.GetComponent<ADTDevilSoulSoldComponent>(seller).Contract);
            Assert.That(sale.PendingTerms, Has.Count.EqualTo(4));
            var economy = entities.GetComponent<ADTDevilEconomyComponent>(authorMind);
            Assert.That(economy.Souls, Is.EqualTo(9));

            entities.System<SharedTransformSystem>().SetCoordinates(victim, new EntityCoordinates(map.MapUid, new Vector2(30, 30)));
            Assert.That(entities.GetComponent<TransformComponent>(victim).GridUid, Is.Null);

            ApplyDamage(6);
            ApplyDamage(-4);
            Assert.That(sale.ContractDamage.Int(), Is.EqualTo(6));
            Assert.That(sale.PendingTerms.Single(term => term.Choice.Trigger == DevilContractTrigger.Damage).ReadyAt, Is.Null);
            ApplyDamage(4);
            Assert.That(sale.ContractDamage.Int(), Is.EqualTo(10));
        });

        await Pair.RunTicksSync(5);
        await server.WaitAssertion(() =>
        {
            var anatomy = entities.System<BodySystem>();
            Assert.That(anatomy.EnumerateOrgans<OrganComponent>(seller)
                .Count(organ => organ.Comp1.Category?.Id == "HandLeft"), Is.EqualTo(1));
            Assert.That(CountSpawned("FlashlightLantern"), Is.Zero);
            entities.System<MobStateSystem>().ChangeMobState(seller, MobState.Dead);
        });

        await Pair.RunTicksSync(120);
        await server.WaitAssertion(() =>
        {
            var sale = entities.GetComponent<ADTDevilSoulComponent>(entities.GetComponent<ADTDevilSoulSoldComponent>(seller).Contract);
            var economy = entities.GetComponent<ADTDevilEconomyComponent>(authorMind);
            Assert.That(sale.PendingTerms, Is.Empty);
            Assert.That(sale.Claimed, Is.False);
            Assert.That(CountSpawned("MedkitFilled"), Is.EqualTo(1));
            Assert.That(CountSpawned("FlashlightLantern"), Is.EqualTo(1));

            var monkey = entities.SpawnEntity(Monkey, map.GridCoords);
            var minds = entities.System<MindSystem>();
            var devil = entities.System<ADTDevilSystem>();
            var target = entities.GetNetEntity(monkey);
            Assert.That(minds.TryGetMind(monkey, out _, out _), Is.False);
            Assert.That(devil.GetDisguiseTargets(author).Any(candidate => candidate.Entity == target), Is.True);
            var phase = new ADTDevilPhaseActionEvent();
            entities.EventBus.RaiseLocalEvent(author, phase);
            Assert.That(phase.Handled, Is.True);
            var authorState = entities.GetComponent<Content.Shared.Mind.MindComponent>(authorMind);
            var blocked = new EntityCoordinates(map.Grid, 1.5f, 0.5f);
            var mapSystem = entities.System<SharedMapSystem>();
            mapSystem.SetTile(map.Grid.Owner, map.Grid.Comp, blocked, map.Tile.Tile);
            var wall = entities.SpawnEntity("WallSolid", blocked);
            var spirit = authorState.OwnedEntity!.Value;
            entities.System<SharedTransformSystem>().SetCoordinates(spirit, blocked);
            Assert.That(entities.System<PolymorphSystem>().Revert(spirit), Is.EqualTo(author));
            Assert.That(entities.GetComponent<TransformComponent>(author).Coordinates,
                Is.EqualTo(new EntityCoordinates(map.Grid, 0.5f, 0.5f)));
            entities.DeleteEntity(wall);
            var disguiseAction = entities.System<SharedActionsSystem>().GetActions(author)
                .Single(action => entities.GetComponent<MetaDataComponent>(action.Owner).EntityPrototype?.ID == "ADTActionDevilDisguise");
            Assert.That(disguiseAction.Comp.Cooldown, Is.Null);
            var phaseReadyAt = economy.PhaseReadyAt;
            Assert.That(devil.TryDisguise(author, target), Is.True);
            Assert.That(economy.PhaseReadyAt, Is.EqualTo(phaseReadyAt));
            var body = authorState.OwnedEntity!.Value;
            Assert.That(body, Is.Not.EqualTo(monkey));
            Assert.That(entities.GetComponent<MetaDataComponent>(body).EntityPrototype?.ID, Is.EqualTo(Monkey.Id));
            Assert.That(entities.HasComponent<ADTDevilStatusComponent>(body), Is.True);
            Assert.That(entities.HasComponent<InputMoverComponent>(body), Is.True);
            Assert.That(entities.HasComponent<HTNComponent>(body), Is.False);
            Assert.That(entities.HasComponent<GhostRoleComponent>(body), Is.False);
            Assert.That(entities.HasComponent<HTNComponent>(monkey), Is.True);
            Assert.That(minds.TryGetMind(monkey, out _, out _), Is.False);
        });

        await RunUntilSynced();
        await Pair.Client.WaitAssertion(() =>
        {
            var client = Pair.Client;
            var body = client.AttachedEntity!.Value;
            Assert.That(client.EntMan.GetComponent<MetaDataComponent>(body).EntityPrototype?.ID, Is.EqualTo(Monkey.Id));
            Assert.That(client.EntMan.HasComponent<SpriteComponent>(body), Is.True);
            Assert.That(client.EntMan.HasComponent<ADTDevilStatusComponent>(body), Is.True);
        });

        await server.WaitAssertion(() =>
        {
            var oldBody = Pair.Player!.AttachedEntity!.Value;
            var thresholds = entities.System<MobThresholdSystem>();
            var damage = entities.System<DamageableSystem>();
            var prototypes = server.ResolveDependency<IPrototypeManager>();
            damage.SetDamage(oldBody, new DamageSpecifier(prototypes.Index<DamageTypePrototype>("Blunt"), 17));
            Assert.That(thresholds.TryGetThresholdForState(oldBody, MobState.Dead, out var oldLimit), Is.True);
            entities.GetComponent<ADTDevilEconomyComponent>(authorMind).DisguiseReadyAt = TimeSpan.Zero;
            var shadow = entities.SpawnEntity(Shadowling, map.GridCoords);
            Assert.That(entities.HasComponent<ADTShadowlingComponent>(shadow), Is.True);
            Assert.That(entities.System<ADTDevilSystem>().TryDisguise(oldBody, entities.GetNetEntity(shadow)), Is.True);
            var body = Pair.Player.AttachedEntity!.Value;
            Assert.That(entities.HasComponent<ADTShadowlingComponent>(body), Is.False);
            var disguiseDamage = entities.GetComponent<DamageableComponent>(body).Damage;
            Assert.That(disguiseDamage.GetTotal().Int(), Is.EqualTo(17));
            Assert.That(thresholds.TryGetThresholdForState(body, MobState.Dead, out var newLimit), Is.True);
            Assert.That(newLimit, Is.EqualTo(oldLimit));
        });

        int CountSpawned(string prototype) =>
            entities.EntityQuery<MetaDataComponent>().Count(metadata => metadata.EntityPrototype?.ID == prototype);

        void ApplyDamage(int amount)
        {
            var prototypes = server.ResolveDependency<IPrototypeManager>();
            var blunt = prototypes.Index<DamageTypePrototype>("Blunt");
            entities.System<DamageableSystem>().TryChangeDamage(seller, new DamageSpecifier(blunt, amount), ignoreResistances: true);
        }
    }

    [Test]
    public async Task SignatureUsesCurrentSoulLimitAndSellsAMindOnce()
    {
        await Pair.CreateTestMap();
        var server = Pair.Server;
        var sellerPlayer = await server.AddDummySession();
        await Pair.RunTicksSync(5);
        EntityUid copiedPda = default;
        EntityUid pdaId = default;
        EntityUid copiedCard = default;
        EntityUid rebirthTemplate = default;
        EntityUid deathBody = default;
        EntityUid deathSpirit = default;
        ushort tickRate = 0;

        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var minds = entities.System<MindSystem>();
            var roles = entities.System<SharedRoleSystem>();
            var devil = entities.System<ADTDevilSystem>();
            var timing = server.ResolveDependency<IGameTiming>();
            var coordinates = Pair.TestMap!.GridCoords;
            var buyerPlayer = Pair.Player!;
            var buyer = entities.SpawnEntity(Human, coordinates);
            var seller = entities.SpawnEntity(Human, coordinates);
            var buyerMind = minds.CreateMind(buyerPlayer.UserId, buyerPlayer.Name);
            var sellerMind = minds.CreateMind(sellerPlayer.UserId, sellerPlayer.Name);
            minds.TransferTo(buyerMind, buyer, mind: buyerMind.Comp);
            minds.TransferTo(sellerMind, seller, mind: sellerMind.Comp);
            server.PlayerMan.SetAttachedEntity(buyerPlayer, buyer);
            server.PlayerMan.SetAttachedEntity(sellerPlayer, seller);
            roles.MindAddRole(buyerMind, DevilRole, buyerMind.Comp);

            var economy = entities.GetComponent<ADTDevilEconomyComponent>(buyerMind);
            Assert.That(economy.Souls, Is.EqualTo(1));
            var resources = entities.GetComponent<ADTDevilResourcesComponent>(buyer);
            Assert.That(resources.Souls, Is.EqualTo(1));
            Assert.That(entities.HasComponent<ADTDevilResourcesComponent>(seller), Is.False);
            var shield = entities.AddComponent<HolyShieldComponent>(seller);
            shield.EndTime = timing.CurTime + TimeSpan.FromSeconds(30);
            List<DevilContractChoice> choices = [new(DevilContractEffect.SummonItem, NetEntity.Invalid, ItemId: "Paper")];
            Assert.That(devil.DescribeContract(buyer, seller, choices, true, "").Lines[0].Cost, Does.Contain("×4"));

            List<DevilContractChoice> tooExpensive = [new(DevilContractEffect.SummonItem, NetEntity.Invalid, ItemId: "FlashlightLantern")];
            Assert.That(devil.SignContract(buyer, seller, tooExpensive), Is.Not.Empty);
            Assert.That(entities.HasComponent<ADTDevilSoulComponent>(sellerMind), Is.False);
            Assert.That(economy.Souls, Is.EqualTo(1));

            Assert.That(devil.SignContract(buyer, seller, choices), Is.Empty);
            Assert.That(economy.Souls, Is.EqualTo(2));
            Assert.That(resources.Souls, Is.EqualTo(2));
            Assert.That(devil.SignContract(buyer, seller, choices), Is.Not.Empty);
            Assert.That(economy.Souls, Is.EqualTo(2));

            var inventory = entities.System<InventorySystem>();
            var cards = entities.System<SharedIdCardSystem>();
            var template = entities.SpawnEntity(Human, coordinates);
            var templateNet = entities.GetNetEntity(template);
            Assert.That(minds.TryGetMind(template, out _, out _), Is.False);
            Assert.That(devil.GetDisguiseTargets(buyer).Any(candidate => candidate.Entity == templateNet), Is.True);
            var card = entities.SpawnEntity(Id, coordinates);
            Assert.That(inventory.TryEquip(template, card, "id", force: true), Is.True);
            Assert.That(cards.TryChangeFullName(card, "Contract Seller"), Is.True);
            var pda = entities.SpawnEntity(Pda, coordinates);
            Assert.That(inventory.TryEquip(template, pda, "belt", force: true), Is.True);
            var containerSystem = entities.System<SharedContainerSystem>();
            var backpack = entities.SpawnEntity("ClothingBackpack", coordinates);
            var held = entities.SpawnEntity("Pen", coordinates);
            var stored = entities.SpawnEntity("Paper", coordinates);
            Assert.That(inventory.TryEquip(buyer, backpack, "back", force: true), Is.True);
            Assert.That(containerSystem.Insert(stored, entities.GetComponent<StorageComponent>(backpack).Container), Is.True);
            Assert.That(entities.System<SharedHandsSystem>().TryPickupAnyHand(buyer, held, checkActionBlocker: false), Is.True);
            Assert.That(devil.TryDisguise(buyer, templateNet), Is.True);
            foreach (var item in new[] { backpack, held, stored })
            {
                Assert.That(containerSystem.TryGetContainingContainer(item, out _), Is.False);
                Assert.That(entities.GetComponent<TransformComponent>(item).Coordinates, Is.EqualTo(coordinates));
            }
            var guise = buyerMind.Comp.OwnedEntity!.Value;
            Assert.That(guise, Is.Not.EqualTo(buyer));
            Assert.That(entities.HasComponent<ADTDevilStatusComponent>(guise), Is.True);
            Assert.That(inventory.TryGetSlotEntity(guise, "id", out var copiedId), Is.True);
            Assert.That(cards.TryGetIdCard(copiedId!.Value, out var copy), Is.True);
            Assert.That(copy.Comp.FullName, Is.EqualTo("Contract Seller"));
            Assert.That(inventory.TryUnequip(guise, "id"), Is.False);
            copiedCard = copy.Owner;
            Assert.That(inventory.TryGetSlotEntity(guise, "belt", out var belt), Is.True);
            copiedPda = belt!.Value;
            var copiedPdaComponent = entities.GetComponent<PdaComponent>(copiedPda);
            pdaId = copiedPdaComponent.ContainedId!.Value;
            Assert.That(pdaId, Is.Not.EqualTo(entities.GetComponent<PdaComponent>(pda).ContainedId));
            Assert.That(copiedPdaComponent.IdSlot.Locked, Is.True);
            Assert.That(copiedPdaComponent.PenSlot.Item, Is.Null);
            Assert.That(inventory.TryUnequip(guise, "belt"), Is.False);
            var language = entities.System<SharedLanguageSystem>();
            Assert.That(language.GetLanguagesKnowledged(guise, LanguageKnowledge.Speak, out var known, out _), Is.True);
            Assert.That(known.Keys, Is.EquivalentTo(server.ResolveDependency<IPrototypeManager>()
                .EnumeratePrototypes<LanguagePrototype>().Select(proto => proto.ID)));
            Assert.That(entities.HasComponent<ShowAntagIconsComponent>(guise), Is.True);
            Assert.That(devil.TryDisguise(guise, entities.GetNetEntity(seller)), Is.False);

            var actions = entities.System<SharedActionsSystem>();
            var disguiseTimer = actions.GetActions(guise)
                .Single(action => entities.GetComponent<MetaDataComponent>(action.Owner).EntityPrototype?.ID == "ADTActionDevilDisguise");
            var initialDisguiseCooldown = disguiseTimer.Comp.Cooldown;
            Assert.That(initialDisguiseCooldown?.End - initialDisguiseCooldown?.Start, Is.EqualTo(TimeSpan.FromMinutes(2)));
            var phase = new ADTDevilPhaseActionEvent();
            entities.EventBus.RaiseLocalEvent(guise, phase);
            Assert.That(phase.Handled, Is.True);
            var spirit = buyerMind.Comp.OwnedEntity!.Value;
            Assert.That(spirit, Is.Not.EqualTo(guise));
            Assert.That(entities.HasComponent<CanMoveInAirComponent>(spirit), Is.True);
            Assert.That(entities.HasComponent<ADTDevilStatusComponent>(spirit), Is.False);
            var phaseResources = entities.GetComponent<ADTDevilResourcesComponent>(spirit);
            Assert.That(phaseResources.Souls, Is.EqualTo(2));
            var observer = entities.SpawnEntity(GameTicker.ObserverPrototypeName, coordinates);
            var phaseVisibility = entities.GetComponent<MetaDataComponent>(spirit).VisibilityMask;
            var observerSight = entities.GetComponent<EyeComponent>(observer).VisibilityMask;
            var crewSight = entities.GetComponent<EyeComponent>(seller).VisibilityMask;
            Assert.That((phaseVisibility & (int) VisibilityFlags.Ghost) != 0, Is.True);
            Assert.That((observerSight & phaseVisibility) == phaseVisibility, Is.True);
            Assert.That((crewSight & phaseVisibility) == phaseVisibility, Is.False);
            var phaseState = entities.GetComponent<PolymorphedEntityComponent>(spirit);
            Assert.That(phaseState.Configuration.Duration, Is.EqualTo(5));
            Assert.That(economy.PhaseReadyAt - timing.CurTime, Is.EqualTo(TimeSpan.FromSeconds(52)));
            Assert.That(entities.System<PolymorphSystem>().Revert(spirit), Is.EqualTo(guise));
            Assert.That(buyerMind.Comp.OwnedEntity, Is.EqualTo(guise));
            Assert.That(entities.GetComponent<PhysicsComponent>(guise).CanCollide, Is.True);
            Assert.That(entities.HasComponent<ADTDevilStatusComponent>(guise), Is.True);
            var returnedDisguise = actions.GetActions(guise)
                .Single(action => entities.GetComponent<MetaDataComponent>(action.Owner).EntityPrototype?.ID == "ADTActionDevilDisguise");
            Assert.That(returnedDisguise.Owner, Is.EqualTo(disguiseTimer.Owner));
            Assert.That(returnedDisguise.Comp.Cooldown?.Start, Is.EqualTo(initialDisguiseCooldown?.Start));
            Assert.That(returnedDisguise.Comp.Cooldown?.End, Is.EqualTo(initialDisguiseCooldown?.End));
            var duringCooldown = new ADTDevilPhaseActionEvent();
            entities.EventBus.RaiseLocalEvent(guise, duringCooldown);
            Assert.That(duringCooldown.Handled, Is.False);
        });

        await RunUntilSynced();
        await Pair.Client.WaitAssertion(() =>
        {
            var client = Pair.Client;
            var resources = client.EntMan.GetComponent<ADTDevilResourcesComponent>(client.AttachedEntity!.Value);
            Assert.That(resources.Souls, Is.EqualTo(2));
            var cache = Pair.Client.ResolveDependency<IResourceCache>();
            var resource = cache.GetResource<RSIResource>(new ResPath("/Textures/ADT/Interface/Devil/devil_jaunt.rsi"));
            Assert.That(resource.RSI.TryGetState("animated", out var state), Is.True);
            Assert.That(state!.RsiDirections, Is.EqualTo(RsiDirectionType.Dir4));
            foreach (var icon in new[] { "contract", "disguise", "phase", "sight", "hearing", "sight_on", "hearing_on" })
            {
                var texture = cache.GetResource<TextureResource>(new ResPath($"/Textures/ADT/Interface/Devil/action_{icon}.png")).Texture;
                Assert.That((texture.Width, texture.Height), Is.EqualTo((32, 32)));
            }
        });

        await AssertDevilIcons(sensesEnabled: true);
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var performer = Pair.Player!.AttachedEntity!.Value;
            var actions = entities.System<SharedActionsSystem>();
            foreach (var action in actions.GetActions(performer))
            {
                switch (entities.GetComponent<MetaDataComponent>(action.Owner).EntityPrototype?.ID)
                {
                    case "ADTActionDevilSight":
                        entities.EventBus.RaiseLocalEvent(performer, new ADTDevilSightActionEvent { Action = action });
                        break;
                    case "ADTActionDevilHearing":
                        entities.EventBus.RaiseLocalEvent(performer, new ADTDevilHearingActionEvent { Action = action });
                        break;
                }
            }
        });
        await RunUntilSynced();
        await AssertDevilIcons(sensesEnabled: false);

        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var devil = Pair.Player!.AttachedEntity!.Value;
            var target = entities.GetNetEntity(devil);
            var console = server.ResolveDependency<IConsoleHost>();
            var resources = entities.GetComponent<ADTDevilResourcesComponent>(devil);
            console.ExecuteCommand($"devilsetsouls {target} 12");
            Assert.That(resources.Souls, Is.EqualTo(12));
            console.ExecuteCommand($"devilsetsouls {target} 3");
            Assert.That(resources.Souls, Is.EqualTo(3));
            console.ExecuteCommand($"devilsetsouls {target} 12");
        });
        await RunUntilSynced();
        await Pair.Client.WaitAssertion(() =>
        {
            var client = Pair.Client;
            var entities = client.EntMan;
            var devil = client.AttachedEntity!.Value;
            var alerts = entities.System<AlertsSystem>();
            var sprites = entities.System<SpriteSystem>();
            var prototypes = client.ResolveDependency<IPrototypeManager>();

            var souls = prototypes.Index(ADTDevilResourcesComponent.SoulsAlert);
            AssertCounter(souls, ["1", "2"]);

            void AssertCounter(AlertPrototype alert, string[] digits)
            {
                Assert.That(alerts.IsShowingAlert(devil, alert.ID), Is.True);
                var view = entities.Spawn(alert.AlertViewEntity);
                var sprite = entities.GetComponent<SpriteComponent>(view);
                sprites.LayerSetSprite((view, sprite), AlertVisualLayers.Base, alert.GetIcon(null));
                var ev = new UpdateAlertSpriteEvent((view, sprite), devil, alert);
                entities.EventBus.RaiseLocalEvent(devil, ref ev);
                for (var i = 0; i < digits.Length; i++)
                {
                    Assert.That(sprites.LayerGetRsiState((view, sprite), i + 1).ToString(), Is.EqualTo(digits[i]));
                    Assert.That(sprites.LayerGetEffectiveRsi((view, sprite), i + 1)!.TryGetState(digits[i], out _), Is.True);
                }
                entities.DeleteEntity(view);
            }
        });

        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var body = Pair.Player!.AttachedEntity!.Value;
            Assert.That(entities.System<BloodstreamSystem>().TryAddToBloodstream(body, new Solution("Holywater", 10)), Is.True);
        });
        await Pair.RunTicksSync(125);
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var body = Pair.Player!.AttachedEntity!.Value;
            Assert.That(entities.GetComponent<DamageableComponent>(body).Damage.DamageDict.GetValueOrDefault("Heat").Float(), Is.GreaterThan(0));
            var minds = entities.System<MindSystem>();
            rebirthTemplate = entities.SpawnEntity(Human, entities.GetComponent<TransformComponent>(body).Coordinates);
            entities.System<MetaDataSystem>().SetEntityName(rebirthTemplate, "Rebirth Crew Member");
            var crewMind = minds.CreateMind(null, "Rebirth Crew Member");
            minds.TransferTo(crewMind, rebirthTemplate, mind: crewMind.Comp);
            entities.System<SharedRoleSystem>().MindAddJobRole(crewMind, crewMind.Comp, silent: true, jobPrototype: "Passenger");
            server.ResolveDependency<IConsoleHost>().ExecuteCommand($"devilsetsouls {entities.GetNetEntity(body)} 1");
            tickRate = server.ResolveDependency<IGameTiming>().TickRate;
            deathBody = body;
            entities.System<MobStateSystem>().ChangeMobState(body, MobState.Dead);
        });
        await Pair.RunTicksSync(3);
        await server.WaitAssertion(() =>
        {
            Assert.That(server.EntMan.EntityExists(copiedPda), Is.False);
            Assert.That(server.EntMan.EntityExists(pdaId), Is.False);
            Assert.That(server.EntMan.EntityExists(copiedCard), Is.False);
            var entities = server.EntMan;
            deathSpirit = Pair.Player!.AttachedEntity!.Value;
            Assert.That(deathSpirit, Is.Not.EqualTo(deathBody));
            Assert.That(entities.GetComponent<PolymorphedEntityComponent>(deathSpirit).Configuration.Duration, Is.EqualTo(10));
            var resources = entities.GetComponent<ADTDevilResourcesComponent>(deathSpirit);
            Assert.That(resources.Souls, Is.EqualTo(0));
        });
        await Pair.RunTicksSync(tickRate * 9);
        await server.WaitAssertion(() => Assert.That(Pair.Player!.AttachedEntity, Is.EqualTo(deathSpirit)));
        for (var tick = 0; tick < tickRate * 2 && Pair.Player!.AttachedEntity == deathSpirit; tick++)
            await Pair.RunTicksSync(1);
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var body = Pair.Player!.AttachedEntity!.Value;
            Assert.That(body, Is.Not.EqualTo(rebirthTemplate));
            Assert.That(body, Is.Not.EqualTo(deathBody));
            Assert.That(entities.GetComponent<MetaDataComponent>(body).EntityName, Is.EqualTo("Rebirth Crew Member"));
            Assert.That(entities.System<MobStateSystem>().IsAlive(body), Is.True);
            var damage = entities.GetComponent<DamageableComponent>(body).Damage;
            Assert.That(damage.GetTotal().Int(), Is.Zero, damage.ToString());
            deathBody = body;
            entities.System<MobStateSystem>().ChangeMobState(body, MobState.Dead);
        });
        await Pair.RunTicksSync(3);
        await server.WaitAssertion(() =>
        {
            Assert.That(Pair.Player!.AttachedEntity, Is.EqualTo(deathBody));
            Assert.That(server.EntMan.System<MobStateSystem>().IsDead(deathBody), Is.True);
        });
    }

    [Test]
    public async Task GhostSignsAndKeepsFreedomWithoutReturningToABody()
    {
        await Pair.CreateTestMap();
        var server = Pair.Server;
        var sellerPlayer = await server.AddDummySession();
        var authorPlayer = Pair.Player!;
        EntityUid original = default;
        EntityUid ghost = default;
        EntityUid sellerMind = default;
        ushort tickRate = 0;

        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var minds = entities.System<MindSystem>();
            var devil = entities.System<ADTDevilSystem>();
            var coords = Pair.TestMap!.GridCoords;
            var author = entities.SpawnEntity(Human, coords);
            original = entities.SpawnEntity(Human, coords);
            var authorMind = minds.CreateMind(authorPlayer.UserId, authorPlayer.Name);
            var seller = minds.CreateMind(sellerPlayer.UserId, sellerPlayer.Name);
            sellerMind = seller.Owner;
            minds.TransferTo(authorMind, author, mind: authorMind.Comp);
            minds.TransferTo(seller, original, mind: seller.Comp);
            server.PlayerMan.SetAttachedEntity(authorPlayer, author);
            server.PlayerMan.SetAttachedEntity(sellerPlayer, original);
            entities.System<SharedRoleSystem>().MindAddRole(authorMind, DevilRole, authorMind.Comp);

            entities.System<MobStateSystem>().ChangeMobState(original, MobState.Dead);
            ghost = entities.System<GhostSystem>().SpawnGhost((sellerMind, seller.Comp), coords, canReturn: true)!.Value;
            Assert.That(seller.Comp.VisitingEntity, Is.EqualTo(ghost));
            var action = new ADTDevilContractActionEvent { Target = ghost };
            entities.EventBus.RaiseLocalEvent(author, action);
            Assert.That(action.Handled, Is.True);

            List<DevilContractChoice> choices = [new(DevilContractEffect.SummonItem, NetEntity.Invalid, ItemId: "Paper")];
            var draft = devil.DescribeContract(author, ghost, choices, draft: true, "");
            Assert.That(draft.SelectedSeller.Entity, Is.EqualTo(entities.GetNetEntity(ghost)));
            Assert.That(draft.SelectedSeller.CanOffer, Is.True);
            Assert.That(devil.OfferContract(author, ghost, choices), Is.Empty);
            var paper = entities.EntityQuery<ADTDevilContractPaperComponent>().Single().Owner;
            var paperSystem = entities.System<Content.Shared.Paper.PaperSystem>();
            var document = (paper, entities.GetComponent<Content.Shared.Paper.PaperComponent>(paper));
            Assert.That(entities.HasComponent<ADTDevilSoulSoldComponent>(original), Is.False);
            Assert.That(paperSystem.TrySign(document, author), Is.False);
            Assert.That(paperSystem.TrySign(document, ghost), Is.True);
            Assert.That(entities.EntityExists(paper), Is.False);
            Assert.That(entities.HasComponent<ADTDevilSoulSoldComponent>(original), Is.True);
            Assert.That(entities.HasComponent<ADTDevilSoulSoldComponent>(ghost), Is.True);
            Assert.That(entities.HasComponent<StatusIconComponent>(ghost), Is.True);
            Assert.That(devil.IsSoulClaimed(sellerMind), Is.False);
            tickRate = server.ResolveDependency<IGameTiming>().TickRate;
        });

        await Pair.RunTicksSync(tickRate * 6);
        await server.WaitAssertion(() =>
            Assert.That(server.EntMan.System<ADTDevilSystem>().IsSoulClaimed(sellerMind), Is.False));

        await Pair.RunTicksSync(tickRate);
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var devil = entities.System<ADTDevilSystem>();
            var minds = entities.System<MindSystem>();
            Assert.That(devil.IsSoulClaimed(sellerMind), Is.True);
            Assert.That(sellerPlayer.AttachedEntity, Is.EqualTo(ghost));
            Assert.That(entities.GetComponent<GhostComponent>(ghost).CanReturnToBody, Is.False);
            Assert.That(entities.HasComponent<FollowerComponent>(ghost), Is.False);
            Assert.That(entities.System<GhostSystem>().CanGhostWarp(sellerPlayer, out _), Is.True);

            var copy = entities.SpawnEntity(Human, Pair.TestMap!.GridCoords);
            entities.System<MobStateSystem>().ChangeMobState(original, MobState.Alive);
            minds.TransferTo(sellerMind, original, ghostCheckOverride: true);
            minds.TransferTo(sellerMind, copy, ghostCheckOverride: true);
            Assert.That(minds.TryGetMind(original, out _, out _), Is.False);
            Assert.That(minds.TryGetMind(copy, out _, out _), Is.False);
            Assert.That(sellerPlayer.AttachedEntity, Is.EqualTo(ghost));
        });
    }

    [Test]
    public async Task SoulSaleFollowsEntityAndVisualEffectsExpire()
    {
        await Pair.CreateTestMap();
        var server = Pair.Server;
        var sellerPlayer = await server.AddDummySession();
        var replacementPlayer = await server.AddDummySession();
        var authorPlayer = Pair.Player!;
        EntityUid original = default;

        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var minds = entities.System<MindSystem>();
            var devil = entities.System<ADTDevilSystem>();
            var coords = Pair.TestMap!.GridCoords;
            var author = entities.SpawnEntity(Human, coords);
            original = entities.SpawnEntity(Human, coords);
            var nextBody = entities.SpawnEntity(Human, coords);
            var authorMind = minds.CreateMind(authorPlayer.UserId, authorPlayer.Name);
            var seller = minds.CreateMind(sellerPlayer.UserId, sellerPlayer.Name);
            minds.TransferTo(authorMind, author, mind: authorMind.Comp);
            minds.TransferTo(seller, original, mind: seller.Comp);
            server.PlayerMan.SetAttachedEntity(authorPlayer, author);
            server.PlayerMan.SetAttachedEntity(sellerPlayer, original);
            entities.System<SharedRoleSystem>().MindAddRole(authorMind, DevilRole, authorMind.Comp);
            List<DevilContractChoice> terms = [new(DevilContractEffect.Sparks, NetEntity.Invalid)];
            Assert.That(devil.SignContract(author, original, terms), Is.Empty);
            Assert.That(devil.SignContract(author, original, terms), Is.Not.Empty);
            Assert.That(entities.EntityQuery<MetaDataComponent>().Count(meta => meta.EntityPrototype?.ID == "EffectSparks"), Is.EqualTo(1));

            minds.TransferTo(seller, nextBody, mind: seller.Comp);
            Assert.That(devil.SignContract(author, nextBody, terms), Is.Empty);
            Assert.That(entities.HasComponent<ADTDevilSoulSoldComponent>(nextBody), Is.True);
            Assert.That(entities.HasComponent<ADTDevilSoulSoldComponent>(original), Is.True);
            var replacement = minds.CreateMind(replacementPlayer.UserId, replacementPlayer.Name);
            minds.TransferTo(replacement, original, mind: replacement.Comp);
            server.PlayerMan.SetAttachedEntity(replacementPlayer, original);
            Assert.That(devil.SignContract(author, original, terms), Is.Not.Empty);
        });
        await Pair.RunTicksSync(75);
        await server.WaitAssertion(() =>
        {
            Assert.That(server.EntMan.EntityQuery<MetaDataComponent>().Any(meta => meta.EntityPrototype?.ID == "EffectSparks"), Is.False);
            Assert.That(server.EntMan.HasComponent<ADTDevilSoulSoldComponent>(original), Is.True);
        });
    }

    [Test]
    public async Task BodyContractChangesSpeedBreathingTemperatureAndAnatomy()
    {
        await Pair.CreateTestMap();
        var server = Pair.Server;
        var sellerPlayer = await server.AddDummySession();
        var authorPlayer = Pair.Player!;
        EntityUid modifiedSeller = default;

        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var minds = entities.System<MindSystem>();
            var devil = entities.System<ADTDevilSystem>();
            var coords = Pair.TestMap!.GridCoords;
            var author = entities.SpawnEntity(Human, coords);
            var seller = modifiedSeller = entities.SpawnEntity(Human, coords);
            var authorMind = minds.CreateMind(authorPlayer.UserId, authorPlayer.Name);
            var sellerMind = minds.CreateMind(sellerPlayer.UserId, sellerPlayer.Name);
            minds.TransferTo(authorMind, author, mind: authorMind.Comp);
            minds.TransferTo(sellerMind, seller, mind: sellerMind.Comp);
            server.PlayerMan.SetAttachedEntity(authorPlayer, author);
            server.PlayerMan.SetAttachedEntity(sellerPlayer, seller);
            entities.System<SharedRoleSystem>().MindAddRole(authorMind, DevilRole, authorMind.Comp);
            var console = server.ResolveDependency<IConsoleHost>();
            console.ExecuteCommand($"devilsetsouls {entities.GetNetEntity(author)} 12");

            var body = entities.System<BodySystem>();
            var foot = body.EnumerateOrgans<OrganComponent>(seller)
                .Single(organ => organ.Comp1.Category?.Id == "FootLeft").Owner;
            entities.DeleteEntity(foot);
            var respiration = entities.System<RespiratorSystem>();
            var oxygen = new GasMixture();
            oxygen.AdjustMoles(Gas.Oxygen, 10f);
            var nitrogen = new GasMixture();
            nitrogen.AdjustMoles(Gas.Nitrogen, 10f);
            Assert.That(respiration.CanMetabolizeInhaledAir(seller, oxygen), Is.True);
            Assert.That(respiration.CanMetabolizeInhaledAir(seller, nitrogen), Is.False);
            Assert.That(devil.ValidateChoice(author, seller, Change(DevilBodyChangeKind.Walk, -50, 5)), Is.True);
            Assert.That(devil.ValidateChoice(author, seller, Change(DevilBodyChangeKind.Walk, 50, 5)), Is.True);
            Assert.That(devil.ValidateChoice(author, seller, Change(DevilBodyChangeKind.Cold, -100, 5)), Is.True);
            Assert.That(devil.ValidateChoice(author, seller, Change(DevilBodyChangeKind.Heat, 100, 5)), Is.True);
            Assert.That(devil.ValidateChoice(author, seller, Change(DevilBodyChangeKind.Walk, 55, 5)), Is.False);
            Assert.That(devil.ValidateChoice(author, seller, Change(DevilBodyChangeKind.Heat, -105, 5)), Is.False);
            Assert.That(devil.ValidateChoice(author, seller, Change(DevilBodyChangeKind.RestoreOrgan, 0, 0, "Brain")), Is.False);

            List<DevilContractChoice> terms =
            [
                Change(DevilBodyChangeKind.Walk, 15, 5),
                Change(DevilBodyChangeKind.Sprint, 10, 5),
                Change(DevilBodyChangeKind.Cold, -20, 5),
                Change(DevilBodyChangeKind.DualBreathing, 0, 5),
                Change(DevilBodyChangeKind.RestoreOrgan, 0, 0, "FootLeft"),
                Change(DevilBodyChangeKind.Acceleration, 20, 5),
                Change(DevilBodyChangeKind.Bleeding, -20, 5),
                Change(DevilBodyChangeKind.BluntDamage, -20, 5),
            ];
            Assert.That(devil.SignContract(author, seller, terms), Is.Empty);
            Assert.That(entities.GetComponent<ADTDevilEconomyComponent>(authorMind).Souls, Is.EqualTo(13));
            Assert.That(body.EnumerateOrgans<OrganComponent>(seller).Any(organ => organ.Comp1.Category?.Id == "FootLeft"), Is.True);
            Assert.That(respiration.CanMetabolizeInhaledAir(seller, oxygen), Is.True);
            Assert.That(respiration.CanMetabolizeInhaledAir(seller, nitrogen), Is.True);

            var movement = new Content.Shared.Movement.Systems.RefreshMovementSpeedModifiersEvent();
            entities.EventBus.RaiseLocalEvent(seller, movement);
            Assert.That(movement.WalkSpeedModifier, Is.EqualTo(1.15f).Within(0.001f));
            Assert.That(movement.SprintSpeedModifier, Is.EqualTo(1.1f).Within(0.001f));

            var thresholds = new TemperatureThresholdsEvent(260, 360);
            entities.EventBus.RaiseLocalEvent(seller, ref thresholds);
            Assert.That((thresholds.Cold, thresholds.Heat), Is.EqualTo((240f, 360f)));
            var adaptation = entities.GetComponent<ADTDevilBodyAdaptationComponent>(seller);
            Assert.That(DevilBodyChanges.FormatAmount(DevilBodyChangeKind.Cold, -5), Is.EqualTo("−5 K"));
            Assert.That(DevilBodyChanges.FormatAmount(DevilBodyChangeKind.Heat, 5), Is.EqualTo("+5 K"));
            var acceleration = new Content.Shared.Movement.Systems.RefreshFrictionModifiersEvent { Acceleration = 20 };
            entities.EventBus.RaiseLocalEvent(seller, ref acceleration);
            Assert.That(acceleration.Acceleration, Is.EqualTo(24f).Within(0.001f));
            var bleed = new Content.Shared.Body.Events.BleedModifierEvent(5, 1);
            entities.EventBus.RaiseLocalEvent(seller, ref bleed);
            Assert.That((bleed.BleedAmount, bleed.BleedReductionAmount), Is.EqualTo((4f, 1f)));
            var block = new DamageModifyEvent(new DamageSpecifier(server.ResolveDependency<IPrototypeManager>()
                .Index<DamageTypePrototype>("Blunt"), 10));
            entities.EventBus.RaiseLocalEvent(seller, block);
            Assert.That(block.Damage.GetTotal(), Is.EqualTo(Content.Shared.FixedPoint.FixedPoint2.New(8)));
            adaptation.ModifierExpiry[DevilBodyChangeKind.Acceleration] = server.ResolveDependency<IGameTiming>().CurTime;

            adaptation.Breathing = DevilBodyChangeKind.Nitrogen;
            Assert.That(respiration.CanMetabolizeInhaledAir(seller, nitrogen), Is.True);
            Assert.That(respiration.CanMetabolizeInhaledAir(seller, oxygen), Is.False);

            adaptation.BreathingUntil = adaptation.ColdUntil = server.ResolveDependency<IGameTiming>().CurTime;
            Assert.That(respiration.CanMetabolizeInhaledAir(seller, oxygen), Is.True);
            Assert.That(respiration.CanMetabolizeInhaledAir(seller, nitrogen), Is.False);
            thresholds = new TemperatureThresholdsEvent(260, 360);
            entities.EventBus.RaiseLocalEvent(seller, ref thresholds);
            Assert.That(thresholds.Cold, Is.EqualTo(260));
        });

        await Pair.RunTicksSync(75);
        await server.WaitAssertion(() =>
        {
            var modifiers = server.EntMan.System<DevilBodyModifierSystem>();
            Assert.That(modifiers.Get(modifiedSeller, DevilBodyChangeKind.Acceleration), Is.EqualTo(1f));
            Assert.That(modifiers.Get(modifiedSeller, DevilBodyChangeKind.Bleeding), Is.EqualTo(0.8f));
        });

        static DevilContractChoice Change(DevilBodyChangeKind kind, int amount, int minutes, string? organ = null) =>
            new(DevilContractEffect.BodyChange, NetEntity.Invalid, BodyChange: new DevilBodyChange(kind, amount, minutes, organ));
    }

    [Test]
    public async Task SmokeAndPolymorphExpireAfterContractExecution()
    {
        await Pair.CreateTestMap();
        var server = Pair.Server;
        var sellerPlayer = await server.AddDummySession();
        var authorPlayer = Pair.Player!;
        EntityUid original = default;
        EntityUid transformed = default;
        EntityUid smoke = default;
        ushort tickRate = 0;

        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var minds = entities.System<MindSystem>();
            var coords = Pair.TestMap!.GridCoords;
            var author = entities.SpawnEntity(Human, coords);
            original = entities.SpawnEntity(Human, coords);
            var authorMind = minds.CreateMind(authorPlayer.UserId, authorPlayer.Name);
            var sellerMind = minds.CreateMind(sellerPlayer.UserId, sellerPlayer.Name);
            minds.TransferTo(authorMind, author, mind: authorMind.Comp);
            minds.TransferTo(sellerMind, original, mind: sellerMind.Comp);
            server.PlayerMan.SetAttachedEntity(authorPlayer, author);
            server.PlayerMan.SetAttachedEntity(sellerPlayer, original);
            entities.System<SharedRoleSystem>().MindAddRole(authorMind, DevilRole, authorMind.Comp);
            server.ResolveDependency<IConsoleHost>().ExecuteCommand($"devilsetsouls {entities.GetNetEntity(author)} 5");

            List<DevilContractChoice> choices =
            [
                new(DevilContractEffect.ChronoSlow, NetEntity.Invalid),
                new(DevilContractEffect.MouseForm, NetEntity.Invalid),
                new(DevilContractEffect.SmokeCloud, NetEntity.Invalid),
            ];
            var statuses = entities.System<Content.Shared.StatusEffectNew.StatusEffectsSystem>();
            Assert.That(statuses.TryGetStatusEffect(original, "ADTDevilContractSlow", out _), Is.False);
            Assert.That(entities.System<ADTDevilSystem>().SignContract(author, original, choices), Is.Empty);
            Assert.That(statuses.TryGetStatusEffect(original, "ADTDevilContractSlow", out _), Is.True);
            smoke = entities.EntityQuery<MetaDataComponent>().Single(meta => meta.EntityPrototype?.ID == "ADTDevilContractSmoke").Owner;
            transformed = sellerPlayer.AttachedEntity!.Value;
            Assert.That(entities.GetComponent<MetaDataComponent>(transformed).EntityPrototype?.ID, Is.EqualTo("MobMouse"));
            Assert.That(entities.GetComponent<PolymorphedEntityComponent>(transformed).Configuration.Duration, Is.EqualTo(8));
            tickRate = server.ResolveDependency<IGameTiming>().TickRate;
        });

        await Pair.RunTicksSync(tickRate * 9);
        await server.WaitAssertion(() =>
        {
            Assert.That(server.EntMan.EntityExists(smoke), Is.False);
            Assert.That(server.EntMan.EntityExists(transformed), Is.False);
            Assert.That(sellerPlayer.AttachedEntity, Is.EqualTo(original));
        });
    }

    [Test]
    public async Task CancellationRemovesPendingTermsAndAppliedGrants()
    {
        await Pair.CreateTestMap();
        var server = Pair.Server;
        var sellerPlayer = await server.AddDummySession();
        var otherPlayer = await server.AddDummySession();
        EntityUid summoned = default;
        EntityUid subject = default;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var minds = entities.System<MindSystem>();
            var devil = entities.System<ADTDevilSystem>();
            var coords = Pair.TestMap!.GridCoords;
            var author = entities.SpawnEntity(Human, coords);
            var seller = entities.SpawnEntity(Human, coords);
            subject = seller;
            var other = entities.SpawnEntity(Human, coords);
            var authorMind = minds.CreateMind(Pair.Player!.UserId, Pair.Player.Name);
            var sellerMind = minds.CreateMind(sellerPlayer.UserId, sellerPlayer.Name);
            var otherMind = minds.CreateMind(otherPlayer.UserId, otherPlayer.Name);
            minds.TransferTo(authorMind, author, mind: authorMind.Comp);
            minds.TransferTo(sellerMind, seller, mind: sellerMind.Comp);
            minds.TransferTo(otherMind, other, mind: otherMind.Comp);
            server.PlayerMan.SetAttachedEntity(Pair.Player, author);
            server.PlayerMan.SetAttachedEntity(sellerPlayer, seller);
            server.PlayerMan.SetAttachedEntity(otherPlayer, other);
            entities.System<SharedRoleSystem>().MindAddRole(authorMind, DevilRole, authorMind.Comp);
            server.ResolveDependency<IConsoleHost>().ExecuteCommand($"devilsetsouls {entities.GetNetEntity(author)} 10");

            Assert.That(devil.SignContract(author, seller,
            [
                new(DevilContractEffect.SummonItem, NetEntity.Invalid, ItemId: "Paper"),
                new(DevilContractEffect.Love, NetEntity.Invalid, RelationshipTarget: entities.GetNetEntity(other)),
                new(DevilContractEffect.ChronoSlow, NetEntity.Invalid),
                new(DevilContractEffect.SmokeCloud, NetEntity.Invalid, DevilContractTrigger.Delay, 60),
            ]), Is.Empty);
            var grants = entities.GetComponent<ADTDevilContractGrantsComponent>(seller);
            summoned = grants.Items.Single(item => entities.GetComponent<MetaDataComponent>(item).EntityPrototype?.ID == "Paper");
            var sale = entities.GetComponent<ADTDevilSoulComponent>(entities.GetComponent<ADTDevilSoulSoldComponent>(seller).Contract);
            Assert.That(sale.PendingTerms, Has.Count.EqualTo(1));
            Assert.That(entities.HasComponent<ADTDevilRelationshipComponent>(seller), Is.True);

            Assert.That(devil.SignContract(author, other,
                [new(DevilContractEffect.CancelContracts, entities.GetNetEntity(seller))]), Is.Empty);
            Assert.That(sale.PendingTerms, Is.Empty);
            Assert.That(entities.HasComponent<ADTDevilRelationshipComponent>(seller), Is.False);
        });

        await Pair.RunTicksSync(3);
        await server.WaitAssertion(() =>
        {
            Assert.That(server.EntMan.EntityExists(summoned), Is.False);
            var statuses = server.EntMan.System<Content.Shared.StatusEffectNew.StatusEffectsSystem>();
            Assert.That(statuses.TryGetStatusEffect(subject, "ADTDevilContractSlow", out _), Is.False);
        });
    }

    private async Task AssertDevilIcons(bool sensesEnabled)
    {
        await Pair.Client.WaitAssertion(() =>
        {
            var client = Pair.Client;
            var entities = client.EntMan;
            var actions = entities.System<SharedActionsSystem>();
            var sprites = entities.System<SpriteSystem>();
            var devilActions = actions.GetActions(client.AttachedEntity!.Value)
                .Where(action => entities.GetComponent<MetaDataComponent>(action.Owner).EntityPrototype?.ID
                    .StartsWith("ADTActionDevil", StringComparison.Ordinal) == true)
                .ToArray();
            Assert.That(devilActions, Has.Length.EqualTo(5));
            foreach (var action in devilActions)
            {
                var sprite = entities.GetComponent<SpriteComponent>(action.Owner);
                var prototype = entities.GetComponent<MetaDataComponent>(action.Owner).EntityPrototype!.ID;
                var isSense = prototype is "ADTActionDevilSight" or "ADTActionDevilHearing";
                var active = isSense && sensesEnabled;
                Assert.That(action.Comp.Toggled, Is.EqualTo(active), prototype);
                Assert.That(sprites.TryGetLayer((action.Owner, sprite), ActionVisuals.Icon, out var normal, false), Is.True, prototype);
                Assert.That(normal!.Blank, Is.False, prototype);
                Assert.That(normal.Visible, Is.EqualTo(!active), prototype);
                if (isSense)
                {
                    Assert.That(sprites.TryGetLayer((action.Owner, sprite), ActionVisuals.IconToggled, out var toggled, false), Is.True, prototype);
                    Assert.That(toggled!.Blank, Is.False, prototype);
                    Assert.That(toggled.Visible, Is.EqualTo(active), prototype);
                }
            }
        });
    }
}
