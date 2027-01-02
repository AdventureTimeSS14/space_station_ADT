#nullable enable

using System;
using System.Linq;
using System.Numerics;
using Content.Client.UserInterface.Systems.Chat;
using Content.Client.UserInterface.Systems.Chat.Widgets;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.IntegrationTests.Tests.Atmos;
using Content.IntegrationTests.Tests.Helpers;
using Content.IntegrationTests.Tests.Interaction;
using Content.Server.ADT.Silicons.StationAiOverhaul;
using Content.Server.Chat.Systems;
using Content.Server.Power.Components;
using Content.Server.Radio.EntitySystems;
using Content.Server.Research.Systems;
using Content.Server.Station.Systems;
using Content.Server.Temperature.Systems;
using Content.Server.Telephone;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.ADT.Construction;
using Content.Shared.ADT.Construction.Events;
using Content.Shared.ADT.Medical.SuitSensors;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Atmos;
using Content.Shared.Cargo.Components;
using Content.Shared.Chat;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Destructible;
using Content.Shared.Emp;
using Content.Shared.Inventory;
using Content.Shared.Holopad;
using Content.Shared.Movement.Components;
using Content.Shared.Power;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Radio;
using Content.Shared.Radio.Components;
using Content.Shared.Radio.EntitySystems;
using Content.Shared.Research.Components;
using Content.Shared.Silicons.Borgs;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Speech.Components;
using Content.Shared.Speech.EntitySystems;
using Content.Shared.Storage;
using Content.Shared.Temperature.Components;
using Content.Shared.Telephone;
using Content.Shared.Tests;
using Content.Shared.Wires;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Input;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests.ADT;

[TestFixture]
public sealed class StationAiOverhaulTest : GameTest
{
    [SidedDependency(Side.Server)] private readonly ItemSlotsSystem _slots = null!;
    [SidedDependency(Side.Server)] private readonly StationSystem _stations = null!;
    [SidedDependency(Side.Server)] private readonly StationAiProjectsSystem _projects = null!;

    [TestPrototypes]
    private const string Station = @"
- type: entity
  id: ADTAiTestStation
  components:
  - type: StationData
  - type: StationBankAccount
    increasePerSecond: 0
";

    public override async Task DoSetup()
    {
        await base.DoSetup();
        var map = await Pair.CreateTestMap();
        await Server.WaitPost(() =>
        {
            var maps = SEntMan.System<SharedMapSystem>();
            for (var x = 1; x <= 2; x++)
                maps.SetTile(map.Grid, new Vector2i(x, 0), map.Tile.Tile);
        });
    }

    private EntityCoordinates At(int x) => new(TestMap!.Grid.Owner, x + 0.5f, 0.5f);

    private EntityUid SpawnPowered(string prototype, EntityCoordinates coords)
    {
        var machine = SEntMan.SpawnAttachedTo(prototype, coords);
        SupplyPower(machine);
        return machine;
    }

    private void SupplyPower(EntityUid machine)
    {
        SEntMan.System<SharedPowerReceiverSystem>().SetNeedsPower(machine, false);
        SComp<ApcPowerReceiverComponent>(machine).Powered = true;
    }

    private void InsertBrain(EntityUid brain, EntityUid holder)
    {
        var slot = SComp<StationAiHolderComponent>(holder).Slot;
        Assert.That(_slots.TryInsert(holder, slot, brain, null), Is.True);
    }

    private EntityUid CreateAi(int x, out EntityUid core)
    {
        core = SpawnPowered("PlayerStationAiEmpty", At(x));
        var brain = SSpawnAtPosition("StationAiBrain", At(x));
        InsertBrain(brain, core);
        return brain;
    }

    #region Сеть станции

    private EntityUid CreateStation()
    {
        var station = SEntMan.Spawn("ADTAiTestStation", TestMap!.MapCoords);
        _stations.AddGridToStation(station, TestMap.Grid);
        return station;
    }

    private EntityCoordinates AddGrid(EntityUid station)
    {
        var maps = SEntMan.System<SharedMapSystem>();
        var grid = maps.CreateGridEntity(TestMap!.MapId);
        maps.SetTile(grid, Vector2i.Zero, TestMap.Tile.Tile);
        _stations.AddGridToStation(station, grid);
        return new EntityCoordinates(grid.Owner, new Vector2(0.5f));
    }

    [Test]
    public async Task SharedNetworkCountsEachCoreAndCabinetOnce()
    {
        await Server.WaitAssertion(() =>
        {
            var station = CreateStation();
            var first = SComp<StationAiProjectsComponent>(CreateAi(0, out _));
            var local = SComp<StationAiServerComponent>(SSpawnAtPosition("ADTStationAiServer", At(1)));
            var remote = SComp<StationAiServerComponent>(SEntMan.SpawnAttachedTo("ADTStationAiServer", AddGrid(station)));
            local.Cpu = 6;
            local.Ram = 15;
            local.Watts = 125;
            local.TemperatureC = 34;
            remote.Cpu = 12;
            remote.Ram = 24;
            remote.Watts = 400;
            remote.TemperatureC = 59;
            _projects.Update(1);
            var initialCpu = first.Cpu;
            var initialRam = first.Ram;
            Assert.That(initialCpu, Is.EqualTo(1 + local.Cpu + remote.Cpu));
            Assert.That(initialRam, Is.EqualTo(1 + local.Ram + remote.Ram));

            var brain = CreateAi(2, out _);
            var second = SComp<StationAiProjectsComponent>(brain);
            _projects.Update(1);
            Assert.That(second.Network, Is.SameAs(first.Network));
            Assert.That(first.Cpu, Is.EqualTo(initialCpu + 1));
            Assert.That(first.Ram, Is.EqualTo(initialRam + 1));
            Assert.That(first.PhysicalCpu + second.PhysicalCpu, Is.EqualTo(first.Cpu));
            Assert.That(first.PhysicalRam + second.PhysicalRam, Is.EqualTo(first.Ram));
            Assert.That(first.Load, Is.EqualTo(local.Watts + remote.Watts));
            Assert.That(first.PeakTemperature, Is.EqualTo(remote.TemperatureC));
            Assert.That(second.Load, Is.EqualTo(first.Load));
            Assert.That(second.PeakTemperature, Is.EqualTo(first.PeakTemperature));

            InsertBrain(brain, SSpawnAtPosition("Intellicard", At(2)));
            _projects.Update(1);
            Assert.That(first.Cpu, Is.EqualTo(initialCpu));
            Assert.That(first.Ram, Is.EqualTo(initialRam));
            Assert.That(second.Cpu, Is.Zero);
            Assert.That(second.Ram, Is.Zero);
        });
    }

