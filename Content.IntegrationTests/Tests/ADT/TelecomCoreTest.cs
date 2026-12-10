using Robust.Shared.ContentPack;
using Content.Client.Guidebook.Richtext;
using Content.Client.Guidebook;
using Content.Shared.ADT.Guidebook;
using Content.Shared.Guidebook;
using Content.Shared.Charges.Systems;
using Content.Shared.CartridgeLoader;
using Content.Shared.CartridgeLoader.Cartridges;
using Content.Shared.Emag.Components;
using Content.Shared.Emag.Systems;
using Content.Shared.Humanoid.Prototypes;
using System.Linq;
using Content.Server.ADT.Language;
using Content.Server.ADT.CartridgeLoader.Cartridges;
using Content.Server.ADT.NanoChat;
using Content.Server.Construction;
using Content.Server.Construction.Components;
using Content.Shared.ADT.Construction.Components;
using Robust.Shared.Localization;
using Content.Shared.Audio;
using System.Collections.Generic;
using Content.Shared.Construction.Components;
using Content.Shared.PDA;
using Content.Shared.Stacks;
using Content.Shared.Trigger.Components.Conditions;
using Content.Shared.Trigger.Components.Effects;
using Content.Shared.Wires;
using Content.Client.ADT.Telecommunications;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Tests.Helpers;
using Content.Server.Radio.EntitySystems;
using Content.Server.Research.Systems;
using Content.Server.Medical;
using Content.Server.Medical.Components;
using Content.Shared.ADT.Research;
using Content.Shared.ADT.Language;
using Content.Shared.ADT.CartridgeLoader.Cartridges;
using Content.Shared.ADT.NanoChat;
using Content.Shared.ADT.Radio.Components;
using Content.Shared.ADT.Telecommunications;
using Content.Shared.Radio;
using Content.Shared.Research.Prototypes;
using Content.Shared.Research.Components;
using Content.Shared.Roles;
using Content.Shared.Computer;
using Content.Shared.Power;
using Content.Shared.VoiceMask;
using Content.Shared.DoAfter;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.MedicalScanner;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Tag;
using Robust.Server.GameObjects;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;
using Content.Shared.ADT.CCVar;
using Robust.Shared.Configuration;
using Robust.Shared.Containers;
using Robust.Shared.Console;
using Content.Server.ADT.Telecommunications;
using Content.Server.Power.Components;
using Content.Shared.Radio.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests.ADT;

public sealed class TelecomCoreTest : GameTest
{
    public override PoolSettings PoolSettings => new() { Connected = true, Dirty = true };

