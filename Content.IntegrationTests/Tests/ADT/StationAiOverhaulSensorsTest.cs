using System.Linq;
using Content.IntegrationTests.Tests.Helpers;
using Content.Server.Chat.Systems;
using Content.Server.Radio.EntitySystems;
using Content.Shared.Radio;
using Content.IntegrationTests.Fixtures;
using Content.Server.ADT.Silicons.StationAiOverhaul;
using Content.Server.ADT.StationAi;
using Content.Server.Power.Components;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.ADT.Language;
using Content.Shared.ADT.Medical.SuitSensors;
using Content.Shared.ADT.NanoChat;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Chat;
using Content.Shared.Inventory;
using Content.Shared.Power;
using Content.Shared.Radio.Components;
using Content.Shared.Silicons.Laws.Components;
using Content.Shared.Silicons.StationAi;
using Content.Shared.StationAi;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests.ADT;

public sealed class StationAiOverhaulSensorsTest : GameTest
{
    private EntityUid _brain;
    private StationAiProjectsComponent _data = default!;
    private StationAiEffectsSystem _effects = default!;

    private EntityCoordinates At(int x) => new(Pair.TestMap!.Grid.Owner, x + 0.5f, 0.5f);

    private void Prepare()
    {
        var map = Pair.TestMap!;
        var maps = SEntMan.System<SharedMapSystem>();
        for (var x = 1; x <= 25; x++)
            maps.SetTile(map.Grid, new Vector2i(x, 0), map.Tile.Tile);

        var core = SSpawnAtPosition("PlayerStationAiEmpty", At(0));
        var receiver = SEntMan.GetComponent<ApcPowerReceiverComponent>(core);
        receiver.NeedsPower = false;
        receiver.Powered = true;
        _brain = SSpawnAtPosition("StationAiBrain", At(0));
        var containers = SEntMan.System<SharedContainerSystem>();
        Assert.That(containers.Insert(_brain, containers.GetContainer(core, StationAiCoreComponent.Container)), Is.True);
        _data = SEntMan.GetComponent<StationAiProjectsComponent>(_brain);
        _data.ConnectedGrid = map.Grid.Owner;
        _data.PhysicalRam = 10;
        _effects = SEntMan.System<StationAiEffectsSystem>();
    }

    private void Grant(ProtoId<AiProjectDefinition> project)
    {
        var def = SProtoMan.Index(project);
        var state = _data.Projects[def.Number];
        state.Researched = true;
        state.Running = def.Toggle;
        SEntMan.System<StationAiProjectsSystem>().SetNetworkProgram(_data, def.Number, true);
        _data.RebuildModifiers();
    }

    private bool Use(AiProjectId id, EntityUid target)
    {
        var action = SEntMan.GetComponent<StationAiProgramActionsComponent>(_brain).Granted[id];
        var actions = SEntMan.System<SharedActionsSystem>();
        var component = SEntMan.GetComponent<EntityTargetActionComponent>(action);
        Assert.That(actions.ValidateEntityTarget(_brain, target, (action, component)), Is.True);
        Assert.That(actions.SetEventTarget(action, target), Is.True);
        var ev = actions.GetEvent(action)!;
        actions.PerformAction(_brain, (action, SEntMan.GetComponent<ActionComponent>(action)), ev);
        return ev.Handled;
    }

    internal sealed class RadioListenerSystem : TestListenerSystem<RadioReceiveEvent>;