    [Test]
    public async Task CpuSharesPayOnlySelectedDestinations()
    {
        await Server.WaitAssertion(() =>
        {
            var bank = SComp<StationBankAccountComponent>(CreateStation());
            var database = SComp<ResearchServerComponent>(SpawnPowered("ResearchAndDevelopmentServer", At(1)));
            var data = SComp<StationAiProjectsComponent>(CreateAi(0, out _));
            _projects.Update(1);
            var money = bank.Accounts[bank.PrimaryAccount];
            var points = database.Points;

            data.SciencePercent = 100;
            _projects.Update(200);
            Assert.That(database.Points, Is.GreaterThan(points));
            Assert.That(bank.Accounts[bank.PrimaryAccount], Is.EqualTo(money));

            points = database.Points;
            data.SciencePercent = 0;
            data.CargoPercent = 100;
            _projects.Update(200);
            Assert.That(database.Points, Is.EqualTo(points));
            Assert.That(bank.Accounts[bank.PrimaryAccount], Is.GreaterThan(money));

            money = bank.Accounts[bank.PrimaryAccount];
            data.CargoPercent = 0;
            _projects.Update(200);
            Assert.That(database.Points, Is.EqualTo(points));
            Assert.That(bank.Accounts[bank.PrimaryAccount], Is.EqualTo(money));
        });
    }

    [Test]
    public async Task DetachedGridUsesItsOwnNetworkUntilReattached()
    {
        await Server.WaitAssertion(() =>
        {
            var data = SComp<StationAiProjectsComponent>(CreateAi(0, out _));
            var network = data.Network;
            var station = CreateStation();
            _projects.Update(1);
            Assert.That(network.Owner, Is.EqualTo(station));
            data.SciencePercent = 50;

            _stations.RemoveGridFromStation(station, TestMap!.Grid);
            _projects.Update(1);
            Assert.That(data.Network.Owner, Is.EqualTo(TestMap.Grid.Owner));
            Assert.That(data.SciencePercent, Is.Zero);
            Assert.That(network.Brains, Is.Empty);

            _stations.AddGridToStation(station, TestMap.Grid);
            _projects.Update(1);
            Assert.That(data.Network, Is.SameAs(network));
            Assert.That(data.SciencePercent, Is.EqualTo(50));
        });
    }

    [Test]
    public async Task MovingAnAiBetweenStationsKeepsCpuSettingsSeparate()
    {
        await Server.WaitAssertion(() =>
        {
            CreateStation();
            var brain = CreateAi(0, out var core);
            var data = SComp<StationAiProjectsComponent>(brain);
            _projects.Update(1);
            data.CargoPercent = 30;
            var original = data.Network;

            var destination = SEntMan.Spawn("ADTAiTestStation", TestMap!.MapCoords);
            InsertBrain(brain, SpawnPowered("PlayerStationAiEmpty", AddGrid(destination)));
            _projects.Update(1);
            Assert.That(data.Network.Owner, Is.EqualTo(destination));
            Assert.That(data.CargoPercent, Is.Zero);
            data.CargoPercent = 60;

            InsertBrain(brain, core);
            _projects.Update(1);
            Assert.That(data.Network, Is.SameAs(original));
            Assert.That(data.CargoPercent, Is.EqualTo(30));
        });
    }

    [Test]
    public async Task StationKeepsCpuSettingsAfterTheLastAiIsDestroyed()
    {
        await Server.WaitAssertion(() =>
        {
            var station = CreateStation();
            var brain = CreateAi(0, out var core);
            _projects.Update(1);
            var network = SComp<StationAiProjectsComponent>(brain).Network;
            network.SciencePercent = 20;
            network.CargoPercent = 30;
            SEntMan.System<SharedDestructibleSystem>().DestroyEntity(core);
            SEntMan.DeleteEntity(core);
            Assert.That(SEntMan.EntityExists(brain), Is.False);
            Assert.That(network.Brains, Is.Empty);
            _projects.Update(1);
            Assert.That(SComp<StationAiProjectNetworkComponent>(station).Network, Is.SameAs(network));

            var replacement = SComp<StationAiProjectsComponent>(CreateAi(1, out _));
            _projects.Update(1);
            Assert.That(replacement.Network, Is.SameAs(network));
            Assert.That(replacement.SciencePercent, Is.EqualTo(20));
            Assert.That(replacement.CargoPercent, Is.EqualTo(30));
        });
    }

    [Test]
    public async Task DebugCoreOverridesNetworkResourcesOnlyWhileOccupied()
    {
        await Server.WaitAssertion(() =>
        {
            var data = SComp<StationAiProjectsComponent>(CreateAi(0, out _));
            var core = SpawnPowered("ADTPlayerStationAiDebug", At(1));
            _projects.Update(1);
            var cpu = data.Cpu;
            var ram = data.Ram;
            var debug = SComp<StationAiDebugCoreComponent>(core);
            debug.Resources = 42;
            var other = SSpawnAtPosition("StationAiBrain", At(1));
            InsertBrain(other, core);
            _projects.Update(1);
            Assert.That(data.Cpu, Is.EqualTo(debug.Resources));
            Assert.That(data.Ram, Is.EqualTo(debug.Resources));
            Assert.That(data.PhysicalCpu, Is.EqualTo(cpu));

            SEntMan.DeleteEntity(other);
            _projects.Update(1);
            Assert.That(data.Cpu, Is.EqualTo(cpu));
            Assert.That(data.Ram, Is.EqualTo(ram));
        });
    }

    #endregion

    #region Управление и связь

    private EntityUid CreateBroadcastPad(int x)
    {
        var pad = SpawnPowered("Holopad", At(x));
        SEntMan.System<AccessReaderSystem>().SetActive(SEntity<AccessReaderComponent>(pad), false);
        return pad;
    }

    private void StartBroadcast(EntityUid pad, EntityUid user)
    {
        var message = new HolopadStartBroadcastMessage { Actor = user };
        SEntMan.EventBus.RaiseLocalEvent(pad, message);
    }

    [TestCase(false, 180)]
    [TestCase(true, 90)]
    public async Task EmergencyBroadcastCooldownUsesAiResearchOnEveryHolopad(bool researched, int seconds)
    {
        await Server.WaitAssertion(() =>
        {
            var brain = CreateAi(0, out var core);
            var first = CreateBroadcastPad(1);
            var second = CreateBroadcastPad(2);
            _projects.Update(1);
            var data = SComp<StationAiProjectsComponent>(brain);
            data.Projects[AiProjectId.BroadcastCooldown].Researched = researched;
            data.RebuildModifiers();
            var definition = _projects.Catalog[AiProjectId.BroadcastCooldown];
            Assert.That(definition.Action, Is.Null);
            Assert.That(definition.Recharge, Is.Zero);
            Assert.That(definition.Toggle, Is.False);
            Assert.That(SProtoMan.HasIndex<EntityPrototype>("ADTActionAiBroadcast"), Is.False);

            StartBroadcast(first, brain);

            Assert.That(SComp<TelephoneComponent>(core).LinkedTelephones, Is.EquivalentTo(new[] { first, second }));
            foreach (var pad in new[] { core, first, second })
            {
                var holopad = SComp<HolopadComponent>(pad);
                Assert.That(holopad.ControlLockoutCoolDownEndTime - SGameTiming.CurTime, Is.EqualTo(TimeSpan.FromSeconds(seconds)));
                Assert.That(holopad.ControlLockoutEndTime - SGameTiming.CurTime, Is.EqualTo(holopad.ControlLockoutDuration));
                Assert.That(holopad.ControlLockoutCoolDown, Is.EqualTo(TimeSpan.FromSeconds(180)));
            }
        });
    }