    [Test]
    public async Task OrdinaryCoreOnlyShowsSpeciesDefaultLanguages()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var em = Server.EntMan;
            var prototypes = Server.ResolveDependency<IPrototypeManager>();
            var core = em.SpawnEntity("ADTTelecomCore", map.GridCoords);
            var expected = prototypes.EnumeratePrototypes<SpeciesPrototype>().Where(s => s.RoundStart)
                .SelectMany(s => s.DefaultLanguages).Select(l => l.Id).Distinct()
                .Where(id => prototypes.TryIndex<LanguagePrototype>(id, out var language) && ExpectedConversionLanguage(language));
            Assert.That(em.System<TelecomCoreSystem>().BuildUiState(core).Languages.Select(l => l.Id), Is.EquivalentTo(expected));
        });
    }

    [Test]
    public async Task TelecomConfigSwitchesRadioPdaAndResearchTogether()
    {
        var home = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var em = Server.EntMan;
            var config = Server.ResolveDependency<IConfigurationManager>();
            var console = Server.ResolveDependency<IConsoleHost>();
            var system = em.System<TelecomCoreSystem>();
            var pda = em.System<PdaInfrastructureSystem>();
            var research = em.System<ResearchSystem>();
            var ui = em.System<UserInterfaceSystem>();
            var protos = Server.ResolveDependency<IPrototypeManager>();
            var tech = protos.Index<TechnologyPrototype>("ADTBluespaceTelecommunications");
            var common = protos.Index<RadioChannelPrototype>("Common");
            var rdServer = em.SpawnEntity("ResearchAndDevelopmentServer", home.GridCoords);
            var rdConsole = em.SpawnEntity("ComputerResearchAndDevelopment", home.GridCoords);
            var logServer = em.SpawnEntity("ADTHeadsetLogServer", home.GridCoords);
            em.GetComponent<ApcPowerReceiverComponent>(logServer).Powered = true;
            var logSystem = em.System<HeadsetLogSystem>();
            var logs = em.GetComponent<HeadsetLogServerComponent>(logServer);
            var server = em.SpawnEntity("TelecomServerFilledCommon", home.GridCoords);
            em.GetComponent<ApcPowerReceiverComponent>(server).Powered = true;
            Assert.That(config.GetCVar(TelecomCCVars.InfrastructureRequired), Is.True);
            Assert.That(system.GetReachableMaps(home.MapId, "Common", "Alice"), Is.Empty);
            Assert.That(pda.HasPdaService(server), Is.False);
            Assert.That(research.IsTechnologyEnabled(tech), Is.True);
            try
            {
                console.ExecuteCommand("telecom_core_required false");
                Assert.That(config.GetCVar(TelecomCCVars.InfrastructureRequired), Is.False);
                Assert.That(system.GetReachableMaps(home.MapId, "Common", "Alice"),
                    Is.EquivalentTo(new[] { home.MapId }));
                Assert.That(system.GetReachableMaps(home.MapId, "Security", "Alice"), Is.Empty);
                Assert.That(pda.TryGetPdaService(server, out var messageServer), Is.True);
                Assert.That(messageServer, Is.Null);
                Assert.That(pda.CanReceive(messageServer, server), Is.True);
                logSystem.Record(new HashSet<MapId> { home.MapId }, common, "Alice", "legacy");
                Assert.That(logs.Entries, Is.Empty);
                Assert.That(research.IsTechnologyEnabled(tech), Is.False);
                research.AddTechnology(rdServer, tech);
                var database = em.GetComponent<TechnologyDatabaseComponent>(rdServer);
                Assert.That(database.UnlockedTechnologies.Select(id => id.Id), Does.Not.Contain(tech.ID));
                Assert.That(ui.TryGetUiState<ResearchConsoleBoundInterfaceState>(rdConsole, ResearchConsoleUiKey.Key, out var legacyResearch), Is.True);
                Assert.That(legacyResearch!.Researches.Keys, Does.Not.Contain(tech.ID).And.Contain("ADTBluespacePartsTech"));

                console.ExecuteCommand("telecom_core_required");
                Assert.That(config.GetCVar(TelecomCCVars.InfrastructureRequired), Is.False);
                console.ExecuteCommand("telecom_core_required true");
                Assert.That(config.GetCVar(TelecomCCVars.InfrastructureRequired), Is.True);
                Assert.That(system.GetReachableMaps(home.MapId, "Common", "Alice"), Is.Empty);
                Assert.That(system.GetReachableMaps(MapId.Nullspace, "Common", "Alice"), Is.Empty);
                Assert.That(pda.HasPdaService(server), Is.False);
                Assert.That(ui.TryGetUiState<ResearchConsoleBoundInterfaceState>(rdConsole, ResearchConsoleUiKey.Key, out var adtResearch), Is.True);
                Assert.That(adtResearch!.Researches.Keys, Does.Contain(tech.ID));
                research.AddTechnology(rdServer, tech);
                Assert.That(database.UnlockedRecipes.Select(id => id.Id), Does.Contain("ADTPdaServerCircuitboard"));
            }
            finally
            {
                config.SetCVar(TelecomCCVars.InfrastructureRequired, true);
            }
        });
    }

    [Test]
    public async Task PoweredServerWithoutCoreCannotRoute()
    {
        var home = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var em = Server.EntMan;
            var server = em.SpawnEntity("TelecomServerFilledCommon", home.GridCoords);
            em.GetComponent<ApcPowerReceiverComponent>(server).Powered = true;
            Assert.That(em.System<TelecomCoreSystem>().GetReachableMaps(home.MapId, "Common", "Alice"),
                Is.Empty, "A powered keyed server must never replace the telecommunications core.");
        });
    }
    [Test]
    public async Task CoveragePowerKeysAndLifecycle()
    {
        var home = await Pair.CreateTestMap();
        var remote = await Pair.CreateTestMap();
        var other = await Pair.CreateTestMap();

        await Server.WaitAssertion(() =>
        {
            var em = Server.EntMan;
            var system = em.System<TelecomCoreSystem>();
            var server = em.SpawnEntity("TelecomServerFilledCommon", home.GridCoords);
            var serverPower = em.GetComponent<ApcPowerReceiverComponent>(server);
            serverPower.Powered = true;

            // A powered keyed server alone must not provide headset coverage.
            Assert.That(system.GetReachableMaps(home.MapId, "Common", "Alice"), Is.Empty);
            Assert.That(system.GetReachableMaps(remote.MapId, "Common", "Alice"), Is.Empty);

            var core = em.SpawnEntity("ADTTelecomCore", home.GridCoords);
            var coreComp = em.GetComponent<TelecomCoreComponent>(core);
            var corePower = em.GetComponent<ApcPowerReceiverComponent>(core);
            corePower.Powered = true;
            var relay = em.SpawnEntity("ADTTelecomRelay", remote.GridCoords);
            var relayComp = em.GetComponent<TelecomRelayComponent>(relay);
            var relayPower = em.GetComponent<ApcPowerReceiverComponent>(relay);
            relayPower.Powered = true;
            Assert.That(system.TryLinkRelay(relay, core, coreComp.LinkPassword), Is.True);

            void Connected()
            {
                Assert.That(system.GetReachableMaps(home.MapId, "Common", "Alice"),
                    Is.EquivalentTo(new[] { home.MapId, remote.MapId }));
                Assert.That(system.GetReachableMaps(remote.MapId, "Common", "Alice"),
                    Is.EquivalentTo(new[] { home.MapId, remote.MapId }));
                Assert.That(system.GetReachableMaps(other.MapId, "Common", "Alice"), Is.Empty);
            }

            Connected();
            Assert.That(system.GetReachableMaps(home.MapId, "Security", "Alice"), Is.Empty);
            Assert.That(system.GetReachableMaps(MapId.Nullspace, "Common", "Alice"), Is.Empty);

            // An installed offline core must not fall back to the local keyed server.
            corePower.Powered = false;
            Assert.That(system.GetReachableMaps(home.MapId, "Common", "Alice"), Is.Empty);
            Assert.That(system.GetReachableMaps(remote.MapId, "Common", "Alice"), Is.Empty);
            corePower.Powered = true;
            coreComp.Enabled = false;
            Assert.That(system.GetReachableMaps(home.MapId, "Common", "Alice"), Is.Empty);
            coreComp.Enabled = true;
            Connected();

            serverPower.Powered = false;
            Assert.That(system.GetReachableMaps(remote.MapId, "Common", "Alice"), Is.Empty);
            serverPower.Powered = true;
            var keys = em.GetComponent<EncryptionKeyHolderComponent>(server);
            keys.Channels.Clear();
            Assert.That(system.GetReachableMaps(remote.MapId, "Common", "Alice"), Is.Empty);
            keys.Channels.Add("Common");
            Connected();

            relayPower.Powered = false;
            Assert.That(system.GetReachableMaps(remote.MapId, "Common", "Alice"), Is.Empty);
            Assert.That(system.GetReachableMaps(home.MapId, "Common", "Alice"),
                Is.EquivalentTo(new[] { home.MapId }));
            relayPower.Powered = true;
            relayComp.Enabled = false;
            Assert.That(system.GetReachableMaps(remote.MapId, "Common", "Alice"), Is.Empty);
            relayComp.Enabled = true;
            relayComp.NetworkId = "RENAMED-RELAY";
            Connected(); // A device rename never changes its linked core.
            system.UnlinkRelay(relay);
            Assert.That(system.GetReachableMaps(remote.MapId, "Common", "Alice"), Is.Empty);
            Assert.That(system.TryLinkRelay(relay, core, "wrong-password"), Is.False);
            Assert.That(system.TryLinkRelay(relay, core, coreComp.LinkPassword), Is.True);
            Connected();

            coreComp.BlockedSenders.Add("Alice");
            Assert.That(system.GetReachableMaps(remote.MapId, "Common", "Alice"), Is.Empty);
            Assert.That(system.GetReachableMaps(remote.MapId, "Common", "Bob"), Has.Count.EqualTo(2));
            coreComp.BlockedSenders.Clear();

            var xform = em.System<SharedTransformSystem>();
            xform.Unanchor(relay);
            Assert.That(system.GetReachableMaps(remote.MapId, "Common", "Alice"), Is.Empty);

            em.DeleteEntity(relay);
            var replacement = em.SpawnEntity("ADTTelecomRelay", remote.GridCoords);
            em.GetComponent<ApcPowerReceiverComponent>(replacement).Powered = true;
            Assert.That(system.TryLinkRelay(replacement, core, coreComp.LinkPassword), Is.True);
            Connected();
            em.DeleteEntity(core);
            Assert.That(system.GetReachableMaps(remote.MapId, "Common", "Alice"), Is.Empty);
            Assert.That(system.GetReachableMaps(home.MapId, "Common", "Alice"), Is.Empty);
        });
    }

    [Test]
    public async Task ConfigurationLinksAndNativeWindow()
    {
        var home = await Pair.CreateTestMap();
        var remote = await Pair.CreateTestMap();
        TelecomUiState coreState = null;
        TelecomUiState relayState = null;
        await Server.WaitAssertion(() =>
        {
            var em = Server.EntMan;
            var system = em.System<TelecomCoreSystem>();
            var core = em.SpawnEntity("ADTTelecomCore", home.GridCoords);
            var relay = em.SpawnEntity("ADTTelecomRelay", remote.GridCoords);
            var component = em.GetComponent<TelecomCoreComponent>(core);
            em.GetComponent<ApcPowerReceiverComponent>(core).Powered = true;
            em.GetComponent<ApcPowerReceiverComponent>(relay).Powered = true;
            Assert.That(system.TryLinkRelay(relay, core, "wrong"), Is.False);
            Assert.That(system.BuildUiState(relay).LinkPassword, Is.Empty);
            Assert.That(system.TryLinkRelay(relay, core, component.LinkPassword), Is.True);
            Assert.That(system.BuildUiState(core).Devices, Has.Count.EqualTo(1));
            em.GetComponent<TelecomRelayComponent>(relay).HiddenLink = true;
            Assert.That(system.BuildUiState(core).Devices, Is.Empty);
            Assert.That(system.GetCoverage(core, component), Has.Count.EqualTo(2));
            Assert.That(system.BuildUiState(relay).HiddenLink, Is.True);

            const string json = """
                {"toggle_jobs":false,"toggle_job_icons":true,"toggle_job_color":true,"toggle_name_color":true,
                 "toggle_command_bold":true,"job_indicator_type":"[Job] Name","job_icon_at_end":true,"setting_language":"SolCommon"}
                """;
            Assert.That(system.TryImportSettings(core, json), Is.True);
            var exported = system.ExportSettings(component.Settings);
            Assert.That(system.TryImportSettings(core, exported), Is.True);
            Assert.That(component.Settings.ShowJobIcons && component.Settings.CommandBold, Is.True);
            Assert.That(component.Settings.JobIconAtEnd, Is.True);
            Assert.That(exported, Does.Contain("\"toggle_job_icons\":true").And.Not.Contain("\"toggle_jobs\""));
            Assert.That(exported, Does.Not.Contain("job_indicator_type").And.Not.Contain("toggle_job_color"));
            Assert.That(component.Settings.Language, Is.EqualTo("SolCommon"));
            foreach (var bad in new[] { "{", "[]", "{\"enabled\":false}",
                         "{\"toggle_jobs\":false,\"setting_language\":\"nonexistent-language\"}",
                         "{\"toggle_jobs\":\"false\"}", "{\"toggle_job_icons\":\"false\"}", "{\"job_indicator_type\":\"invalid\"}",
                         "{\"toggle_jobs\":true,\"toggle_jobs\":false}", new string(' ', 8193) })
            {
                Assert.That(system.TryImportSettings(core, bad), Is.False);
                Assert.That(system.ExportSettings(component.Settings), Is.EqualTo(exported), "Import must be atomic.");
            }
            Assert.That(component.Enabled, Is.True);
            var name = TelecomCoreSystem.FormatSpeaker("Alice", Color.Red, component.Settings);
            Assert.That(name, Does.EndWith("Alice[/color]"));
            var escaped = TelecomCoreSystem.FormatSpeaker("[bold]Alice", Color.Red, component.Settings);
            Assert.That(escaped, Does.Contain(FormattedMessage.EscapeText("[bold]Alice")));
            Assert.That(escaped, Does.Contain("[color=#"));

            // A forged BUI event with no open session must have no effect.
            var actor = em.SpawnEntity("MobHuman", home.GridCoords);
            var message = new TelecomActionMessage(TelecomAction.Rename, "FORGED") { Actor = actor, UiKey = TelecomUiKey.Key };
            em.EventBus.RaiseLocalEvent(core, message);
            Assert.That(component.NetworkId, Is.EqualTo("STATION-CORE"));
            var ui = em.System<UserInterfaceSystem>();
            Assert.That(ui.TryOpenUi(core, TelecomUiKey.Key, actor), Is.True);
            message = new TelecomActionMessage(TelecomAction.Rename, "NEW-CORE") { Actor = actor, UiKey = TelecomUiKey.Key };
            ui.RaiseUiMessage(core, TelecomUiKey.Key, message);
            Assert.That(component.NetworkId, Is.EqualTo("NEW-CORE"));
            message = new TelecomActionMessage(TelecomAction.ShowJobIcons, "false") { Actor = actor, UiKey = TelecomUiKey.Key };
            ui.RaiseUiMessage(core, TelecomUiKey.Key, message);
            Assert.That(component.Settings.ShowJobIcons, Is.False);
            message = new TelecomActionMessage(TelecomAction.JobIconAtEnd, "false") { Actor = actor, UiKey = TelecomUiKey.Key };
            ui.RaiseUiMessage(core, TelecomUiKey.Key, message);
            Assert.That(component.Settings.JobIconAtEnd, Is.False);
            Assert.That(em.GetComponent<TelecomRelayComponent>(relay).LinkedCore, Is.EqualTo(core));
            message = new TelecomActionMessage(TelecomAction.AddFilter, "Alice") { Actor = actor, UiKey = TelecomUiKey.Key };
            ui.RaiseUiMessage(core, TelecomUiKey.Key, message);
            Assert.That(component.BlockedSenders, Does.Contain("Alice"));
            message = new TelecomActionMessage(TelecomAction.Password, "new-password") { Actor = actor, UiKey = TelecomUiKey.Key };
            ui.RaiseUiMessage(core, TelecomUiKey.Key, message);
            Assert.That(component.LinkPassword, Is.EqualTo("new-password"));
            system.UnlinkRelay(relay);
            Assert.That(system.TryLinkRelay(relay, core, "new-password"), Is.True);
            coreState = system.BuildUiState(core);
            relayState = system.BuildUiState(relay);
            ui.CloseUis(core);
        });
        await Client.WaitAssertion(() =>
        {
            using var window = new TelecomWindow();
            window.UpdateState(coreState);
            window.UpdateState(coreState);
            window.UpdateState(relayState);
            Assert.That(window.Title, Is.Not.Empty);
            using var logWindow = new HeadsetLogWindow();
            logWindow.UpdateState(new HeadsetLogUiState([], NetEntity.Invalid, false, []));
            Assert.That(logWindow.Title, Is.Not.Empty);
        });
    }

    [Test]
    public async Task LogSearchAndPrivateConversations()
    {
        await Client.WaitAssertion(() =>
        {
            var logEntry = new HeadsetLogEntry(TimeSpan.FromMinutes(2), "Engineering", Color.Yellow, "Alice", "Check the APC.");
            Assert.That(HeadsetLogWindow.MatchesFilter(logEntry, "ENGINEERING"), Is.True);
            Assert.That(HeadsetLogWindow.MatchesFilter(logEntry, " Alice "), Is.True);
            Assert.That(HeadsetLogWindow.MatchesFilter(logEntry, "02:00"), Is.True);
            Assert.That(HeadsetLogWindow.MatchesFilter(logEntry, "apc"), Is.True);
            Assert.That(HeadsetLogWindow.MatchesFilter(logEntry, "Medical"), Is.False);
            var commonEntry = logEntry with { Channel = "Common", ChannelColor = Color.Green };
            foreach (var entry in new[] { logEntry, commonEntry })
            {
                var formatted = HeadsetLogWindow.FormatEntry(entry);
                Assert.That(formatted.Count, Is.EqualTo(3));
                Assert.That(formatted[0].Name, Is.EqualTo("color"));
                Assert.That(formatted[0].Value.ColorValue, Is.EqualTo(entry.ChannelColor));
                Assert.That(formatted[1].IsPlainText, Is.True);
                Assert.That(formatted[1].Value.StringValue, Is.EqualTo(HeadsetLogWindow.EntryText(entry)));
                Assert.That(formatted[2].Closing, Is.True);
            }
            using var radio = new HeadsetLogWindow();
            radio.UpdateState(new HeadsetLogUiState([], NetEntity.Invalid, true, [logEntry, commonEntry]));

            var a = new PdaMessageLogEntry { Time = TimeSpan.FromSeconds(1), Sender = 17, Recipient = 42,
                SenderName = "Alice", RecipientName = "Bob", Content = "[bold]Hi[/bold]" };
            var b = new PdaMessageLogEntry { Time = TimeSpan.FromSeconds(2), Sender = 42, Recipient = 17,
                SenderName = "Bob", RecipientName = "Alice", Content = "Reply" };
            var c = new PdaMessageLogEntry { Time = TimeSpan.FromSeconds(3), Sender = 17, Recipient = 88,
                SenderName = "Alice", RecipientName = "Clara", Content = "Other conversation" };
            var threads = MessageServerWindow.GroupConversations([b, a, c]);
            Assert.That(threads.Select(thread => thread.Key), Is.EqualTo(new[] { (17u, 88u), (17u, 42u) }));
            Assert.That(threads[1].Entries, Is.EqualTo(new[] { a, b }));
            Assert.That(threads[1].Title, Is.EqualTo("Alice (#0017) ↔ Bob (#0042)"));
            Assert.That(MessageServerWindow.MatchesFilter(threads[1], "rePLY"), Is.True);
            Assert.That(MessageServerWindow.MatchesFilter(threads[1], "0042"), Is.True);
            Assert.That(MessageServerWindow.MatchesFilter(threads[0], "rePLY"), Is.False);
            using var pda = new MessageServerWindow();
            pda.UpdateState(new MessageServerUiState(true, 1, [a, b, c]));
            Assert.That(pda.OpenConversation((17u, 42u)), Is.True);
            pda.UpdateState(new MessageServerUiState(false, 1, []));
            Assert.That(pda.OpenConversation((17u, 42u)), Is.False);
        });
    }

    [Test]
    public async Task PdaServerKeepsBothMessagesAfterLocalChatsAreDeleted()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var em = Server.EntMan;
            var nanoChat = em.System<NanoChatSystem>();
            var cartridge = em.System<NanoChatCartridgeSystem>();
            var infrastructure = em.System<PdaInfrastructureSystem>();
            var server = em.SpawnEntity("ADTPdaServer", map.GridCoords);
            em.GetComponent<ApcPowerReceiverComponent>(server).Powered = true;
            var actor = em.SpawnEntity("MobHuman", map.GridCoords);
            var first = em.SpawnEntity(null, map.GridCoords);
            var second = em.SpawnEntity(null, map.GridCoords);
            var firstCard = em.AddComponent<NanoChatCardComponent>(first);
            var secondCard = em.AddComponent<NanoChatCardComponent>(second);
            nanoChat.SetNumber((first, firstCard), 17);
            nanoChat.SetNumber((second, secondCard), 42);
            nanoChat.SetRecipient((first, firstCard), 42, new NanoChatRecipient(42, "Bob"));
            nanoChat.SetRecipient((second, secondCard), 17, new NanoChatRecipient(17, "Alice"));

            var a = new PdaMessageLogEntry { Time = TimeSpan.FromSeconds(1), Sender = 17, Recipient = 42,
                SenderName = "Alice", RecipientName = "Bob", Content = "Request" };
            var b = new PdaMessageLogEntry { Time = TimeSpan.FromSeconds(2), Sender = 42, Recipient = 17,
                SenderName = "Bob", RecipientName = "Alice", Content = "Reply" };
            foreach (var entry in new[] { a, b })
            {
                var message = new NanoChatMessage(entry.Time, entry.Content, entry.Sender);
                nanoChat.AddMessage((first, firstCard), 42, message);
                nanoChat.AddMessage((second, secondCard), 17, message);
                infrastructure.Record(server, entry);
            }

            cartridge.DeleteChat((first, firstCard), 42, actor);
            cartridge.DeleteChat((second, secondCard), 17, actor);
            Assert.That(nanoChat.GetMessagesForRecipient((first, firstCard), 42), Is.Null);
            Assert.That(nanoChat.GetMessagesForRecipient((second, secondCard), 17), Is.Null);

            var ui = em.System<UserInterfaceSystem>();
            Assert.That(ui.TryOpenUi(server, MessageServerUiKey.Key, actor), Is.True);
            Assert.That(ui.TryGetUiState<MessageServerUiState>(server, MessageServerUiKey.Key, out var state), Is.True);
            Assert.That(state!.Messages.Select(entry => (entry.Sender, entry.Recipient, entry.Content)),
                Is.EqualTo(new[] { (17u, 42u, "Request"), (42u, 17u, "Reply") }));
        });
    }

    [Test]
    public async Task ActualRadioPacketsUseCoreSettingsAndStopWithoutCore()
    {
        var home = await Pair.CreateTestMap();
        var remote = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var em = Server.EntMan;
            var system = em.System<TelecomCoreSystem>();
            var listener = em.System<TelecomRadioListenerSystem>();
            var radio = em.System<RadioSystem>();
            var protos = Server.ResolveDependency<IPrototypeManager>();
            var channel = protos.Index<RadioChannelPrototype>("Common");
            var server = em.SpawnEntity("TelecomServerFilledCommon", home.GridCoords);
            em.GetComponent<ApcPowerReceiverComponent>(server).Powered = true;
            var speaker = em.SpawnEntity(null, home.GridCoords);
            em.System<MetaDataSystem>().SetEntityName(speaker, "Alice");
            var headset = em.SpawnEntity("ClothingHeadsetGrey", home.GridCoords);
            var logServer = em.SpawnEntity("ADTHeadsetLogServer", remote.GridCoords);
            var logConsole = em.SpawnEntity("ADTHeadsetLogConsole", home.GridCoords);
            em.GetComponent<ApcPowerReceiverComponent>(logServer).Powered = true;
            em.GetComponent<ApcPowerReceiverComponent>(logConsole).Powered = true;
            var logs = em.GetComponent<HeadsetLogServerComponent>(logServer);
            var logSystem = em.System<HeadsetLogSystem>();
            Assert.That(logSystem.CanSelect(logConsole, logServer), Is.False);
            var cached = em.AddComponent<RadioJobIconComponent>(speaker);
            cached.JobIconId = "JobIconCaptain";
            cached.JobName = protos.Index<JobPrototype>("Captain").LocalizedName;
            EntityUid Receiver(EntityCoordinates coords)
            {
                var uid = em.SpawnEntity(null, coords);
                em.AddComponent<ActiveRadioComponent>(uid).Channels.Add("Common");
                em.AddComponent<TestListenerComponent>(uid);
                return uid;
            }
            var local = Receiver(home.GridCoords);
            var distant = Receiver(remote.GridCoords);
            radio.SendRadioMessage(speaker, "without-core", channel, headset);
            Assert.That(listener.Count(local), Is.Zero);
            Assert.That(logs.Entries, Is.Empty);
            var core = em.SpawnEntity("ADTTelecomCore", home.GridCoords);
            var comp = em.GetComponent<TelecomCoreComponent>(core);
            em.GetComponent<ApcPowerReceiverComponent>(core).Powered = true;
            var relay = em.SpawnEntity("ADTTelecomRelay", remote.GridCoords);
            em.GetComponent<ApcPowerReceiverComponent>(relay).Powered = true;
            Assert.That(system.TryLinkRelay(relay, core, comp.LinkPassword), Is.True);
            Assert.That(logSystem.CanSelect(logConsole, logServer), Is.True);
            var ui = em.System<UserInterfaceSystem>();
            var reader = em.SpawnEntity("MobHuman", home.GridCoords);
            Assert.That(ui.TryOpenUi(logConsole, HeadsetLogUiKey.Key, reader), Is.True);
            ui.RaiseUiMessage(logConsole, HeadsetLogUiKey.Key,
                new HeadsetLogSelectMessage(em.GetNetEntity(logServer)) { Actor = reader, UiKey = HeadsetLogUiKey.Key });
            Assert.That(em.GetComponent<HeadsetLogConsoleComponent>(logConsole).Selected, Is.EqualTo(logServer));
            var defaultSettings = system.BuildUiState(core).Settings;
            Assert.That(defaultSettings.ShowJobIcons, Is.False);
            Assert.That(defaultSettings.NameColor, Is.False);
            Assert.That(defaultSettings.CommandBold, Is.False);
            Assert.That(defaultSettings.JobIconAtEnd, Is.False);
            Assert.That(defaultSettings.Language, Is.Null);
            comp.Settings.ShowJobIcons = true;
            comp.Settings.CommandBold = true;
            comp.Settings.NameColor = true;
            comp.Settings.Language = "SolCommon";
            Assert.That(system.GetJobStyle(speaker).Command, Is.True);
            radio.SendRadioMessage(speaker, "radio-probe", channel, headset);
            Assert.That(listener.Count(local), Is.EqualTo(1));
            Assert.That(listener.Count(distant), Is.EqualTo(1));
            Assert.That(logs.Entries.Single().Text, Is.EqualTo("radio-probe"));
            Assert.That(logs.Entries.Single().Speaker, Is.EqualTo("Alice"));
            Assert.That(logs.Entries.Single().ChannelColor, Is.EqualTo(channel.Color));
            var packet = listener.GetEvents(distant).Single();
            Assert.That(packet.Language.ID, Is.EqualTo("SolCommon"));
            Assert.That(packet.ChatMsg.Message.WrappedMessage, Does.Contain(cached.JobName));
            Assert.That(packet.ChatMsg.Message.WrappedMessage, Does.Not.Contain($"({cached.JobName})"));
            Assert.That(packet.ChatMsg.Message.WrappedMessage, Does.Contain("[bold]"));
            Assert.That(packet.ChatMsg.Message.WrappedMessage, Does.Contain("[color=#"));
            var wrapped = packet.ChatMsg.Message.WrappedMessage;
            Assert.That(wrapped, Does.Contain("[icon"));
            Assert.That(wrapped.IndexOf("[icon", StringComparison.Ordinal), Is.LessThan(wrapped.IndexOf("Alice", StringComparison.Ordinal)));
            // A duplicate relay still produces exactly one packet per receiver.
            var duplicate = em.SpawnEntity("ADTTelecomRelay", remote.GridCoords);
            em.GetComponent<ApcPowerReceiverComponent>(duplicate).Powered = true;
            Assert.That(system.TryLinkRelay(duplicate, core, comp.LinkPassword), Is.True);
            comp.Settings.JobIconAtEnd = true;
            radio.SendRadioMessage(speaker, "duplicate-probe", channel, headset);
            Assert.That(listener.Count(distant), Is.EqualTo(2));
            Assert.That(logs.Entries.Count, Is.EqualTo(2));
            wrapped = listener.GetEvents(distant).Last().ChatMsg.Message.WrappedMessage;
            Assert.That(wrapped, Does.Contain("[icon"));
            Assert.That(wrapped.IndexOf("[icon", StringComparison.Ordinal), Is.GreaterThan(wrapped.IndexOf("Alice", StringComparison.Ordinal)));
            var tech = protos.Index<TechnologyPrototype>("ADTBluespaceTelecommunications");
            Assert.That(tech.RecipeUnlocks.Select(recipe => recipe.Id),
                Does.Contain("ADTHeadsetLogServerCircuitboard").And.Contain("ADTHeadsetLogConsoleCircuitboard"));
            Assert.That(tech.Discipline.Id, Is.EqualTo("Experimental"));
            Assert.That(tech.RequiredTech.Select(t => t.Id), Is.EqualTo(new[] { "ADTBluespacePartsTech" }));
            Assert.That(tech.TechnologyPrerequisites.Select(t => t.Id), Is.EqualTo(new[] { "ADTBluespacePartsTech" }));
            var parts = protos.Index<TechnologyPrototype>("ADTBluespacePartsTech");
            Assert.That(tech.Position, Is.EqualTo(parts.Position + new Vector2i(-1, 0)));
            Assert.That(parts.RecipeUnlocks.Select(recipe => recipe.Id), Does.Contain("SubspaceAmplifierStockPart"));
            comp.BlockedSenders.Add("aLiCe");
            radio.SendRadioMessage(speaker, "blocked-probe", channel, headset);
            Assert.That(listener.Count(distant), Is.EqualTo(2));
            Assert.That(logs.Entries.Count, Is.EqualTo(2));
            var voiceMask = em.AddComponent<VoiceMaskComponent>(speaker);
            voiceMask.VoiceMaskName = "Masked voice";
            voiceMask.Active = true;
            radio.SendRadioMessage(speaker, "blocked-disguised-probe", channel, headset);
            Assert.That(listener.Count(distant), Is.EqualTo(2));
            Assert.That(logs.Entries.Count, Is.EqualTo(2));
            comp.BlockedSenders.Clear();
            comp.BlockedSenders.Add("masked Voice");
            radio.SendRadioMessage(speaker, "blocked-voice-probe", channel, headset);
            Assert.That(listener.Count(distant), Is.EqualTo(2));
            Assert.That(logs.Entries.Count, Is.EqualTo(2));
            em.RemoveComponent<VoiceMaskComponent>(speaker);
            comp.BlockedSenders.Clear();
            comp.Settings.ShowJobIcons = false;
            radio.SendRadioMessage(speaker, "without-job-icon", channel, headset);
            Assert.That(listener.Count(distant), Is.EqualTo(3));
            wrapped = listener.GetEvents(distant).Last().ChatMsg.Message.WrappedMessage;
            Assert.That(wrapped, Does.Contain("Alice").And.Not.Contain("[icon").And.Not.Contain(cached.JobName));
            var engineering = protos.Index<RadioChannelPrototype>("Engineering");
            var engineeringServer = em.SpawnEntity("TelecomServerFilledEngineering", home.GridCoords);
            em.GetComponent<ApcPowerReceiverComponent>(engineeringServer).Powered = true;
            radio.SendRadioMessage(speaker, "engineering-probe", engineering, headset);
            var engineeringEntry = logs.Entries.Last();
            Assert.That(engineeringEntry.Text, Is.EqualTo("engineering-probe"));
            Assert.That(engineeringEntry.ChannelColor, Is.EqualTo(engineering.Color).And.Not.EqualTo(channel.Color));
            comp.Enabled = false;
            radio.SendRadioMessage(speaker, "disabled-probe", channel, speaker);
            Assert.That(listener.Count(local), Is.EqualTo(3));
            comp.Enabled = true;
            em.DeleteEntity(core);
            radio.SendRadioMessage(speaker, "deleted-probe", channel, speaker);
            Assert.That(listener.Count(local), Is.EqualTo(3));
            // Handheld/intercom exemptions keep their local independent path.
            em.AddComponent<TelecomExemptComponent>(speaker);
            radio.SendRadioMessage(speaker, "exempt-probe", channel, speaker);
            Assert.That(listener.Count(local), Is.EqualTo(4));
            Assert.That(listener.Count(distant), Is.EqualTo(3));
        });
    }


    [Test]
    public async Task ParadiseSpritesAndCoreAssemblyMaterials()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var em = Server.EntMan;
            var proto = Server.ResolveDependency<IPrototypeManager>();
            var coreMachine = em.SpawnEntity("ADTTelecomCore", map.GridCoords);
            var telecomServer = em.SpawnEntity("TelecomServer", map.GridCoords);
            var coreAudio = em.GetComponent<AmbientSoundComponent>(coreMachine);
            var serverAudio = em.GetComponent<AmbientSoundComponent>(telecomServer);
            Assert.That(coreAudio.Volume, Is.EqualTo(serverAudio.Volume));
            Assert.That(coreAudio.Range, Is.EqualTo(serverAudio.Range));
            Assert.That(coreAudio.Enabled, Is.False);

            var requiredParts = new[] { "BluespaceMatterBinStockPart", "BluespaceCapacitorStockPart",
                "TriphasicScanningModuleStockPart", "QuadUltraMicroLaserStockPart" };
            foreach (var (id, counts, plasma, glass, amplifiers) in new[]
                     {
                         ("ADTTelecomCoreCircuitboard", new[] { 6, 10, 6, 2 }, 15, 30, 5),
                         ("ADTTelecomRelayCircuitboard", new[] { 2, 5, 2, 1 }, 0, 15, 2),
                         ("ADTPdaServerCircuitboard", new[] { 4, 4, 1, 1 }, 10, 20, 0),
                         ("ADTHeadsetLogServerCircuitboard", new[] { 2, 8, 6, 4 }, 20, 30, 0)
                     })
            {
                var board = em.GetComponent<MachineBoardComponent>(em.SpawnEntity(id, map.GridCoords));
                var expected = new Dictionary<string, int> { ["Cable"] = 20, ["CableMV"] = 10, ["Glass"] = glass };
                if (plasma > 0) expected["Plasma"] = plasma;
                Assert.That(board.StackRequirements.ToDictionary(x => x.Key.Id, x => x.Value), Is.EquivalentTo(expected), id);
                foreach (var stack in expected.Keys) Assert.That(proto.HasIndex<StackPrototype>(stack), Is.True);
                Assert.That(board.TagRequirements.Values.ToDictionary(x => x.DefaultPrototype.Id, x => x.Amount),
                    Is.EquivalentTo(requiredParts.Zip(counts).ToDictionary(x => x.First, x => x.Second)), id);
                var required = amplifiers > 0
                    ? new Dictionary<string, int> { ["SubspaceAmplifier"] = amplifiers }
                    : new Dictionary<string, int>();
                Assert.That(board.PartRequirements.ToDictionary(x => x.Key.Id, x => x.Value), Is.EquivalentTo(required), id);
                Assert.That(board.NoUpgrades, Is.True);
            }

            var frame = em.SpawnEntity("MachineFrame", map.GridCoords);
            var frameComp = em.GetComponent<MachineFrameComponent>(frame);
            var frames = em.System<MachineFrameSystem>();
            var containers = em.System<SharedContainerSystem>();
            // Frame insertion normally takes the selected part out of the player's hand.
            var hand = containers.EnsureContainer<Container>(em.SpawnEntity(null, map.GridCoords), "test-hand");
            EntityUid Held(string id)
            {
                var part = em.SpawnEntity(id, map.GridCoords);
                Assert.That(containers.Insert(part, hand), Is.True);
                return part;
            }
            var relay = Held("ADTTelecomRelayCircuitboard");
            Assert.That(frames.TryInsertBoard(frame, relay, frameComp), Is.True);
            foreach (var wrongTier in new[] { "CapacitorStockPart", "QuantumCapacitorStockPart" })
                Assert.That(frames.TryInsertRequirements(frame, Held(wrongTier), frameComp), Is.False);
            Assert.That(frames.TryInsertRequirements(frame, Held("BluespaceCapacitorStockPart"), frameComp), Is.True);
            frames.RegenerateProgress(frameComp);
            Assert.That(frameComp.TagProgress.Values.Sum(), Is.EqualTo(1));
            for (var i = 0; i < 2; i++)
            {
                var part = Held("SubspaceAmplifierStockPart");
                Assert.That(frames.TryInsertMachinePart(frame, part, frameComp, em.GetComponent<MachinePartComponent>(part)), Is.True);
            }
            frames.RegenerateProgress(frameComp);
            Assert.That(frameComp.PartProgress.Values.Sum(), Is.EqualTo(2));
            Assert.That(frameComp.TagProgress.Values.Sum(), Is.EqualTo(1));

            var recipe = proto.Index<LatheRecipePrototype>("SubspaceAmplifierStockPart");
            var baseCost = proto.Index<LatheRecipePrototype>("TriphasicScanningModuleStockPart").Materials
                .ToDictionary(x => x.Key.Id, x => 2 * x.Value);
            baseCost.Add("Diamond", 200);
            Assert.That(recipe.Materials.ToDictionary(x => x.Key.Id, x => x.Value), Is.EquivalentTo(baseCost));
            Assert.That(recipe.ApplyMaterialDiscount, Is.False);

            var consoleBoard = em.SpawnEntity("ADTHeadsetLogConsoleCircuitboard", map.GridCoords);
            Assert.That(em.GetComponent<ComputerBoardComponent>(consoleBoard).Prototype?.Id, Is.EqualTo("ADTHeadsetLogConsole"));
            Assert.That(em.HasComponent<MachineBoardComponent>(consoleBoard), Is.False);
            var console = em.SpawnEntity("ADTHeadsetLogConsole", map.GridCoords);
            Assert.That(em.GetComponent<ComputerComponent>(console).BoardPrototype?.Id, Is.EqualTo("ADTHeadsetLogConsoleCircuitboard"));
            Assert.That(em.HasComponent<MachineComponent>(console), Is.False);
            var construction = em.GetComponent<ConstructionComponent>(console);
            Assert.That(construction.Graph.Id, Is.EqualTo("Computer"));
            Assert.That(construction.Node, Is.EqualTo("computer"));

            var pdaServer = em.SpawnEntity("ADTPdaServer", map.GridCoords);
            var ambienceChance = em.GetComponent<RandomChanceTriggerConditionComponent>(pdaServer);
            Assert.That(ambienceChance.SuccessChance, Is.EqualTo(0.03f));
            var ambience = em.GetComponent<EmitSoundOnTriggerComponent>(pdaServer);
            Assert.That(ambience.KeysIn.SetEquals(ambienceChance.Keys), Is.True);
            Assert.That(ambience.Sound, Is.TypeOf<SoundCollectionSpecifier>());
            Assert.That(((SoundCollectionSpecifier) ambience.Sound).Collection?.Id, Is.EqualTo("ADTSS220ComputerAmbience"));
            Assert.That(ambience.Sound.Params.Volume, Is.EqualTo(-20f));
        });
        await Client.WaitAssertion(() =>
        {
            var em = Client.EntMan;
            var sprites = em.System<Robust.Client.GameObjects.SpriteSystem>();
            var appearances = em.System<SharedAppearanceSystem>();
            foreach (var (prototype, prefix) in new[]
                     {
                         ("ADTTelecomCore", "core"), ("ADTTelecomRelay", "relay"), ("ADTPdaServer", "message_server")
                     })
            {
                var uid = em.SpawnEntity(prototype, MapCoordinates.Nullspace);
                var sprite = em.GetComponent<Robust.Client.GameObjects.SpriteComponent>(uid);
                Assert.That(sprites.LayerMapTryGet((uid, sprite), "telecom-closed", out var closed, true), Is.True);
                Assert.That(sprites.LayerMapTryGet((uid, sprite), "telecom-open", out var open, true), Is.True);
                Assert.That(sprites.LayerMapTryGet((uid, sprite), "telecom-glow", out var glow, true), Is.True);
                Assert.That(sprite[glow].Visible, Is.False);
                var rsi = sprites.LayerGetEffectiveRsi((uid, sprite), closed);
                Assert.That(rsi, Is.Not.Null);
                var component = em.GetComponent<AppearanceComponent>(uid);
                var data = new Dictionary<Enum, object>();
                var appearance = new Robust.Client.GameObjects.AppearanceChangeEvent
                {
                    Component = component, Sprite = sprite, AppearanceData = data
                };
                foreach (var online in new[] { false, true })
                foreach (var opened in new[] { false, true })
                {
                    var statePrefix = prefix + (opened ? "_o" : "");
                    var expected = statePrefix + "_off";
                    Assert.That(rsi.TryGetState(expected, out _), Is.True);
                    Assert.That(rsi.TryGetState(statePrefix, out _), Is.False);
                    data[TelecomVisuals.Online] = online;
                    data[WiresVisuals.MaintenancePanelState] = opened;
                    appearances.SetData(uid, TelecomVisuals.Online, online, component);
                    appearances.SetData(uid, WiresVisuals.MaintenancePanelState, opened, component);
                    em.EventBus.RaiseLocalEvent(uid, ref appearance);
                    Assert.That(sprite[closed].Visible, Is.EqualTo(!opened));
                    Assert.That(sprite[open].Visible, Is.EqualTo(opened));
                    Assert.That(sprites.LayerGetRsiState((uid, sprite), opened ? open : closed).ToString(), Is.EqualTo(expected));
                    Assert.That(sprite[glow].Visible, Is.EqualTo(online));
                    var glowState = statePrefix + "_glow";
                    Assert.That(rsi.TryGetState(glowState, out _), Is.True);
                    Assert.That(sprites.LayerGetRsiState((uid, sprite), glow).ToString(),
                        Is.EqualTo(glowState));
                }
                em.DeleteEntity(uid);
            }

            var logServer = em.SpawnEntity("ADTHeadsetLogServer", MapCoordinates.Nullspace);
            var logSprite = em.GetComponent<Robust.Client.GameObjects.SpriteComponent>(logServer);
            Assert.That(sprites.LayerMapTryGet((logServer, logSprite), "headsetLogServer", out var logBody, true), Is.True);
            Assert.That(sprites.LayerMapTryGet((logServer, logSprite), "headsetLogServerGlow", out var logGlow, true), Is.True);
            Assert.That(logSprite[logGlow].Visible, Is.False);
            var logAppearance = em.GetComponent<AppearanceComponent>(logServer);
            foreach (var powered in new[] { true, false })
            {
                appearances.SetData(logServer, PowerDeviceVisuals.Powered, powered, logAppearance);
                var change = new Robust.Client.GameObjects.AppearanceChangeEvent
                {
                    Component = logAppearance, Sprite = logSprite,
                    AppearanceData = new Dictionary<Enum, object> { [PowerDeviceVisuals.Powered] = powered }
                };
                em.EventBus.RaiseLocalEvent(logServer, ref change);
                Assert.That(sprites.LayerGetRsiState((logServer, logSprite), logBody).ToString(), Is.EqualTo("blackbox_idle"));
                Assert.That(sprites.LayerGetRsiState((logServer, logSprite), logGlow).ToString(), Is.EqualTo("blackbox_glow"));
                Assert.That(logSprite[logGlow].Visible, Is.EqualTo(powered));
            }
            em.DeleteEntity(logServer);

            var console = em.SpawnEntity("ADTHeadsetLogConsole", MapCoordinates.Nullspace);
            var consoleSprite = em.GetComponent<Robust.Client.GameObjects.SpriteComponent>(console);
            Assert.That(sprites.LayerMapTryGet((console, consoleSprite), "computerLayerScreen", out var consoleGlow, true), Is.True);
            var consoleAppearance = em.GetComponent<AppearanceComponent>(console);
            foreach (var powered in new[] { true, false })
            {
                appearances.SetData(console, ComputerVisuals.Powered, powered, consoleAppearance);
                var change = new Robust.Client.GameObjects.AppearanceChangeEvent
                {
                    Component = consoleAppearance, Sprite = consoleSprite,
                    AppearanceData = new Dictionary<Enum, object> { [ComputerVisuals.Powered] = powered }
                };
                em.EventBus.RaiseLocalEvent(console, ref change);
                Assert.That(consoleSprite[consoleGlow].Visible, Is.EqualTo(powered));
            }
            em.DeleteEntity(console);
        });
    }

    [Test]
    public async Task OnlyNotesRunOffline()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var em = Server.EntMan;
            var pda = em.SpawnEntity("PassengerPDA", map.GridCoords);
            var loader = em.System<CartridgeLoaderSystem>();
            var component = em.GetComponent<CartridgeLoaderComponent>(pda);
            var notes = loader.TryGetProgram<NotekeeperCartridgeComponent>((pda, component)).Value;
            var onlineOnly = loader.GetAllPrograms(pda).First(program => program != notes.Owner);
            Assert.That(loader.IsOperational(pda), Is.False);
            Assert.That(loader.GetAvailablePrograms(pda, false), Is.EqualTo(new[] { notes.Owner }));
            loader.ActivateProgram((pda, component), onlineOnly);
            Assert.That(component.ActiveProgram, Is.Null);
            loader.ActivateProgram((pda, component), notes);
            Assert.That(component.ActiveProgram, Is.EqualTo(notes.Owner));
            var ui = em.System<UserInterfaceSystem>();
            var reader = em.SpawnEntity("MobHuman", map.GridCoords);
            Assert.That(ui.TryOpenUi(pda, PdaUiKey.Key, reader), Is.True);
            var add = new CartridgeUiMessage(new NotekeeperUiMessageEvent(NotekeeperUiAction.Add, "offline"))
                { Actor = reader, UiKey = PdaUiKey.Key };
            ui.RaiseUiMessage(pda, PdaUiKey.Key, add);
            Assert.That(notes.Comp.Notes, Does.Contain("offline"));
            var server = em.SpawnEntity("ADTPdaServer", map.GridCoords);
            em.GetComponent<ApcPowerReceiverComponent>(server).Powered = true;
            Assert.That(loader.IsOperational(pda), Is.True);
            em.GetComponent<ApcPowerReceiverComponent>(server).Powered = false;
            Assert.That(loader.IsOperational(pda), Is.False);
            Assert.That(component.ActiveProgram, Is.EqualTo(notes.Owner));
        });
    }


    [Test]
    public async Task StationAiInteractionsAreAllowedForTelecomInterfaces()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var em = Server.EntMan;
            var ai = em.SpawnEntity(null, map.GridCoords);
            em.AddComponent<StationAiHeldComponent>(ai);

            foreach (var prototype in new[] { "ADTTelecomCore", "ADTTelecomRelay", "ADTPdaServer", "ADTHeadsetLogConsole" })
            {
                var target = em.SpawnEntity(prototype, map.GridCoords);
                Assert.That(em.GetComponent<StationAiWhitelistComponent>(target).Enabled, Is.True, prototype);
                var interaction = new InteractionAttemptEvent(ai, target);
                em.EventBus.RaiseLocalEvent(ai, ref interaction);
                Assert.That(interaction.Cancelled, Is.False, prototype);
            }

            var logServer = em.SpawnEntity("ADTHeadsetLogServer", map.GridCoords);
            var blocked = new InteractionAttemptEvent(ai, logServer);
            em.EventBus.RaiseLocalEvent(ai, ref blocked);
            Assert.That(blocked.Cancelled, Is.True, "Use the console to access this server.");
        });
    }

    [Test]
    public async Task PdaHealthScannerRequiresServiceButHandheldDoesNot()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var em = Server.EntMan;
            var config = Server.ResolveDependency<IConfigurationManager>();
            var scanner = em.System<HealthAnalyzerSystem>();
            var doAfter = em.System<SharedDoAfterSystem>();
            var ui = em.System<UserInterfaceSystem>();
            var actor = em.SpawnEntity("MobHuman", map.GridCoords);
            var patient = em.SpawnEntity("MobHuman", map.GridCoords);
            var pda = em.SpawnEntity("MedicalPDA", map.GridCoords);
            var handheld = em.SpawnEntity("HandheldHealthAnalyzer", map.GridCoords);
            var pdaAnalyzer = em.GetComponent<HealthAnalyzerComponent>(pda);
            var handheldAnalyzer = em.GetComponent<HealthAnalyzerComponent>(handheld);
            Assert.That(em.System<SharedHandsSystem>().TryPickupAnyHand(actor, pda), Is.True);
            em.System<TagSystem>().AddTag(actor, "InstantDoAfters");

            void UsePda()
            {
                var args = new AfterInteractEvent(actor, pda, patient, map.GridCoords, true);
                em.EventBus.RaiseLocalEvent(pda, args);
            }

            void FinishScan(EntityUid device)
            {
                Assert.That(doAfter.TryStartDoAfter(new DoAfterArgs(em, actor, TimeSpan.Zero,
                    new HealthAnalyzerDoAfterEvent(), device, target: patient, used: device)), Is.True);
            }

            UsePda();
            Assert.That(pdaAnalyzer.ScannedEntity, Is.Null, "Direct interaction must not scan without PDA service.");
            FinishScan(pda);
            Assert.That(pdaAnalyzer.ScannedEntity, Is.Null, "An in-progress scan must not finish offline.");
            Assert.That(ui.IsUiOpen(pda, HealthAnalyzerUiKey.Key, actor), Is.False);

            FinishScan(handheld);
            Assert.That(handheldAnalyzer.ScannedEntity, Is.EqualTo(patient));

            var pdaServer = em.SpawnEntity("ADTPdaServer", map.GridCoords);
            var power = em.GetComponent<ApcPowerReceiverComponent>(pdaServer);
            power.Powered = true;
            UsePda();
            Assert.That(pdaAnalyzer.ScannedEntity, Is.EqualTo(patient));
            Assert.That(ui.IsUiOpen(pda, HealthAnalyzerUiKey.Key, actor), Is.True);

            power.Powered = false;
            scanner.Update(0f);
            Assert.That(pdaAnalyzer.ScannedEntity, Is.Null);
            Assert.That(ui.IsUiOpen(pda, HealthAnalyzerUiKey.Key, actor), Is.False);
            Assert.That(handheldAnalyzer.ScannedEntity, Is.EqualTo(patient));

            try
            {
                config.SetCVar(TelecomCCVars.InfrastructureRequired, false);
                UsePda();
                Assert.That(pdaAnalyzer.ScannedEntity, Is.EqualTo(patient));
            }
            finally
            {
                config.SetCVar(TelecomCCVars.InfrastructureRequired, true);
            }
        });
    }

    [Test]
    public async Task EmagUnlocksAllowedLanguagePacketsAndCannotBeBypassed()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var em = Server.EntMan;
            var prototypes = Server.ResolveDependency<IPrototypeManager>();
            var system = em.System<TelecomCoreSystem>();
            var ui = em.System<UserInterfaceSystem>();
            var core = em.SpawnEntity("ADTTelecomCore", map.GridCoords);
            var other = em.SpawnEntity("ADTTelecomCore", map.GridCoords);
            em.GetComponent<ApcPowerReceiverComponent>(core).Powered = true;
            var component = em.GetComponent<TelecomCoreComponent>(core);
            var basic = system.BasicLanguages();
            var all = prototypes.EnumeratePrototypes<LanguagePrototype>().Where(ExpectedConversionLanguage)
                .Select(l => l.ID).OrderBy(l => l).ToArray();
            Assert.That(component.AllLanguagesUnlocked, Is.False);
            Assert.That(system.BuildUiState(core).Languages.Select(l => l.Id), Is.EquivalentTo(basic));
            Assert.That(system.BuildUiState(other).Languages.Select(l => l.Id), Is.EquivalentTo(basic));
            Assert.That(basic, Does.Contain("GalacticCommon").And.Contain("SolCommon"));
            foreach (var id in basic) Assert.That(ExpectedConversionLanguage(prototypes.Index<LanguagePrototype>(id)), Is.True);
            Assert.That(basic, Does.Not.Contain("Universal").And.Not.Contain("CodeSpeak"));
            foreach (var id in all.Except(basic))
                Assert.That(system.TryImportSettings(core, "{\"setting_language\":\"" + id + "\"}"), Is.False);
            Assert.That(system.TryImportSettings(core, "{\"AllLanguagesUnlocked\":true}"), Is.False);
            Assert.That(component.AllLanguagesUnlocked, Is.False);

            var actor = em.SpawnEntity("MobHuman", map.GridCoords);
            Assert.That(ui.TryOpenUi(core, TelecomUiKey.Key, actor), Is.True);
            var forbidden = new TelecomActionMessage(TelecomAction.Language, "Universal") { Actor = actor };
            ui.RaiseUiMessage(core, TelecomUiKey.Key, forbidden);
            Assert.That(component.Settings.Language, Is.Null);
            // A stale forbidden value in a saved component must not reach the transmission snapshot.
            component.Settings.Language = "Universal";
            Assert.That(system.BuildUiState(core).Settings.Language, Is.Null);
            var server = em.SpawnEntity("TelecomServerFilledCommon", map.GridCoords);
            em.GetComponent<ApcPowerReceiverComponent>(server).Powered = true;
            system.GetRoute(map.MapId, "Common", "Alice", out var sanitized);
            Assert.That(sanitized.Language, Is.Null);
            component.Settings.Language = null;

            var receiver = em.SpawnEntity(null, map.GridCoords);
            em.AddComponent<ActiveRadioComponent>(receiver).Channels.Add("Common");
            em.AddComponent<TestListenerComponent>(receiver);
            var listener = em.System<TelecomRadioListenerSystem>();
            var radio = em.System<RadioSystem>();
            var speaker = em.SpawnEntity(null, map.GridCoords);
            var channel = prototypes.Index<RadioChannelPrototype>("Common");
            var count = 0;
            void Packet(string id)
            {
                var message = new TelecomActionMessage(TelecomAction.Language, id) { Actor = actor };
                ui.RaiseUiMessage(core, TelecomUiKey.Key, message);
                Assert.That(component.Settings.Language, Is.EqualTo(id));
                listener.Clear(receiver);
                radio.SendRadioMessage(speaker, "language-probe-" + count++, channel, speaker);
                var packet = listener.GetEvents(receiver).Single();
                Assert.That(packet.Language.ID, Is.EqualTo(id));
                Assert.That(packet.ChatMsg.Message.WrappedMessage, Is.Not.Empty);
            }
            // Default racial Emotes languages also work before emagging, not merely in the list.
            foreach (var id in basic.OrderBy(l => l)) Packet(id);

            var emag = em.SpawnEntity("Emag", map.GridCoords);
            var charges = em.System<SharedChargesSystem>();
            charges.SetCharges(emag, 3);
            var emagSystem = em.System<EmagSystem>();
            var before = charges.GetCurrentCharges(emag);
            Assert.That(emagSystem.TryEmagEffect(emag, actor, core, EmagType.Access), Is.False);
            Assert.That(charges.GetCurrentCharges(emag), Is.EqualTo(before));
            Assert.That(component.AllLanguagesUnlocked, Is.False);
            Assert.That(emagSystem.TryEmagEffect(emag, actor, core), Is.True);
            Assert.That(component.AllLanguagesUnlocked, Is.True);
            Assert.That(charges.GetCurrentCharges(emag), Is.EqualTo(before - 1));
            Assert.That(emagSystem.CheckFlag(core, EmagType.Interaction), Is.True);
            Assert.That(system.BuildUiState(core).Languages.Select(l => l.Id), Is.EquivalentTo(all));
            Assert.That(system.BuildUiState(other).Languages.Select(l => l.Id), Is.EquivalentTo(basic));
            Assert.That(ui.TryGetUiState<TelecomUiState>(core, TelecomUiKey.Key, out var liveState), Is.True);
            Assert.That(liveState.UnrestrictedLanguages, Is.True);
            Assert.That(liveState.Languages.Select(l => l.Id), Is.EquivalentTo(all));
            Assert.That(emagSystem.TryEmagEffect(emag, actor, core), Is.False);
            Assert.That(charges.GetCurrentCharges(emag), Is.EqualTo(before - 1));

            foreach (var id in all)
            {
                Assert.That(system.TryImportSettings(core, "{\"setting_language\":\"" + id + "\"}"), Is.True);
                Packet(id);
            }
            foreach (var denied in prototypes.EnumeratePrototypes<LanguagePrototype>()
                         .Where(l => !l.Abstract && !ExpectedConversionLanguage(l)))
            {
                Assert.That(system.BuildUiState(core).Languages.Any(l => l.Id == denied.ID), Is.False);
                var previous = component.Settings.Language;
                var message = new TelecomActionMessage(TelecomAction.Language, denied.ID) { Actor = actor };
                ui.RaiseUiMessage(core, TelecomUiKey.Key, message);
                Assert.That(component.Settings.Language, Is.EqualTo(previous));
                Assert.That(system.TryImportSettings(core, "{\"setting_language\":\"" + denied.ID + "\"}"), Is.False);
                component.Settings.Language = denied.ID;
                Assert.That(system.BuildUiState(core).Settings.Language, Is.Null);
                system.GetRoute(map.MapId, "Common", "Alice", out var effective);
                Assert.That(effective.Language, Is.Null);
                component.Settings.Language = previous;
            }
            Assert.That(system.TryImportSettings(core, "{\"setting_language\":\"not-a-language\"}"), Is.False);
            Assert.That(system.BuildUiState(core).UnrestrictedLanguages, Is.True);
            TestContext.Out.WriteLine("BASIC_LANGUAGES=" + basic.Count + "; UNLOCKED_LANGUAGES=" + all.Length);
            TestContext.Out.WriteLine("BASIC_IDS=" + string.Join(",", basic.OrderBy(l => l)));
            ui.CloseUis(core);
        });
    }


    [Test]
    public async Task EngineeringAndSyntheticGuidebooksContainTelecomSetup()
    {
        await Client.WaitAssertion(() =>
        {
            var prototypes = Client.ResolveDependency<IPrototypeManager>();
            var resources = Client.ResolveDependency<IResourceManager>();
            var parser = Client.ResolveDependency<DocumentParsingManager>();
            foreach (var root in new[] { "Engineering", "Cyborgs", "ADTSyntheticsGuide" })
                Assert.That(prototypes.Index<GuideEntryPrototype>(root).Children.Any(c => c.Id == "ADTTelecomSetup"), Is.True);
            foreach (var category in new[] { "Engineering", "ADTSynthetics" })
                Assert.That(prototypes.Index<ADTGuidebookCategoryPrototype>(category).Entries.Any(e => e.Id == "ADTTelecomSetup"), Is.True);
            foreach (var id in new[] { "ADTTelecomSetup", "ADTSyntheticsGuide", "Engineering", "Cyborgs" })
            {
                var guide = prototypes.Index<GuideEntryPrototype>(id);
                using var reader = resources.ContentFileReadText(guide.Text);
                using var document = new Document();
                Assert.That(parser.TryAddMarkup(document, reader.ReadToEnd()), Is.True, id);
            }
        });
    }

    private static bool ExpectedConversionLanguage(LanguagePrototype language) =>
        !language.Abstract && language.LanguageType is not CollectiveMind &&
        Loc.TryGetString($"language-{language.ID}-name", out var name) &&
        !string.IsNullOrWhiteSpace(name) && !name.Contains("language-", StringComparison.OrdinalIgnoreCase);

}

public sealed partial class TelecomRadioListenerSystem : TestListenerSystem<RadioReceiveEvent>;