    [Test]
    public async Task CoreKeepsExistingInterfacesAlongsidePrograms()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            var ui = SEntMan.System<SharedUserInterfaceSystem>();
            Assert.That(ui.HasUi(_brain, SiliconLawsUiKey.Key), Is.True);
            Assert.That(ui.HasUi(_brain, StationAiNanoChatUiKey.Key), Is.True);
            Assert.That(ui.HasUi(_brain, StationAiProgramUiKey.Projects), Is.True);
            Assert.That(ui.HasUi(_brain, StationAiProgramUiKey.Broadcast), Is.True);
            Assert.That(ui.HasUi(_brain, StationAiExtensionUiKey.Key), Is.True);
        });
    }

    [Test]
    public async Task CoordinateSensorFollowsWearerAndMode()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var person = SSpawnAtPosition("MobHuman", At(0));
            var other = SSpawnAtPosition("MobHuman", At(0));
            var suit = SSpawnAtPosition("ClothingUniformJumpsuitColorGrey", At(0));
            var inventory = SEntMan.System<InventorySystem>();
            var sensors = SEntMan.System<ADTSharedSuitSensorSystem>();
            Assert.That(inventory.TryEquip(person, suit, "jumpsuit", force: true), Is.True);
            sensors.SetSensor(suit, ADTSuitSensorMode.SensorCords);
            Assert.That(sensors.HasCoordinatesSensor(person), Is.True);
            Assert.That(sensors.HasCoordinatesSensor(other), Is.False);
            sensors.SetSensor(suit, ADTSuitSensorMode.SensorVitals);
            Assert.That(sensors.HasCoordinatesSensor(person), Is.False);
            sensors.SetSensor(suit, ADTSuitSensorMode.SensorCords);
            Assert.That(inventory.TryUnequip(person, "jumpsuit"), Is.True);
            Assert.That(sensors.HasCoordinatesSensor(person), Is.False);
        });
    }

    [Test]
    public async Task PrivateChannelRejectsGeneralRadioEvenForUnrestrictedReceivers()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            var speaker = SSpawnAtPosition("MobHuman", At(1));
            SEntMan.EnsureComponent<TelecomExemptComponent>(speaker);
            var receiver = SSpawnAtPosition("IntercomCommon", At(2));
            SEntMan.EnsureComponent<ActiveRadioComponent>(receiver).ReceiveAllChannels = true;
            SEntMan.EnsureComponent<TestListenerComponent>(receiver);
            var listener = SEntMan.System<RadioListenerSystem>();
            var radio = SEntMan.System<RadioSystem>();
            ProtoId<RadioChannelPrototype> common = "Common";
            radio.SendRadioMessage(speaker, "Private channel bypass", SProtoMan.Index(StationAiIntercomComponent.Channel), speaker);
            Assert.That(listener.Count(receiver), Is.Zero);
            const string name = "[Callsign] \"Pilot\"";
            SEntMan.System<MetaDataSystem>().SetEntityName(speaker, name);
            radio.SendRadioMessage(speaker, name, SProtoMan.Index(common), speaker);
            var received = listener.GetEvents(receiver).Single();
            var original = received.ChatMsg.Message.WrappedMessage;
            var eye = SEntMan.System<AiEyeTeleportSystem>();
            Assert.That(eye.TryAddRadioEyeLink(receiver, received.ChatMsg, in received), Is.Null);
            var linked = eye.TryAddRadioEyeLink(_brain, received.ChatMsg, in received);
            Assert.That(linked, Is.Not.Null);
            Assert.That(linked!.Message.WrappedMessage, Does.Contain($"[aieyelink=\"{FormattedMessage.EscapeStringParameter(name)}\""));
            Assert.That(linked.Message.WrappedMessage, Does.Contain(FormattedMessage.EscapeText(name)));
            Assert.That(received.ChatMsg.Message.WrappedMessage, Is.EqualTo(original));
        });
    }

    [Test]
    public async Task PrivateRadioReachesOnlyTheLinkedAiAndItsSelectedIntercom()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            Grant("Intercom");
            var device = SSpawnAtPosition("IntercomCommon", At(15));
            var other = SSpawnAtPosition("IntercomCommon", At(2));
            var speaker = SSpawnAtPosition("MobHuman", At(16));
            SEntMan.EnsureComponent<StationAiVisionComponent>(device);
            SComp<ApcPowerReceiverComponent>(device).Powered = true;
            SComp<ApcPowerReceiverComponent>(other).Powered = true;
            SEntMan.EnsureComponent<ActiveRadioComponent>(other).ReceiveAllChannels = true;
            foreach (var uid in new[] { _brain, device, other })
                SEntMan.EnsureComponent<TestListenerComponent>(uid);

            var listener = SEntMan.System<RadioListenerSystem>();
            var chat = SEntMan.System<ChatSystem>();
            var channel = SProtoMan.Index(StationAiIntercomComponent.Channel);
            var prefix = $"{SharedChatSystem.RadioChannelPrefix}{channel.KeyCode} ";
            var player = ServerSession!;
            var previous = player.AttachedEntity;
            Server.PlayerMan.SetAttachedEntity(player, _brain);
            try
            {
                void Say(EntityUid source, string text) => chat.TrySendInGameICMessage(source, text,
                    InGameICChatType.Speak, ChatTransmitRange.Normal);

                Assert.That(Use(AiProjectId.Intercom, device), Is.True);
                Say(speaker, "Incoming");
                var received = listener.GetEvents(_brain).Single();
                Assert.That(received.Channel.ID, Is.EqualTo(channel.ID));
                Assert.That(received.MessageSource, Is.EqualTo(device));
                Assert.That(received.Message, Does.Contain("Incoming"));
                Assert.That(listener.Count(other), Is.Zero);
                Say(speaker, prefix + "Rejected");
                Assert.That(listener.Count(_brain), Is.EqualTo(1));
                Assert.That(listener.Count(device), Is.Zero);

                SComp<LanguageSpeakerComponent>(_brain).CurrentLanguage = "SiliconCollectiveMind";
                Say(_brain, prefix + "Reply");
                var reply = listener.GetEvents(device).Single();
                Assert.That(reply.MessageSource, Is.EqualTo(_brain));
                Assert.That(reply.Message, Does.Contain("Reply"));
                Assert.That(reply.Language.Vocal, Is.True);
                Assert.That(listener.Count(_brain), Is.EqualTo(2));
                Assert.That(listener.Count(other), Is.Zero);
                Assert.That(SComp<RadioMicrophoneComponent>(device).Enabled, Is.False);
                Assert.That(SComp<IntercomComponent>(device).SupportedChannels, Does.Not.Contain(StationAiIntercomComponent.Channel));

                Assert.That(Use(AiProjectId.Intercom, other), Is.True);
                Say(_brain, prefix + "Switched");
                Assert.That(listener.Count(device), Is.EqualTo(1));
                Assert.That(listener.Count(other), Is.EqualTo(1));
                SComp<ApcPowerReceiverComponent>(other).Powered = false;
                Say(_brain, prefix + "No power");
                Assert.That(listener.Count(other), Is.EqualTo(1));
                _data.Projects[AiProjectId.Intercom].Running = false;
                SEntMan.System<StationAiProjectsSystem>().SetNetworkProgram(_data, AiProjectId.Intercom, false);
                SComp<ApcPowerReceiverComponent>(other).Powered = true;
                Say(_brain, prefix + "Disconnected");
                Assert.That(listener.Count(other), Is.EqualTo(1));
                Assert.That(listener.Count(_brain), Is.EqualTo(3));
            }
            finally
            {
                Server.PlayerMan.SetAttachedEntity(player, previous);
            }
        });
    }

    [Test]
    public async Task CameraSwitchedAwayEndsReception()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            Grant("Intercom");
            var device = SSpawnAtPosition("IntercomCommon", At(15));
            var camera = SEntMan.EnsureComponent<StationAiVisionComponent>(device);
            SEntMan.GetComponent<ApcPowerReceiverComponent>(device).Powered = true;
            Assert.That(Use(AiProjectId.Intercom, device), Is.True);
            var speaker = SSpawnAtPosition("MobHuman", At(16));
            var lang = SEntMan.System<SharedLanguageSystem>().GetLanguage("GalacticCommon");
            var speech = new EntitySpokeEvent(speaker, "word", "original", lang, null, null);
            Assert.That(_effects.IntercomMessage(_brain, speech)?.Radio.Message, Does.Contain("word"));
            SEntMan.System<SharedStationAiSystem>().SetVisionNetwork((device, camera), "AreaXenobio");
            Assert.That(_effects.IntercomMessage(_brain, speech), Is.Null);
            var overlay = SComp<StationAiOverlayComponent>(_brain);
            overlay.VisionNetwork = "AreaXenobio";
            Assert.That(_effects.IntercomMessage(_brain, speech)?.Radio.Message, Does.Contain("word"));
            overlay.VisionNetwork = null;
        });
    }

    [Test]
    public async Task ClearWhisperAtIntercomOverridesMuffledWhisperAtCore()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            Grant("Intercom");
            var device = SSpawnAtPosition("IntercomCommon", At(2));
            SEntMan.GetComponent<ApcPowerReceiverComponent>(device).Powered = true;
            Assert.That(Use(AiProjectId.Intercom, device), Is.True);
            var speaker = SSpawnAtPosition("MobHuman", At(3));
            var lang = SEntMan.System<SharedLanguageSystem>().GetLanguage("GalacticCommon");
            var whisper = new EntitySpokeEvent(speaker, "word", "original", lang, null, "muffled");
            Assert.That(_effects.IntercomMessage(_brain, whisper)?.Radio.Message, Is.EqualTo("word"));
        });
    }

    [Test]
    public async Task IntercomUsesOnePoweredDeviceAndPreservesWhisperPrivacy()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            Grant("Intercom");
            var device = SSpawnAtPosition("IntercomCommon", At(15));
            SEntMan.EnsureComponent<StationAiVisionComponent>(device);
            var receiver = SEntMan.GetComponent<ApcPowerReceiverComponent>(device);
            receiver.Powered = false;
            Assert.That(Use(AiProjectId.Intercom, device), Is.False);
            receiver.Powered = true;
            Assert.That(Use(AiProjectId.Intercom, device), Is.True);
            Assert.That(SEntMan.GetComponent<RadioMicrophoneComponent>(device).Enabled, Is.False);

            var speaker = SSpawnAtPosition("MobHuman", At(16));
            var language = SEntMan.System<SharedLanguageSystem>();
            var common = language.GetLanguage("GalacticCommon");
            var speech = new EntitySpokeEvent(speaker, "speech", "original", common, null, null);
            var whisper = new EntitySpokeEvent(speaker, "secret", "original", common, null, "muffled");
            var basic = _effects.IntercomMessage(_brain, speech)!.Value;
            Assert.That(basic.Recognized, Is.False);
            Assert.That(basic.Radio.MessageSource, Is.EqualTo(device));
            Assert.That(basic.Radio.ChatMsg.Message.Channel, Is.EqualTo(ChatChannel.Radio));
            var channel = SProtoMan.Index(StationAiIntercomComponent.Channel);
            Assert.That(basic.Radio.ChatMsg.Message.WrappedMessage, Does.Contain(channel.LocalizedName).And.Contain("speech"));
            Assert.That(_effects.IntercomMessage(_brain, whisper)?.Radio.Message, Is.EqualTo("secret"));
            var unknown = new EntitySpokeEvent(speaker, "secret", "original", language.GetLanguage("CodeSpeak"), null, null);
            Assert.That(_effects.IntercomMessage(_brain, unknown), Is.Null);

            var transform = SEntMan.System<SharedTransformSystem>();
            var map = Pair.TestMap!;
            var maps = SEntMan.System<SharedMapSystem>();
            var otherGrid = maps.CreateGridEntity(map.MapId);
            maps.SetTile(otherGrid, new Vector2i(15, 2), map.Tile.Tile);
            transform.SetCoordinates(speaker, new EntityCoordinates(otherGrid.Owner, 15.5f, 2.5f));
            Assert.That(_effects.IntercomMessage(_brain, speech), Is.Null);
            transform.SetCoordinates(speaker, At(18));
            var faint = _effects.IntercomMessage(_brain, whisper);
            Assert.That(faint?.Radio.Message, Is.EqualTo("muffled"));
            transform.SetCoordinates(speaker, At(21));
            Assert.That(_effects.IntercomMessage(_brain, speech)?.Radio.Message, Is.EqualTo("speech"));
            Assert.That(_effects.IntercomMessage(_brain, whisper), Is.Null);
            transform.SetCoordinates(speaker, At(22));
            Assert.That(_effects.IntercomMessage(_brain, speech), Is.Null);
            Grant("IntercomRange");
            transform.SetCoordinates(speaker, At(24));
            var analysis = _effects.IntercomMessage(_brain, speech)!.Value;
            Assert.That(analysis.Recognized, Is.True);
            Assert.That(analysis.Radio.ChatMsg.Message.WrappedMessage, Does.Contain("speech").And.Contain("ΔX 9"));
            Assert.That(_effects.IntercomMessage(_brain, whisper), Is.Null);
            transform.SetCoordinates(speaker, At(25));
            Assert.That(_effects.IntercomMessage(_brain, speech), Is.Null);
            transform.SetCoordinates(speaker, At(18));
            var distant = _effects.IntercomMessage(_brain, whisper)!.Value;
            Assert.That(distant.Recognized, Is.False);
            Assert.That(distant.Radio.Message, Is.EqualTo("muffled"));
            Assert.That(distant.Radio.ChatMsg.Message.WrappedMessage, Does.Not.Contain("secret"));
            receiver.Powered = false;
            Assert.That(_effects.IntercomMessage(_brain, speech), Is.Null);
            receiver.Powered = true;

            var other = SSpawnAtPosition("IntercomCommon", At(2));
            SEntMan.GetComponent<ApcPowerReceiverComponent>(other).Powered = true;
            Assert.That(Use(AiProjectId.Intercom, other), Is.True);
            Assert.That(_effects.IntercomMessage(_brain, speech), Is.Null);
            transform.SetCoordinates(speaker, At(3));
            Assert.That(_effects.IntercomMessage(_brain, speech), Is.Null, "Local speech must not be delivered twice.");
            Assert.That(Use(AiProjectId.Intercom, other), Is.True);
            Assert.That(SEntMan.HasComponent<StationAiIntercomComponent>(_brain), Is.False);
            Assert.That(Use(AiProjectId.Intercom, device), Is.True);
            _data.Projects[AiProjectId.Intercom].Running = false;
            SEntMan.System<StationAiProjectsSystem>().SetNetworkProgram(_data, AiProjectId.Intercom, false);
            Assert.That(SEntMan.HasComponent<StationAiIntercomComponent>(_brain), Is.False);
            Assert.That(_effects.IntercomMessage(_brain, speech), Is.Null);
        });
    }

    [Test]
    public async Task PowerScanRequiresCameraCoverageAndIgnoresDistantLoads()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            var target = SSpawnAtPosition("IntercomCommon", At(2));
            var hidden = SSpawnAtPosition("IntercomCommon", At(18));
            var receiver = SEntMan.GetComponent<ApcPowerReceiverComponent>(target);
            receiver.NeedsPower = true;
            receiver.PowerDisabled = false;
            receiver.Powered = false;
            receiver.Load = 123;
            Assert.That(_effects.PowerReport(_brain, target), Is.Null);

            Grant("ScanBlackouts");
            Assert.That(_data.Modifier(AiModifier.ScanBlackouts), Is.EqualTo(4));
            Assert.That(Use(AiProjectId.ScanBlackouts, target), Is.True);
            Assert.That(_effects.PowerReport(_brain, hidden), Is.Null);
            var report = _effects.PowerReport(_brain, target);
            Assert.That(report, Does.Contain(Loc.GetString("adt-ai-scan-blackouts", ("count", 1))));
            Assert.That(report, Does.Contain(Loc.GetString("adt-ai-scan-load", ("load", 123), ("supplied", 0))));

            var edge = SSpawnAtPosition("IntercomCommon", At(6));
            var edgeReceiver = SComp<ApcPowerReceiverComponent>(edge);
            edgeReceiver.NeedsPower = true;
            edgeReceiver.PowerDisabled = false;
            edgeReceiver.Powered = false;
            edgeReceiver.Load = 200;
            report = _effects.PowerReport(_brain, target);
            Assert.That(report, Does.Contain(Loc.GetString("adt-ai-scan-blackouts", ("count", 2))));
            Assert.That(report, Does.Contain(Loc.GetString("adt-ai-scan-load", ("load", 323), ("supplied", 0))));

            var distant = SSpawnAtPosition("IntercomCommon", At(7));
            SEntMan.GetComponent<ApcPowerReceiverComponent>(distant).Load = 500;
            Assert.That(_effects.PowerReport(_brain, target), Is.EqualTo(report));
            _data.ConnectedGrid = null;
            Assert.That(_effects.PowerReport(_brain, target), Is.Null);
        });
    }

    [Test]
    public async Task InterruptedIntercomRequiresANewSelection()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            Grant("Intercom");
            var device = SSpawnAtPosition("IntercomCommon", At(2));
            var receiver = SEntMan.GetComponent<ApcPowerReceiverComponent>(device);
            receiver.Powered = true;
            Assert.That(Use(AiProjectId.Intercom, device), Is.True);
            var link = SEntMan.GetComponent<StationAiIntercomComponent>(_brain);
            receiver.Powered = false;
            var power = new PowerChangedEvent(false, 0f);
            SEntMan.EventBus.RaiseLocalEvent(device, ref power);
            Assert.That(link.Running, Is.False);
            receiver.Powered = true;
        });
        await RunTicksSync(1);
        await Server.WaitAssertion(() => Assert.That(SEntMan.HasComponent<StationAiIntercomComponent>(_brain), Is.False));
    }
}
