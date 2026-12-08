using System.Linq;
using Content.Client.StatusIcon;
using DevilContractItemPicker = Content.Client.ADT.Devil.DevilContractItemPicker;
using Content.Client.UserInterface.Systems.Chat;
using Content.IntegrationTests.Fixtures;
using Content.Server.Administration;
using Content.Server.ADT.Devil;
using Content.Server.Administration.Managers;
using Content.Server.EUI;
using Content.Server.GameTicking;
using Content.Server.Mind;
using Content.Shared.ADT.Devil;
using Content.Shared.ADT.SpawnMenu;
using Content.Shared.Administration;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Roles;
using Content.Shared.StatusIcon;
using Content.Shared.Verbs;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Client.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.Administration;

public sealed class PlayerPanelDevilTest : GameTest
{
    public override PoolSettings PoolSettings => new()
    {
        Connected = true,
        Dirty = true,
        DummyTicker = false,
    };

    [Test]
    public async Task AdminCanAssignDevilOnlyOnce()
    {
        await Pair.CreateTestMap();
        var server = Pair.Server;
        var afkPlayer = await server.AddDummySession();
        await Pair.RunTicksSync(5);
        var entities = server.ResolveDependency<IEntityManager>();
        var admins = server.ResolveDependency<IAdminManager>();
        var euis = server.ResolveDependency<EuiManager>();
        var briefing = string.Empty;
        var previousBriefings = 0;

        await RunUntilSynced();
        await Pair.Client.WaitAssertion(() =>
        {
            briefing = Loc.GetString("adt-devil-role-briefing");
            var chat = Pair.Client.ResolveDependency<IUserInterfaceManager>().GetUIController<ChatUIController>();
            previousBriefings = chat.History.Count(entry => entry.Msg.Message == briefing);
        });

        await server.WaitAssertion(() =>
        {
            var session = Pair.Player!;
            admins.PromoteHost(session);
            Assert.That(admins.HasAdminFlag(session, AdminFlags.Fun), Is.True);

            var minds = entities.System<MindSystem>();
            var roles = entities.System<SharedRoleSystem>();
            var character = entities.SpawnEntity("MobHuman", Pair.TestMap!.GridCoords);
            var mind = minds.CreateMind(session.UserId, "Devil test character");
            minds.TransferTo(mind, character, mind: mind.Comp);
            server.PlayerMan.SetAttachedEntity(session, character);

            var verbs = entities.System<SharedVerbSystem>().GetLocalVerbs(character, character, typeof(Verb), force: true);
            var devilVerb = verbs.Single(verb => verb.Category == VerbCategory.Antag &&
                verb.Text == Loc.GetString("player-panel-make-devil"));
            Assert.That(devilVerb.Icon, Is.Not.Null);
            devilVerb.Act!.Invoke();

            var spawnedHuman = entities.SpawnEntity("MobHuman", Pair.TestMap.GridCoords);
            Assert.That(entities.HasComponent<ADTDevilStatusComponent>(spawnedHuman), Is.False);
            Assert.That(minds.TryGetMind(spawnedHuman, out _, out _), Is.False);
            minds.ControlMob(session.UserId, spawnedHuman);
            Assert.That(session.AttachedEntity, Is.EqualTo(spawnedHuman));
            Assert.That(mind.Comp.OwnedEntity, Is.EqualTo(character));
            Assert.That(entities.HasComponent<ADTDevilStatusComponent>(spawnedHuman), Is.False);
            Assert.That(entities.HasComponent<ADTDevilResourcesComponent>(spawnedHuman), Is.False);
            Assert.That(entities.HasComponent<ADTDevilStatusComponent>(character), Is.True);
            minds.ControlMob(session.UserId, character);
            Assert.That(session.AttachedEntity, Is.EqualTo(character));

            minds.TransferTo(mind, spawnedHuman, mind: mind.Comp);
            Assert.That(entities.HasComponent<ADTDevilStatusComponent>(character), Is.False);
            Assert.That(entities.HasComponent<ADTDevilStatusComponent>(spawnedHuman), Is.True);
            minds.TransferTo(mind, character, mind: mind.Comp);
            Assert.That(entities.HasComponent<ADTDevilStatusComponent>(spawnedHuman), Is.False);

            var panel = new PlayerPanelEui(new LocatedPlayerData(session.UserId, null, null, session.Name, null, []));
            euis.OpenEui(panel, session);
            panel.HandleMessage(new PlayerPanelMakeDevilMessage());

            var devilRoles = roles.MindGetAllRoleInfo((mind.Owner, mind.Comp))
                .Where(role => role.Prototype == "ADTDevil")
                .ToArray();
            Assert.That(devilRoles, Has.Length.EqualTo(1));
            Assert.That(devilRoles[0].Antagonist, Is.True);
            panel.Close();

            var devil = entities.System<ADTDevilSystem>();
            var draftTerm = new DevilContractChoice(DevilContractEffect.SummonItem, NetEntity.Invalid,
                DevilContractTrigger.Delay, 5, ItemId: "Paper");
            Assert.That(devil.ValidateChoice(character, EntityUid.Invalid, draftTerm), Is.True);
            var draft = devil.DescribeContract(character, EntityUid.Invalid, [draftTerm], true, "");
            Assert.That(draft.SelectedSeller.Entity, Is.EqualTo(NetEntity.Invalid));
            Assert.That(draft.Lines, Has.Length.EqualTo(1));
            var prototypes = server.ResolveDependency<IPrototypeManager>();
            var catalog = prototypes.EnumeratePrototypes<EntityPrototype>().Where(DevilContractCatalog.IsEligible).ToArray();
            var index = new ADTEntitySpawnIndex();
            index.Rebuild(null);
            var restricted = index.Entries.First(entry => entry.ServiceCategory != null && DevilContractCatalog.IsEligible(entry.Prototype));
            Assert.That(devil.ValidateChoice(character, EntityUid.Invalid, draftTerm with { ItemId = restricted.Prototype.ID }), Is.False);
            Assert.That(catalog.Length, Is.GreaterThan(1000));
            Assert.That(DevilContractCatalog.GetPrice(catalog.Single(item => item.ID == "Paper")), Is.EqualTo(0.1m));
            Assert.That(DevilContractCatalog.GetPrice(catalog.Single(item => item.ID == "WeaponPistolMk58")), Is.GreaterThan(1m));
            foreach (var id in new[] { "WallSolid", "MobHuman", "MobMonkey" })
                Assert.That(devil.ValidateChoice(character, EntityUid.Invalid, draftTerm with { ItemId = id }), Is.False, id);
            Assert.That(devil.ValidateChoice(character, EntityUid.Invalid, draftTerm with { ItemId = "WeaponPistolMk58" }), Is.True);

            entities.System<GameTicker>().SetGamePreset("sandbox");
            entities.System<MobStateSystem>().ChangeMobState(spawnedHuman, MobState.Critical);
            var npcTerm = draftTerm with { Trigger = DevilContractTrigger.Signing, Threshold = 0 };
            Assert.That(devil.SignContract(character, spawnedHuman, [npcTerm]), Is.Not.Empty);
            var paperBefore = entities.EntityQuery<MetaDataComponent>().Count(metadata => metadata.EntityPrototype?.ID == "Paper");
            var physicalDraft = new ADTDevilContractEui(devil, character, spawnedHuman, [npcTerm], true);
            euis.OpenEui(physicalDraft, session);
            Assert.That(((DevilContractState) physicalDraft.GetNewState()).SelectedSeller.CanOffer, Is.True);
            physicalDraft.HandleMessage(new DevilContractOffer());
            Assert.That(physicalDraft.IsShutDown, Is.True);
            var scroll = entities.EntityQuery<ADTDevilContractPaperComponent>().Single().Owner;
            Assert.That(entities.GetComponent<TransformComponent>(scroll).ParentUid, Is.EqualTo(Pair.TestMap.Grid.Owner));
            Assert.That(entities.EntityQuery<MetaDataComponent>().Count(metadata => metadata.EntityPrototype?.ID == "Paper"),
                Is.EqualTo(paperBefore));
            var scrollVerbs = entities.System<SharedVerbSystem>().GetLocalVerbs(scroll, character, typeof(InteractionVerb));
            var signScroll = scrollVerbs.Single(verb => verb.Text == Loc.GetString("adt-devil-contract-paper-test-sign"));
            signScroll.Act!.Invoke();
            Assert.That(entities.EntityExists(scroll), Is.False);

            var testOffer = new ADTDevilContractEui(devil, character, spawnedHuman, [npcTerm], true);
            euis.OpenEui(testOffer, session);
            Assert.That(testOffer.IsShutDown, Is.False);
            Assert.That(minds.TryGetMind(spawnedHuman, out _, out _), Is.False);
            Assert.That(entities.EntityQuery<MetaDataComponent>().Count(metadata => metadata.EntityPrototype?.ID == "Paper"),
                Is.EqualTo(paperBefore + 1));
            var resources = entities.GetComponent<ADTDevilResourcesComponent>(character);
            Assert.That(resources.Souls, Is.EqualTo(2));

            testOffer.HandleMessage(new DevilContractOffer());
            Assert.That(resources.Souls, Is.EqualTo(2));
            Assert.That(((DevilContractState) testOffer.GetNewState()).Warning,
                Is.EqualTo(Loc.GetString("adt-devil-contract-soul-sold")));
            testOffer.Close();

            var afkBody = entities.SpawnEntity("MobHuman", Pair.TestMap.GridCoords);
            var afkMind = minds.CreateMind(afkPlayer.UserId, afkPlayer.Name);
            minds.TransferTo(afkMind, afkBody, mind: afkMind.Comp);
            server.PlayerMan.SetAttachedEntity(afkPlayer, afkBody);
            entities.System<MobStateSystem>().ChangeMobState(afkBody, MobState.Critical);
            var afkOffer = new ADTDevilContractEui(devil, character, afkBody, [npcTerm], true);
            euis.OpenEui(afkOffer, session);
            Assert.That(devil.OfferContract(character, afkBody, [npcTerm]), Is.Empty);
            SignPhysicalScroll();
            Assert.That(resources.Souls, Is.EqualTo(3));
            Assert.That(entities.EntityQuery<MetaDataComponent>().Count(metadata => metadata.EntityPrototype?.ID == "Paper"),
                Is.EqualTo(paperBefore + 2));
            Assert.That(entities.HasComponent<ADTDevilSoulComponent>(afkMind.Owner), Is.False);
            var afkDraft = (DevilContractState) afkOffer.GetNewState();
            Assert.That(afkDraft.Warning, Is.Empty);
            var sellerOptions = afkDraft.SelectedSeller;
            Assert.That((sellerOptions.CanOffer, sellerOptions.CanTest, sellerOptions.TestInProgress),
                Is.EqualTo((false, false, false)));

            var delayedBody = entities.SpawnEntity("MobHuman", Pair.TestMap.GridCoords);
            var delayed = new ADTDevilContractEui(devil, character, delayedBody, [draftTerm], true);
            euis.OpenEui(delayed, session);
            Assert.That(devil.OfferContract(character, delayedBody, [draftTerm]), Is.Empty);
            SignPhysicalScroll();
            var pending = (DevilContractState) delayed.GetNewState();
            Assert.That(pending.SelectedSeller.CanCancelTest, Is.True);
            Assert.That(resources.Souls, Is.EqualTo(4));
            Assert.That(devil.CancelTestContract(character, delayedBody), Is.EqualTo(Loc.GetString("adt-devil-contract-test-cancelled")));
            Assert.That(resources.Souls, Is.EqualTo(4));
            Assert.That(((DevilContractState) delayed.GetNewState()).SelectedSeller.TestInProgress, Is.False);
            delayed.Close();

            var unsold = entities.SpawnEntity("MobHuman", Pair.TestMap.GridCoords);
            var action = new ADTDevilContractActionEvent { Target = unsold };
            entities.EventBus.RaiseLocalEvent(character, action);
            Assert.That(action.Handled, Is.True);

            void SignPhysicalScroll()
            {
                var document = entities.EntityQuery<ADTDevilContractPaperComponent>().Single().Owner;
                var verbs = entities.System<SharedVerbSystem>().GetLocalVerbs(document, character, typeof(InteractionVerb));
                verbs.Single(verb => verb.Text == Loc.GetString("adt-devil-contract-paper-test-sign")).Act!.Invoke();
            }
        });

        await RunUntilSynced();
        await Pair.Client.WaitAssertion(() =>
        {
            var ui = Pair.Client.ResolveDependency<IUserInterfaceManager>();
            var windows = ui.WindowRoot.Children.OfType<DefaultWindow>()
                .Where(window => window.IsOpen && window.Title == Loc.GetString("adt-devil-contract-title"))
                .ToArray();
            Assert.That(windows, Has.Length.EqualTo(2));
            Assert.That(windows.Any(window => HasLabel(window, Loc.GetString("adt-devil-contract-offer"))), Is.True);
            Assert.That(windows.Any(window => HasLabel(window, Loc.GetString("adt-devil-contract-test-offer"))), Is.False);
            Assert.That(windows.Any(window => HasLabel(window, Loc.GetString("adt-devil-contract-trigger-label"))), Is.True);
            Assert.That(windows.Any(window => HasLabel(window, Loc.GetString("adt-devil-contract-type-label"))), Is.True);
            Assert.That(windows.Any(window => HasLabel(window, Loc.GetString("adt-devil-contract-catalog-choose"))), Is.True);
            using var picker = new DevilContractItemPicker(_ => { });
            Assert.That(picker.IsOpen, Is.False);
            using var effects = new Content.Client.ADT.Devil.DevilContractCardPicker(DevilContractEffectType.Effect, _ => { });
            using var punishments = new Content.Client.ADT.Devil.DevilContractCardPicker(DevilContractEffectType.Punishment, _ => { });
            Assert.That(HasLabel(effects, Loc.GetString("adt-devil-effect-bell")), Is.True);
            Assert.That(HasLabel(effects, Loc.GetString("adt-devil-effect-electrocute")), Is.False);
            Assert.That(HasLabel(punishments, Loc.GetString("adt-devil-effect-electrocute")), Is.True);
            var chat = ui.GetUIController<ChatUIController>();
            Assert.That(chat.History.Count(entry => entry.Msg.Message == briefing), Is.EqualTo(previousBriefings + 1));

            var character = Pair.Client.AttachedEntity!.Value;
            var icons = Pair.Client.EntMan.System<StatusIconSystem>();
            var devilIcon = icons.GetStatusIcons(character).OfType<FactionIconPrototype>()
                .Single(icon => icon.ID == "ADTDevilFaction");
            Assert.That(devilIcon.LocationPreference, Is.EqualTo(StatusIconLocationPreference.Left));
            Assert.That(icons.IsVisible((character, Pair.Client.EntMan.GetComponent<MetaDataComponent>(character)), devilIcon), Is.True);
            var texture = Pair.Client.EntMan.System<SpriteSystem>().Frame0(devilIcon.Icon);
            Assert.That((texture.Width, texture.Height), Is.EqualTo((8, 8)));
        });
    }

    private static bool HasLabel(Control control, string text)
    {
        return (control is Label label && label.Text == text) || control.Children.Any(child => HasLabel(child, text));
    }
}