    [Test]
    public async Task EmergencyBroadcastCooldownDoesNotApplyToCrew()
    {
        await Server.WaitAssertion(() =>
        {
            var brain = CreateAi(0, out _);
            var first = CreateBroadcastPad(1);
            var second = CreateBroadcastPad(2);
            var person = SSpawnAtPosition("MobHuman", At(1));
            _projects.Update(1);
            var data = SComp<StationAiProjectsComponent>(brain);
            data.Projects[AiProjectId.BroadcastCooldown].Researched = true;
            data.RebuildModifiers();

            StartBroadcast(first, person);

            Assert.That(SComp<TelephoneComponent>(first).LinkedTelephones, Does.Contain(second));
            foreach (var pad in new[] { first, second })
                Assert.That(SComp<HolopadComponent>(pad).ControlLockoutCoolDownEndTime - SGameTiming.CurTime,
                    Is.EqualTo(TimeSpan.FromSeconds(180)));
        });
    }

    [Test]
    public async Task EmergencyBroadcastRejectsAnotherBroadcastDuringTheReducedCooldown()
    {
        await Server.WaitAssertion(() =>
        {
            var brain = CreateAi(0, out var core);
            var pad = CreateBroadcastPad(1);
            _projects.Update(1);
            var data = SComp<StationAiProjectsComponent>(brain);
            data.Projects[AiProjectId.BroadcastCooldown].Researched = true;
            data.RebuildModifiers();
            StartBroadcast(pad, brain);
            var end = SComp<HolopadComponent>(pad).ControlLockoutCoolDownEndTime;
            SEntMan.System<TelephoneSystem>().TerminateTelephoneCalls(SEntity<TelephoneComponent>(core));

            StartBroadcast(pad, brain);

            Assert.That(SComp<TelephoneComponent>(core).LinkedTelephones, Is.Empty);
            Assert.That(SComp<HolopadComponent>(pad).ControlLockoutCoolDownEndTime, Is.EqualTo(end));
        });
    }

    [Test]
    public async Task BroadcastProtectionExtendsTheNativeControlLockout()
    {
        await Server.WaitAssertion(() =>
        {
            var brain = CreateAi(0, out var core);
            var pad = CreateBroadcastPad(1);
            _projects.Update(1);
            var data = SComp<StationAiProjectsComponent>(brain);
            data.Projects[AiProjectId.BroadcastCooldown].Researched = true;
            var extension = SProtoMan.Index<AiProjectDefinition>("BroadcastDuration");
            data.Projects[extension.Number].Researched = true;
            data.RebuildModifiers();

            StartBroadcast(pad, brain);

            foreach (var uid in new[] { core, pad })
            {
                var holopad = SComp<HolopadComponent>(uid);
                Assert.That(holopad.ControlLockoutEndTime - SGameTiming.CurTime, Is.EqualTo(TimeSpan.FromSeconds(100)));
                Assert.That(holopad.ControlLockoutCoolDownEndTime - SGameTiming.CurTime, Is.EqualTo(TimeSpan.FromSeconds(90)));
            }
        });
    }

    private static void CheckEyeInput(IEntityManager entities, EntityUid brain, EntityUid eye, bool remote)
    {
        Assert.That(entities.HasComponent<InputMoverComponent>(eye), Is.EqualTo(remote));
        Assert.That(entities.HasComponent<RelayInputMoverComponent>(brain), Is.EqualTo(remote));
        Assert.That(entities.HasComponent<MovementRelayTargetComponent>(eye), Is.EqualTo(remote));
        if (remote)
            Assert.That(entities.GetComponent<RelayInputMoverComponent>(brain).RelayEntity, Is.EqualTo(eye));
    }

    [Test]
    public async Task EyeMovementRelayFollowsRemoteModeOnServerAndClient()
    {
        EntityUid brain = default;
        EntityUid core = default;
        EntityUid? previous = null;
        var netBrain = NetEntity.Invalid;
        var netEye = NetEntity.Invalid;
        await Server.WaitAssertion(() =>
        {
            brain = CreateAi(0, out core);
            CheckEyeInput(SEntMan, brain, SComp<StationAiCoreComponent>(core).RemoteEntity!.Value, true);
            previous = ServerSession!.AttachedEntity;
            Server.PlayerMan.SetAttachedEntity(ServerSession, brain);
            netBrain = SEntMan.GetNetEntity(brain);
        });
        try
        {
            await Pair.RunTicksSync(10);
            for (var i = 0; i < 3; i++)
            {
                foreach (var remote in new[] { false, true })
                {
                    await Server.WaitAssertion(() =>
                    {
                        var ai = SComp<StationAiCoreComponent>(core);
                        SEntMan.System<SharedStationAiSystem>().SwitchRemoteEntityMode((core, ai), remote);
                        var eye = ai.RemoteEntity!.Value;
                        CheckEyeInput(SEntMan, brain, eye, remote);
                        netEye = SEntMan.GetNetEntity(eye);
                    });
                    await Pair.RunTicksSync(10);
                    await Client.WaitAssertion(() =>
                    {
                        CheckEyeInput(CEntMan, CEntMan.GetEntity(netBrain), CEntMan.GetEntity(netEye), remote);
                    });
                }
            }
        }
        finally
        {
            await Server.WaitPost(() => Server.PlayerMan.SetAttachedEntity(ServerSession!, previous));
        }
    }

    internal sealed class RadioListenerSystem : TestListenerSystem<RadioReceiveEvent>;

    [Test]
    public async Task PrivateIntercomChatChannelAppearsAfterResearchAndClearsWhenDisconnected()
    {
        EntityUid brain = default;
        EntityUid? previous = null;
        ChatBox chat = null!;
        Button privateChannel = null!;
        await Server.WaitPost(() =>
        {
            brain = CreateAi(0, out _);
            previous = ServerSession!.AttachedEntity;
            Server.PlayerMan.SetAttachedEntity(ServerSession, brain);
            _projects.Update(1);
        });
        try
        {
            await Pair.RunTicksSync(10);
            await Client.WaitAssertion(() =>
            {
                chat = new ChatBox();
                var controller = Client.ResolveDependency<IUserInterfaceManager>().GetUIController<ChatUIController>();
                Assert.That(controller.IntercomChannel, Is.Null);
            });
            await Server.WaitPost(() =>
            {
                var data = SComp<StationAiProjectsComponent>(brain);
                data.Projects[AiProjectId.Intercom].Researched = true;
                data.RebuildModifiers();
                _projects.Update(1);
            });
            await Pair.RunTicksSync(10);
            await Client.WaitAssertion(() =>
            {
                var controller = Client.ResolveDependency<IUserInterfaceManager>().GetUIController<ChatUIController>();
                Assert.That(controller.IntercomChannel?.ID, Is.EqualTo(StationAiIntercomComponent.Channel.Id));
                var selector = chat.ChatInput.ChannelSelector;
                selector.Popup.SetChannels(ChatSelectChannel.Local | ChatSelectChannel.Radio);
                privateChannel = selector.Popup.Children.Single().Children.OfType<Button>()
                    .Single(button => button.Text?.Contains(controller.IntercomChannel!.LocalizedName) == true);
            });
            foreach (var state in new[] { BoundKeyState.Down, BoundKeyState.Up })
            {
                await Client.DoGuiEvent(privateChannel, new GUIBoundKeyEventArgs(EngineKeyFunctions.UIClick,
                    state, default, default, Vector2.Zero, Vector2.Zero));
            }
            await Client.WaitAssertion(() =>
            {
                var selector = chat.ChatInput.ChannelSelector;
                Assert.That(selector.SelectedRadio?.ID, Is.EqualTo(StationAiIntercomComponent.Channel.Id));
                var channel = CProtoMan.Index(StationAiIntercomComponent.Channel);
                Assert.That(selector.PrefixRadioMessage("Reply"), Is.EqualTo($":{channel.KeyCode} Reply"));
                selector.Select(ChatSelectChannel.Radio);
                Assert.That(selector.SelectedRadio, Is.Null);
                Assert.That(selector.PrefixRadioMessage("Common"), Is.EqualTo(";Common"));
            });
            foreach (var state in new[] { BoundKeyState.Down, BoundKeyState.Up })
            {
                await Client.DoGuiEvent(privateChannel, new GUIBoundKeyEventArgs(EngineKeyFunctions.UIClick,
                    state, default, default, Vector2.Zero, Vector2.Zero));
            }
            await Server.WaitPost(() =>
            {
                var containers = SEntMan.System<SharedContainerSystem>();
                Assert.That(containers.TryRemoveFromContainer(brain), Is.True);
                _projects.Update(1);
            });
            await Pair.RunTicksSync(10);
            await Client.WaitAssertion(() =>
            {
                var controller = Client.ResolveDependency<IUserInterfaceManager>().GetUIController<ChatUIController>();
                Assert.That(controller.IntercomChannel, Is.Null);
                Assert.That(chat.ChatInput.ChannelSelector.SelectedRadio, Is.Null);
            });
        }
        finally
        {
            await Client.WaitPost(() => chat?.Dispose());
            await Server.WaitPost(() => Server.PlayerMan.SetAttachedEntity(ServerSession!, previous));
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task PrivateIntercomAiCanReplyWithoutTelecomAfterResearch(bool upgraded)
    {
        await Server.WaitAssertion(() =>
        {
            CreateStation();
            var brain = CreateAi(0, out _);
            var intercom = SEntity<IntercomComponent>(SpawnPowered("IntercomCommon", At(2)));
            var common = SpawnPowered("IntercomCommon", At(1));
            var otherStation = SEntMan.Spawn("ADTAiTestStation", TestMap!.MapCoords);
            var otherIntercom = SEntity<IntercomComponent>(SpawnPowered("IntercomCommon", AddGrid(otherStation)));
            var person = SSpawnAtPosition("MobHuman", At(1));
            SEntMan.EnsureComponent<ActiveRadioComponent>(person).ReceiveAllChannels = true;
            _projects.Update(1);
            var data = SComp<StationAiProjectsComponent>(brain);
            data.Projects[AiProjectId.Intercom].Researched = true;
            if (upgraded)
            {
                ProtoId<AiProjectDefinition> rangeProject = "IntercomRange";
                data.Projects[SProtoMan.Index(rangeProject).Number].Researched = true;
            }
            data.RebuildModifiers();
            _projects.Update(1);
            var channel = SProtoMan.Index(StationAiIntercomComponent.Channel);
            Assert.That(SComp<IntrinsicRadioTransmitterComponent>(brain).Channels, Does.Contain(StationAiIntercomComponent.Channel));
            Assert.That(SEntMan.HasComponent<TelecomExemptComponent>(brain), Is.False);
            foreach (var target in new[] { intercom, otherIntercom })
            {
                var select = new SelectIntercomChannelMessage(channel.ID) { Actor = brain };
                SEntMan.EventBus.RaiseLocalEvent(target, select);
                var speaker = new ToggleIntercomSpeakerMessage(true) { Actor = brain };
                SEntMan.EventBus.RaiseLocalEvent(target, speaker);
            }
            foreach (var uid in new[] { intercom.Owner, otherIntercom.Owner, common, person })
                SEntMan.EnsureComponent<TestListenerComponent>(uid);
            var listener = SEntMan.System<RadioListenerSystem>();
            SEntMan.System<ChatSystem>().TrySendInGameICMessage(brain, $":{channel.KeyCode} Intercom reply", InGameICChatType.Speak,
                ChatTransmitRange.Normal);
            Assert.That(listener.GetEvents(intercom).Single().Message, Does.Contain("Intercom reply"));
            foreach (var uid in new[] { otherIntercom.Owner, common, person })
                Assert.That(listener.GetEvents(uid), Is.Empty);

            listener.Clear(intercom);
            var radio = SEntMan.System<RadioSystem>();
            radio.SendRadioMessage(person, "Forged reply", channel, person);
            Assert.That(listener.GetEvents(intercom), Is.Empty);

            SEntMan.System<SharedPowerReceiverSystem>().SetNeedsPower(intercom, true);
            SComp<ApcPowerReceiverComponent>(intercom).Powered = false;
            radio.SendRadioMessage(brain, "Unpowered speaker", channel, brain);
            Assert.That(listener.GetEvents(intercom), Is.Empty);
        });
    }

    [Test]
    public async Task PrivateIntercomChannelRequiresPassiveResearchAndAiActor()
    {
        await Server.WaitAssertion(() =>
        {
            var brain = CreateAi(0, out _);
            var person = SSpawnAtPosition("MobHuman", At(1));
            var intercom = SEntity<IntercomComponent>(SpawnPowered("IntercomCommon", At(2)));
            var devices = SEntMan.System<SharedRadioDeviceSystem>();
            var channel = StationAiIntercomComponent.Channel;
            _projects.Update(1);
            Assert.That(devices.GetIntercomChannels(intercom, brain), Does.Not.Contain(channel));

            var denied = new SelectIntercomChannelMessage(channel) { Actor = brain };
            SEntMan.EventBus.RaiseLocalEvent(intercom, denied);
            Assert.That(intercom.Comp.CurrentChannel, Is.Not.EqualTo(channel));

            var data = SComp<StationAiProjectsComponent>(brain);
            data.Projects[AiProjectId.Intercom].Researched = true;
            data.RebuildModifiers();
            _projects.Update(1);
            Assert.That(data.Projects[AiProjectId.Intercom].Running, Is.False);
            Assert.That(devices.GetIntercomChannels(intercom, brain), Does.Contain(channel));
            Assert.That(devices.GetIntercomChannels(intercom, person), Does.Not.Contain(channel));

            denied = new SelectIntercomChannelMessage(channel) { Actor = person };
            SEntMan.EventBus.RaiseLocalEvent(intercom, denied);
            Assert.That(intercom.Comp.CurrentChannel, Is.Not.EqualTo(channel));

            var selected = new SelectIntercomChannelMessage(channel) { Actor = brain };
            SEntMan.EventBus.RaiseLocalEvent(intercom, selected);
            Assert.That(intercom.Comp.CurrentChannel, Is.EqualTo(channel));
            Assert.That(SComp<RadioMicrophoneComponent>(intercom).BroadcastChannel, Is.EqualTo(channel));
            SEntMan.System<EncryptionKeySystem>().UpdateChannels(intercom, SComp<EncryptionKeyHolderComponent>(intercom));
            Assert.That(intercom.Comp.CurrentChannel, Is.EqualTo(channel));

            var speaker = new ToggleIntercomSpeakerMessage(true) { Actor = brain };
            SEntMan.EventBus.RaiseLocalEvent(intercom, speaker);
            Assert.That(SComp<ActiveRadioComponent>(intercom).Channels, Is.EquivalentTo(new[] { channel }));
            selected = new SelectIntercomChannelMessage("Common") { Actor = person };
            SEntMan.EventBus.RaiseLocalEvent(intercom, selected);
            Assert.That(SComp<ActiveRadioComponent>(intercom).Channels, Is.EquivalentTo(new ProtoId<RadioChannelPrototype>[] { "Common" }));
        });
    }

    [Test]
    public async Task PrivateIntercomRelaysOnlyToAiOnItsStation()
    {
        await Server.WaitAssertion(() =>
        {
            CreateStation();
            var brain = CreateAi(0, out _);
            var otherStation = SEntMan.Spawn("ADTAiTestStation", TestMap!.MapCoords);
            var otherCoords = AddGrid(otherStation);
            var otherCore = SpawnPowered("PlayerStationAiEmpty", otherCoords);
            var otherBrain = SSpawnAtPosition("StationAiBrain", otherCoords);
            InsertBrain(otherBrain, otherCore);
            var person = SSpawnAtPosition("MobHuman", At(1));
            var intercom = SEntity<IntercomComponent>(SpawnPowered("IntercomCommon", At(2)));
            var receiver = SSpawnAtPosition(null, At(1));
            SEntMan.AddComponent<ActiveRadioComponent>(receiver).ReceiveAllChannels = true;
            foreach (var uid in new[] { brain, otherBrain })
            {
                var data = SComp<StationAiProjectsComponent>(uid);
                data.Projects[AiProjectId.Intercom].Researched = true;
            }
            _projects.Update(1);
            foreach (var uid in new[] { brain, otherBrain })
                SComp<StationAiProjectsComponent>(uid).RebuildModifiers();
            _projects.Update(1);

            foreach (var uid in new[] { brain, otherBrain, person, intercom.Owner, receiver })
                SEntMan.EnsureComponent<TestListenerComponent>(uid);
            var listener = SEntMan.System<RadioListenerSystem>();
            var select = new SelectIntercomChannelMessage(StationAiIntercomComponent.Channel) { Actor = brain };
            SEntMan.EventBus.RaiseLocalEvent(intercom, select);
            var microphone = new ToggleIntercomMicMessage(true) { Actor = brain };
            SEntMan.EventBus.RaiseLocalEvent(intercom, microphone);

            SEntMan.System<ListeningSystem>().PingListeners(person, "Private intercom speech", null);

            Assert.That(listener.GetEvents(brain).Single().Message, Is.EqualTo("Private intercom speech"));
            foreach (var uid in new[] { otherBrain, person, intercom.Owner, receiver })
                Assert.That(listener.GetEvents(uid), Is.Empty);

            listener.Clear(brain);
            SEntMan.System<SharedPowerReceiverSystem>().SetNeedsPower(intercom, true);
            SComp<ApcPowerReceiverComponent>(intercom).Powered = false;
            SEntMan.System<ListeningSystem>().PingListeners(person, "Unpowered intercom", null);
            Assert.That(listener.GetEvents(brain), Is.Empty);
        });
    }

    [TestCase(false, 2)]
    [TestCase(true, 5)]
    public async Task PrivateIntercomRangeUsesNativeMicrophoneAndResearchBonus(bool upgraded, int range)
    {
        await Server.WaitAssertion(() =>
        {
            var brain = CreateAi(0, out _);
            var person = SSpawnAtPosition("MobHuman", At(6));
            var intercom = SEntity<IntercomComponent>(SpawnPowered("IntercomCommon", At(2)));
            _projects.Update(1);
            var data = SComp<StationAiProjectsComponent>(brain);
            data.Projects[AiProjectId.Intercom].Researched = true;
            if (upgraded)
            {
                ProtoId<AiProjectDefinition> rangeProject = "IntercomRange";
                data.Projects[SProtoMan.Index(rangeProject).Number].Researched = true;
            }
            data.RebuildModifiers();
            _projects.Update(1);

            SEntMan.EnsureComponent<TestListenerComponent>(brain);
            var listener = SEntMan.System<RadioListenerSystem>();
            var select = new SelectIntercomChannelMessage(StationAiIntercomComponent.Channel) { Actor = brain };
            SEntMan.EventBus.RaiseLocalEvent(intercom, select);
            var microphone = new ToggleIntercomMicMessage(true) { Actor = brain };
            SEntMan.EventBus.RaiseLocalEvent(intercom, microphone);
            Assert.That(SComp<ActiveListenerComponent>(intercom).Range, Is.EqualTo(range));
            Assert.That(SComp<RadioMicrophoneComponent>(intercom).ListenRange, Is.EqualTo(2));
            SEntMan.System<ListeningSystem>().PingListeners(person, "Speech four tiles away", null);
            Assert.That(listener.Count(brain), Is.EqualTo(upgraded ? 1 : 0));

            select = new SelectIntercomChannelMessage("Common") { Actor = brain };
            SEntMan.EventBus.RaiseLocalEvent(intercom, select);
            Assert.That(SComp<ActiveListenerComponent>(intercom).Range, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task BinaryRadioWorksWithoutTelecommunicationsServer()
    {
        await Server.WaitAssertion(() =>
        {
            var brain = CreateAi(0, out _);
            var borg = SEntity<BorgChassisComponent>(SSpawnAtPosition("BorgChassisGeneric", At(1)));
            var containers = SEntMan.System<SharedContainerSystem>();
            var cell = SSpawnAtPosition("PowerCellHigh", At(1));
            var positronic = SSpawnAtPosition("PositronicBrain", At(1));
            Assert.That(containers.Insert(cell, containers.GetContainer(borg, "cell_slot")));
            Assert.That(containers.Insert(positronic, borg.Comp.BrainContainer));
            SEntMan.System<SharedBorgSystem>().SetActive(borg, true);
            foreach (var uid in new[] { brain, borg.Owner })
                SEntMan.EnsureComponent<TestListenerComponent>(uid);
            var listener = SEntMan.System<RadioListenerSystem>();
            var radio = SEntMan.System<RadioSystem>();
            ProtoId<RadioChannelPrototype> binary = "Binary";
            var channel = SProtoMan.Index(binary);
            radio.SendRadioMessage(borg, "Borg to AI without telecom", channel, borg);
            Assert.That(listener.GetEvents(brain).Single().Message, Is.EqualTo("Borg to AI without telecom"));
            listener.Clear(borg);
            radio.SendRadioMessage(brain, "AI to borg without telecom", channel, brain);
            Assert.That(listener.GetEvents(borg).Single().Message, Is.EqualTo("AI to borg without telecom"));
        });
    }

    [Test]
    public async Task CoordinateSensorFollowsWearerAndMode()
    {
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

    #endregion

    #region Серверные шкафы и разгон процессоров

    [Test]
    public async Task CoresNeverSpawnCabinets()
    {
        await Server.WaitAssertion(() =>
        {
            SSpawnAtPosition("PlayerStationAiEmpty", At(0));
            SSpawnAtPosition("PlayerStationAi", At(1));
            Assert.That(SEntMan.AllEntities<StationAiServerComponent>(), Is.Empty);
        });
    }

    [Test]
    public async Task CabinetUpdatesPowerWhenReplacingMemoryAndAddingOrRemovingRacks()
    {
        var map = TestMap!;
        await Server.WaitAssertion(() =>
        {
            var cabinet = SEntity<StationAiServerComponent>(SSpawnAtPosition("ADTStationAiServerFilled", map.GridCoords));
            Assert.That(SComp<TransformComponent>(cabinet).Anchored);
            var rack = _slots.GetItemOrNull(cabinet.Owner, "AiRack1");
            Assert.That(rack, Is.Not.Null);
            Assert.That(_slots.GetItemOrNull(cabinet.Owner, "AiRack2"), Is.Null);
            Assert.That(_slots.GetItemOrNull(rack!.Value, "CpuSlot1"), Is.Not.Null);
            var memory = _slots.GetItemOrNull(rack.Value, "RamSlot1");
            Assert.That(memory, Is.Not.Null);
            var initialWatts = cabinet.Comp.Watts;
            Assert.That(initialWatts, Is.Positive);

            SEntMan.DeleteEntity(memory!.Value);
            Assert.That(cabinet.Comp.Watts, Is.Positive.And.LessThan(initialWatts));
            var replacement = SSpawnAtPosition("ADTStationAiRam", map.GridCoords);
            var containers = SEntMan.System<SharedContainerSystem>();
            Assert.That(containers.Insert(replacement, containers.GetContainer(rack.Value, "RamSlot1"), force: true));
            Assert.That(cabinet.Comp.Watts, Is.EqualTo(initialWatts));

            var second = SSpawnAtPosition("ADTStationAiRackFilled", map.GridCoords);
            Assert.That(_slots.TryInsert(cabinet.Owner, "AiRack2", second, null), Is.True);
            Assert.That(cabinet.Comp.Watts, Is.EqualTo(initialWatts * 2));
            _slots.EjectFromAllSlots(SEntity<ItemSlotsComponent>(cabinet.Owner));
            Assert.That(cabinet.Comp.Watts, Is.Zero);
            Assert.That(_slots.GetItemOrNull(second, "CpuSlot1"), Is.Not.Null);
            Assert.That(_slots.GetItemOrNull(second, "RamSlot1"), Is.Not.Null);
        });
    }

    [Test]
    public async Task ServerAndBenchApplyTheirOwnUpgradeSettings()
    {
        var map = TestMap!;
        await Server.WaitAssertion(() =>
        {
            var cabinet = SSpawnAtPosition("ADTStationAiServerFilled", map.GridCoords);
            var server = SComp<StationAiServerComponent>(cabinet);
            server.PerformancePerTier = 0.25f;
            server.MaxPerformanceFactor = 1.75f;
            server.PowerSavingDivisor = 8f;
            server.HeatSavingDivisor = 4f;
            var parts = new RefreshPartsEvent();
            parts.PartRatings[MachinePartIds.Capacitor] = 5f;
            parts.PartRatings[MachinePartIds.MatterBin] = 2f;
            SEntMan.EventBus.RaiseLocalEvent(cabinet, parts);
            Assert.That(server.CpuFactor, Is.EqualTo(1.75f));
            Assert.That(server.RamFactor, Is.EqualTo(1.25f));
            Assert.That(server.Watts, Is.EqualTo(server.InstalledWatts / 2));
            Assert.That(server.HeatFactor, Is.EqualTo(0.75f));

            var machine = SSpawnAtPosition("ADTStationAiOverclocker", map.GridCoords);
            var bench = SComp<StationAiOverclockerComponent>(machine);
            bench.PerformancePerTier = 0.125f;
            bench.MaxPerformanceFactor = 2f;
            bench.BaseTestSeconds = 7f;
            SEntMan.EventBus.RaiseLocalEvent(machine, parts);
            Assert.That(bench.TestSpeed, Is.EqualTo(1.75f));
            Assert.That(bench.TestSeconds, Is.EqualTo(4f));
        });
    }

    [Test]
    public async Task LosingResearchAllowsRemovalButPreventsReinsertion()
    {
        var map = TestMap!;
        await Server.WaitAssertion(() =>
        {
            var database = SSpawnAtPosition("ResearchAndDevelopmentServer", map.GridCoords);
            var rack = SSpawnAtPosition("ADTStationAiRack", map.GridCoords);
            var cpu = SSpawnAtPosition("ADTStationAiCpu", map.GridCoords);
            var wires = SEntMan.System<SharedWiresSystem>();
            var (slot, technology) = SComp<StationAiRackComponent>(rack).SlotTechnologies
                .First(entry => entry.Key.StartsWith("CpuSlot", StringComparison.Ordinal));
            Assert.That(wires.TogglePanel(rack, SComp<WiresPanelComponent>(rack), true));
            Assert.That(_slots.TryInsert(rack, slot, cpu, null), Is.False);
            SEntMan.System<ResearchSystem>().AddTechnology(database, technology.Id);
            Assert.That(_slots.TryInsert(rack, slot, cpu, null));
            SEntMan.DeleteEntity(database);
            Assert.That(_slots.TryEject(rack, slot, null, out var part));
            Assert.That(part, Is.EqualTo(cpu));
            Assert.That(_slots.TryInsert(rack, slot, cpu, null), Is.False);
        });
    }

    [Test]
    public async Task RacksRejectIncompatiblePartsAndKeepThemWhenEjected()
    {
        var map = TestMap!;
        await Server.WaitAssertion(() =>
        {
            EntityUid SpawnHere(string id) => SSpawnAtPosition(id, map.GridCoords);
            var wires = SEntMan.System<SharedWiresSystem>();
            var cabinet = SpawnHere("ADTStationAiServer");
            var rack = SpawnHere("ADTStationAiRack");
            var second = SpawnHere("ADTStationAiRack");
            var chip = SpawnHere("ADTStationAiCpu");
            var memory = SpawnHere("ADTStationAiRam");
            void Panel(EntityUid uid, bool open) => Assert.That(wires.TogglePanel(uid, SComp<WiresPanelComponent>(uid), open));

            Assert.That(_slots.TryInsert(cabinet, "AiRack1", rack, null), Is.False, "Empty");
            Assert.That(_slots.TryInsert(rack, "CpuSlot1", chip, null), Is.False, "Closed");
            Panel(rack, true);
            Assert.That(_slots.TryInsert(rack, "RamSlot1", chip, null), Is.False);
            Assert.That(_slots.TryInsert(rack, "CpuSlot1", memory, null), Is.False);
            Assert.That(_slots.TryInsert(rack, "CpuSlot1", chip, null));
            Assert.That(_slots.TryInsert(cabinet, "AiRack1", rack, null), Is.False, "Open");
            Panel(rack, false);
            Assert.That(_slots.TryEject(rack, "CpuSlot1", null, out _), Is.False);
            Assert.That(_slots.TryInsert(cabinet, "AiRack1", rack, null), Is.True, "CPU only");
            Panel(second, true);
            Assert.That(_slots.TryInsert(second, "RamSlot1", memory, null));
            Panel(second, false);
            Assert.That(_slots.TryInsert(cabinet, "AiRack2", second, null), Is.True, "RAM only");
            Assert.That(_slots.TryInsert(cabinet, "AiRack2", SpawnHere("ADTStationAiRackFilled"), null), Is.False);
            Assert.That(wires.TogglePanel(rack, SComp<WiresPanelComponent>(rack), true), Is.False);
            _slots.EjectFromAllSlots(SEntity<ItemSlotsComponent>(cabinet));
            Assert.That(_slots.GetItemOrNull(rack, "CpuSlot1"), Is.EqualTo(chip));
            Assert.That(_slots.GetItemOrNull(second, "RamSlot1"), Is.EqualTo(memory));
        });
    }

    private (Entity<StationAiOverclockerComponent> Bench, EntityUid Cpu) CreateBench(string prototype)
    {
        var machine = SSpawnAtPosition("ADTStationAiOverclocker", TestMap!.GridCoords);
        var cpu = SSpawnAtPosition(prototype, TestMap.GridCoords);
        var bench = SEntity<StationAiOverclockerComponent>(machine);
        Assert.That(_slots.TryInsert(machine, bench.Comp.ProcessorSlot, cpu, null));
        return (bench, cpu);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task LosingPowerOrUnanchoringCancelsTheProcessorTestAndUnlocksTheSlot(bool powerLoss)
    {
        await Server.WaitAssertion(() =>
        {
            var (bench, cpu) = CreateBench("ADTStationAiCpu");
            var machine = bench.Owner;
            SupplyPower(machine);
            Assert.That(SEntMan.System<StationAiOverclockSystem>().TryStart(bench, 1, 1));

            if (powerLoss)
            {
                var ev = new PowerChangedEvent(false, 0f);
                SEntMan.EventBus.RaiseLocalEvent(machine, ref ev);
            }
            else
                SEntMan.System<SharedTransformSystem>().Unanchor(machine);

            Assert.That(bench.Comp.SecondsLeft, Is.Zero);
            Assert.That(_slots.TryEject(machine, bench.Comp.ProcessorSlot, null, out var ejected));
            Assert.That(ejected, Is.EqualTo(cpu));
            Assert.That(SComp<StationAiCpuTuningComponent>(cpu).History, Is.Empty);
        });
    }

    [Test]
    public async Task OverclockIsTimedAndTiedToThePhysicalChip()
    {
        var map = TestMap!;
        var system = SEntMan.System<StationAiOverclockSystem>();
        Entity<StationAiOverclockerComponent> bench = default;
        EntityUid cpu = default;
        StationAiCpuTuningComponent tuning = null!;
        await Server.WaitAssertion(() =>
        {
            (bench, cpu) = CreateBench("ADTStationAiCpuExperimental");
            tuning = SComp<StationAiCpuTuningComponent>(cpu);
            tuning.HistoryLimit = 2;
            Assert.That(system.TryStart(bench, 2.01f, 1.1f), Is.False, "No power");
            SupplyPower(bench.Owner);
            Assert.That(system.TryStart(bench, float.NaN, 1.1f), Is.False);
            Assert.That(system.TryStart(bench, 2f, float.PositiveInfinity), Is.False);
            Assert.That(system.TryStart(bench, StationAiOverclock.MaxSpeed + 1, 1f), Is.False);
            Assert.That(system.TryStart(bench, 2.01f, 1.1f));
            Assert.That(system.TryStart(bench, 1f, 1f), Is.False);
            Assert.That(_slots.TryEject(bench.Owner, bench.Comp.ProcessorSlot, null, out _), Is.False);
        });
        var machine = bench.Comp!;
        await RunSeconds(machine.TestSeconds / 2);
        Assert.That(tuning.History, Is.Empty);
        await RunSeconds(machine.TestSeconds / 2 + 0.25f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(tuning.Speed, Is.EqualTo(2.01f));
            Assert.That(tuning.History.Single().Result, Is.EqualTo(StationAiOverclockResult.Stable));
            Assert.That(_slots.GetItemOrNull(bench.Owner, machine.ProcessorSlot), Is.Null);
            var rack = SSpawnAtPosition("ADTStationAiRack", map.GridCoords);
            var cabinet = SSpawnAtPosition("ADTStationAiServer", map.GridCoords);
            var panel = SComp<WiresPanelComponent>(rack);
            var wires = SEntMan.System<SharedWiresSystem>();
            wires.TogglePanel(rack, panel, true);
            Assert.That(_slots.TryInsert(rack, "CpuSlot1", cpu, null));
            wires.TogglePanel(rack, panel, false);
            Assert.That(_slots.TryInsert(cabinet, "AiRack1", rack, null));
            var expectedWatts = SComp<StationAiCpuComponent>(cpu).BasePower * tuning.Multiplier;
            Assert.That(SComp<StationAiServerComponent>(cabinet).Watts, Is.EqualTo(expectedWatts));
            _slots.EjectFromAllSlots(SEntity<ItemSlotsComponent>(cabinet));
            wires.TogglePanel(rack, panel, true);
            Assert.That(_slots.TryEject(rack, "CpuSlot1", null, out var ejected));
            Assert.That(ejected, Is.EqualTo(cpu));
            Assert.That(_slots.TryInsert(bench.Owner, machine.ProcessorSlot, cpu, null));
        });
        var chip = SComp<StationAiCpuComponent>(cpu);
        foreach (var multiplier in new[] { StationAiOverclock.MaxMultiplier, chip.BaseMultiplier })
        {
            await Server.WaitAssertion(() => Assert.That(system.TryStart(bench, StationAiOverclock.MaxSpeed, multiplier)));
            await RunSeconds(machine.TestSeconds + 0.25f);
        }
        Assert.That(tuning.History.Count, Is.EqualTo(tuning.HistoryLimit));
        Assert.That(tuning.History[0].Result, Is.EqualTo(StationAiOverclockResult.ExcessPower));
        Assert.That(tuning.History[^1].Result, Is.EqualTo(StationAiOverclockResult.ExcessSpeed));
        Assert.That(tuning.Speed, Is.EqualTo(chip.BaseSpeed));
        Assert.That(tuning.Multiplier, Is.EqualTo(chip.BaseMultiplier));
    }

    #endregion
}

[TestFixture]
public sealed class StationAiOverhaulHardwareInteractionTest : InteractionTest
{
    [Test]
    public async Task RackScrewdriverAndPartInsertion()
    {
        await SpawnTarget("ADTStationAiRack");
        await InteractUsing(Screw);
        Assert.That(Comp<WiresPanelComponent>().Open);
        await InteractUsing("ADTStationAiCpu");
        await InteractUsing("ADTStationAiRam");
        await InteractUsing(Screw);
        Assert.That(Comp<WiresPanelComponent>().Open, Is.False);
        var slots = Comp<ItemSlotsComponent>();
        Assert.That(slots.Slots.Values.Count(slot => slot.HasItem), Is.EqualTo(2));
    }

    private async Task UpgradeWithRped(params string[] parts)
    {
        await InteractUsing(Screw);
        await PlaceInHands((RapidPartExchanger, 1));
        await Server.WaitAssertion(() =>
        {
            var rped = HandSys.GetActiveItem((SPlayer, Hands));
            Assert.That(rped, Is.Not.Null);
            var storage = SComp<StorageComponent>(rped!.Value);
            foreach (var id in parts)
            {
                var part = SSpawnAtPosition(id, SEntMan.GetCoordinates(PlayerCoords));
                Assert.That(SEntMan.System<SharedContainerSystem>().Insert(part, storage.Container, force: true));
            }
        });
        await RunTicks(1);
        await Interact();
        await AwaitDoAfters();
    }

    [Test]
    public async Task QuantumCapacitorSpeedsUpBenchTest()
    {
        await SpawnTarget("ADTStationAiOverclocker");
        await Server.WaitPost(() => ToggleNeedPower());
        await UpgradeWithRped("QuantumCapacitorStockPart");
        await InteractUsing(Screw);
        await InteractUsing("ADTStationAiCpu");
        await Server.WaitAssertion(() =>
        {
            var bench = SEntity<StationAiOverclockerComponent>(STarget!.Value);
            Assert.That(bench.Comp.TestSpeed, Is.GreaterThan(1f));
            Assert.That(SEntMan.System<StationAiOverclockSystem>().TryStart(bench, 1, 1));
            Assert.That(bench.Comp.SecondsLeft, Is.EqualTo(bench.Comp.TestSeconds));
            Assert.That(bench.Comp.SecondsLeft, Is.LessThan(bench.Comp.BaseTestSeconds));
        });
    }

    [Test]
    public async Task QuantumPartsBoostBothModulesOnce()
    {
        await SpawnTarget("ADTStationAiServerFilled");
        await UpgradeWithRped("QuantumCapacitorStockPart", "QuantumCapacitorStockPart",
            "QuantumMatterBinStockPart", "QuantumMatterBinStockPart");
        await Server.WaitAssertion(() =>
        {
            var uid = STarget!.Value;
            var cabinet = SComp<StationAiServerComponent>(uid);
            cabinet.Reserve = 1;
            var second = SSpawnAtPosition("ADTStationAiRackFilled", SEntMan.GetCoordinates(PlayerCoords));
            var slots = SEntMan.System<ItemSlotsSystem>();
            Assert.That(slots.TryInsert(uid, "AiRack2", second, null));
            Assert.That(cabinet.CpuFactor, Is.GreaterThan(1));
            Assert.That(cabinet.RamFactor, Is.GreaterThan(1));
            var combinedCpu = cabinet.Cpu;
            var combinedRam = cabinet.Ram;
            Assert.That(slots.TryEject(uid, "AiRack2", null, out _));
            Assert.That(combinedCpu, Is.EqualTo(2 * cabinet.InstalledCpu * cabinet.CpuFactor));
            Assert.That(combinedRam, Is.EqualTo((int) (2 * cabinet.InstalledRam * cabinet.RamFactor)));
            Assert.That(cabinet.Cpu, Is.EqualTo(cabinet.InstalledCpu * cabinet.CpuFactor));
            Assert.That(cabinet.Ram, Is.EqualTo((int) (cabinet.InstalledRam * cabinet.RamFactor)));
        });
    }

    [Test]
    public async Task RpedUpgradesCabinetAndCrowbarEjectsBeforeDisassembly()
    {
        await SpawnTarget("ADTStationAiServerFilled");
        var cabinet = Comp<StationAiServerComponent>();
        var watts = cabinet.Watts;
        await UpgradeWithRped(Capacitor4, Capacitor4, MatterBin4, MatterBin4);
        Assert.That(cabinet.Watts, Is.Positive.And.LessThan(watts));
        Assert.That(cabinet.HeatFactor, Is.Positive.And.LessThan(1f));
        await InteractUsing(Pry);
        AssertPrototype("ADTStationAiServerFilled");
        Assert.That(cabinet.Watts, Is.Zero);
        Assert.That(Comp<ItemSlotsComponent>().Slots.Values.Any(slot => slot.HasItem), Is.False);
    }
}

[TestFixture]
public sealed class StationAiOverhaulHardwareAtmosTest : AtmosTest
{
    protected override ResPath? TestMapPath => new("Maps/Test/Atmospherics/tile_atmosphere_test_x.yml");

    [Test]
    public async Task PowerAtmosphereHeatDamageAndReserve()
    {
        Assert.That(GetMarker(SEntMan.AllEntities<TestMarkerComponent>(), "source", out var marker));
        var uid = await SpawnAtPosition("ADTStationAiServerFilled", SComp<TransformComponent>(marker).Coordinates);
        var cabinet = SComp<StationAiServerComponent>(uid);
        var power = SEntMan.System<SharedPowerReceiverSystem>();
        var heat = SEntMan.System<TemperatureSystem>();
        var temp = SComp<TemperatureComponent>(uid);
        var damage = SEntMan.System<DamageableSystem>();
        await Server.WaitPost(() => power.SetNeedsPower(uid, false));
        await RunSeconds(2);
        Assert.That(cabinet.Cpu, Is.Zero);
        Assert.That(cabinet.Fault?.ToString(), Is.EqualTo("adt-ai-server-vacuum"));
        await Server.WaitAssertion(() =>
        {
            var mix = SAtmos.GetTileMixture(uid, true)!;
            mix.AdjustMoles(Gas.Nitrogen, 1000f);
            mix.Temperature = Atmospherics.T20C;
        });
        await RunSeconds(3);
        Assert.That(cabinet.Cpu, Is.Positive);
        Assert.That(cabinet.Ram, Is.Positive);
        var reserve = cabinet.Reserve;
        Assert.That(reserve, Is.Positive);
        await Server.WaitPost(() => heat.ChangeHeat(uid, (Atmospherics.T0C + 53f - temp.Temperature) * temp.HeatCapacity));
        await RunSeconds(5);
        Assert.That(cabinet.SpeedFactor, Is.LessThan(1f));
        Assert.That(cabinet.Fault?.ToString(), Is.EqualTo("adt-ai-server-overheat"));
        await Server.WaitPost(() =>
        {
            heat.ChangeHeat(uid, (Atmospherics.T20C - temp.Temperature) * temp.HeatCapacity);
            damage.SetDamage(uid, new DamageSpecifier { DamageDict = { ["Blunt"] = 101 } });
        });
        await RunSeconds(2);
        Assert.That(cabinet.Fault?.ToString(), Is.EqualTo("adt-ai-server-damaged"));
        await Server.WaitPost(() =>
        {
            damage.SetDamage(uid, new DamageSpecifier());
            SEntMan.System<SharedEmpSystem>().DoEmpEffects(uid, 100, TimeSpan.FromSeconds(4));
        });
        await RunSeconds(2);
        Assert.That(cabinet.Fault?.ToString(), Is.EqualTo("adt-ai-server-emp"));
        await RunSeconds(15);
        Assert.That(cabinet.SpeedFactor, Is.EqualTo(1));
        await Server.WaitPost(() => power.SetNeedsPower(uid, true));
        await RunSeconds(3);
        Assert.That(cabinet.Fault?.ToString(), Is.EqualTo("adt-ai-server-unpowered"));
        Assert.That(cabinet.Cpu, Is.Positive);
        Assert.That(cabinet.Reserve, Is.LessThan(reserve));
        await RunSeconds(reserve);
        Assert.That(cabinet.Cpu, Is.Zero);
        Assert.That(cabinet.Ram, Is.Zero);
        await Server.WaitPost(() => power.SetNeedsPower(uid, false));
        await RunSeconds(3);
        Assert.That(cabinet.Cpu, Is.EqualTo(cabinet.InstalledCpu));
        Assert.That(cabinet.Ram, Is.EqualTo(cabinet.InstalledRam));
        await Server.WaitPost(() => SEntMan.System<SharedTransformSystem>().Unanchor(uid));
        await RunSeconds(2);
        Assert.That(cabinet.Fault?.ToString(), Is.EqualTo("adt-ai-server-unanchored"));
    }
}
