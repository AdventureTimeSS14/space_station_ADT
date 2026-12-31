using System;
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Tests.Helpers;
using Content.Server.Radio.EntitySystems;
using Content.Server.ADT.Silicons.Borgs.Components;
using Content.Server.ADT.Silicons.StationAiOverhaul;
using Content.Server.Power.Components;
using Content.Server.Silicons.Laws;
using Content.Server.Temperature.Systems;
using Content.Server.SurveillanceCamera;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Gravity;
using Content.Shared.Inventory;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Power.Components;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Silicons.Borgs;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Silicons.Laws;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Temperature.Components;
using Content.Shared.StationAi;
using Content.Shared.Speech;
using Content.Shared.Radio;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests.ADT;

[TestFixture]
public sealed partial class StationAiOverhaulExtensionsTest : GameTest
{
    private EntityUid _brain;
    private EntityUid _core;
    private StationAiProjectsComponent _projects = default!;
    private StationAiExtensionComponent _data = default!;
    private StationAiExtensionSystem _extensions = default!;
    private StationAiEffectsSystem _effects = default!;

    private EntityCoordinates At(int x, int y = 0) => new(Pair.TestMap!.Grid.Owner, x + 0.5f, y + 0.5f);

    private EntityUid Core(int x)
    {
        var core = SSpawnAtPosition("PlayerStationAiEmpty", At(x));
        var power = SComp<ApcPowerReceiverComponent>(core);
        power.NeedsPower = false;
        power.Powered = true;
        SEntMan.System<SharedTransformSystem>().AnchorEntity(core);
        return core;
    }

    private void Prepare()
    {
        var map = Pair.TestMap!;
        var maps = SEntMan.System<SharedMapSystem>();
        for (var x = -2; x <= 32; x++)
        for (var y = -2; y <= 2; y++)
            maps.SetTile(map.Grid, new Vector2i(x, y), map.Tile.Tile);
        _core = Core(0);
        _brain = SSpawnAtPosition("StationAiBrain", At(0));
        var containers = SEntMan.System<SharedContainerSystem>();
        Assert.That(containers.Insert(_brain, containers.GetContainer(_core, StationAiCoreComponent.Container)), Is.True);
        _projects = SComp<StationAiProjectsComponent>(_brain);
        _projects.ConnectedGrid = map.Grid.Owner;
        _projects.PhysicalRam = 64;
        _projects.PhysicalCpu = 4;
        _data = SEntMan.EnsureComponent<StationAiExtensionComponent>(_brain);
        _extensions = SEntMan.System<StationAiExtensionSystem>();
        _effects = SEntMan.System<StationAiEffectsSystem>();
    }

    private void Grant(params AiProjectId[] projects)
    {
        foreach (var id in projects)
        {
            var state = _projects.Projects[id];
            var definition = _projects.Catalog[id];
            state.Researched = true;
            state.Running = definition.Toggle;
            state.Charges = definition.MaxCharges;
            SEntMan.System<StationAiProjectsSystem>().SetNetworkProgram(_projects, id, true);
        }
        _projects.RebuildModifiers();
    }

    private (EntityUid Borg, EntityUid Cell) Borg(int x = 1)
    {
        var borg = SSpawnAtPosition("BorgChassisGeneric", At(x));
        var cell = SSpawnAtPosition("PowerCellHigh", At(x));
        var containers = SEntMan.System<SharedContainerSystem>();
        Assert.That(containers.Insert(cell, containers.GetContainer(borg, "cell_slot")), Is.True);
        var chassis = SEntity<BorgChassisComponent>(borg);
        Assert.That(containers.Insert(SSpawnAtPosition("PositronicBrain", At(x)), chassis.Comp.BrainContainer), Is.True);
        SEntMan.System<SharedBorgSystem>().SetActive(chassis, true);
        return (borg, cell);
    }

    [Test]
    public async Task ReserveStoresOnlyIdleWorkAndFinishesARealResearch()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            Grant(AiProjectId.ComputeBank);
            _projects.SciencePercent = 50;
            _extensions.UpdateResources(_brain, _projects, 10);
            Assert.That(_data.Reserve, Is.EqualTo(20));
            _projects.SciencePercent = 100;
            _extensions.UpdateResources(_brain, _projects, 10);
            Assert.That(_data.Reserve, Is.EqualTo(20));
            _data.Reserve = 500;
            var system = SEntMan.System<StationAiProjectsSystem>();
            Assert.That(system.TrySpendReserve(_brain, AiProjectId.CameraSpeed, ref _data.Reserve), Is.True);
            Assert.That(_projects.Projects[AiProjectId.CameraSpeed].Researched, Is.True);
            Assert.That(_data.Reserve, Is.EqualTo(250));
            Assert.That(system.TrySpendReserve(_brain, AiProjectId.CameraSpeed, ref _data.Reserve), Is.False);
            Assert.That(_data.Reserve, Is.EqualTo(250));
            Assert.That(system.TrySpendReserve(_brain, AiProjectId.ThreatRecognition, ref _data.Reserve), Is.False);
        });
    }

    [Test]
    public async Task ReserveJobsUseTheSharedInductionBattery()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            Grant(AiProjectId.ComputeBank, AiProjectId.ChargeBorg, AiProjectId.ChargeApc);
            var battery = _projects.Projects[AiProjectId.ChargeBorg];
            battery.Charges = 0;
            _data.Reserve = _projects.Catalog[AiProjectId.ChargeBorg].Recharge;
            var reserve = _data.Reserve;
            var player = ServerSession!;
            var original = player.AttachedEntity;
            Server.PlayerMan.SetAttachedEntity(player, _brain);
            var ui = SEntMan.System<SharedUserInterfaceSystem>();
            try
            {
                var open = new StationAiExtensionActionEvent { Project = AiProjectId.ComputeBank };
                SEntMan.EventBus.RaiseLocalEvent(_brain, open);
                Assert.That(open.Handled, Is.True);
                Assert.That(ui.TryGetUiState<StationAiExtensionState>(_brain, StationAiExtensionUiKey.Key, out var state), Is.True);
                Assert.That(state.Jobs, Does.Contain(AiProjectId.ChargeBorg));
                Assert.That(state.Jobs, Does.Not.Contain(AiProjectId.ChargeApc));
                var system = SEntMan.System<StationAiProjectsSystem>();
                Assert.That(system.GetReserveJobs(_projects), Is.SameAs(state.Jobs));

                void Spend(AiProjectId id) =>
                    SEntMan.EventBus.RaiseLocalEvent(_brain, new StationAiExtensionMessage(StationAiExtensionCommand.Spend, id)
                    { Actor = _brain, UiKey = StationAiExtensionUiKey.Key });
                Spend(AiProjectId.ChargeApc);
                Assert.That(_data.Reserve, Is.EqualTo(reserve));
                Assert.That(ui.TryGetUiState<StationAiExtensionState>(_brain, StationAiExtensionUiKey.Key, out var unchanged), Is.True);
                Assert.That(unchanged, Is.SameAs(state));
                Spend(AiProjectId.ChargeBorg);
                Assert.That(_data.Reserve, Is.Zero);
                Assert.That(battery.Charges, Is.EqualTo(_projects.Capacity(AiProjectId.ChargeBorg)));
                Assert.That(ui.TryGetUiState<StationAiExtensionState>(_brain, StationAiExtensionUiKey.Key, out state), Is.True);
                Assert.That(state.Jobs, Does.Not.Contain(AiProjectId.ChargeBorg));
                Assert.That(state.Jobs, Does.Not.Contain(AiProjectId.ChargeApc));
                Assert.That(system.TryConsumeCharge(_brain, AiProjectId.ChargeApc), Is.True);
                Assert.That(system.GetReserveJobs(_projects), Does.Contain(AiProjectId.ChargeBorg));
                Assert.That(state.Jobs, Does.Not.Contain(AiProjectId.ChargeBorg));
            }
            finally
            {
                ui.CloseUi(_brain, StationAiExtensionUiKey.Key);
                Server.PlayerMan.SetAttachedEntity(player, original);
            }
        });
    }

    [Test]
    public async Task OverdriveConsumesOneChargeAndDoublesCabinetHeat()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            Grant(AiProjectId.CoreOverdrive);
            var action = new StationAiExtensionActionEvent { Project = AiProjectId.CoreOverdrive };
            SEntMan.EventBus.RaiseLocalEvent(_brain, action);
            Assert.That(action.Handled, Is.True);
            Assert.That(_projects.Projects[AiProjectId.CoreOverdrive].Charges, Is.Zero);
            _extensions.UpdateResources(_brain, _projects, 0);
            Assert.That(_projects.Cpu, Is.EqualTo(6));
            var upgrades = new StationAiCabinetUpgrades();
            upgrades.Include(_projects);
            Assert.That(upgrades.Overdrive, Is.True);
            var cabinet = SSpawnAtPosition("ADTStationAiServerFilled", At(10));
            var receiver = SComp<ApcPowerReceiverComponent>(cabinet);
            receiver.NeedsPower = false;
            receiver.Powered = true;
            var heat = SComp<TemperatureComponent>(cabinet);
            var before = heat.Temperature;
            var hardware = SEntMan.System<StationAiHardwareSystem>();
            hardware.Refresh(SEntity<StationAiServerComponent>(cabinet), 1f);
            var normalRise = heat.Temperature - before;
            SEntMan.System<TemperatureSystem>().ChangeHeat(cabinet, -normalRise * heat.HeatCapacity);
            SComp<StationAiServerComponent>(cabinet).Upgrades = upgrades;
            hardware.Refresh(SEntity<StationAiServerComponent>(cabinet), 1f);
            Assert.That(normalRise, Is.GreaterThan(0));
            Assert.That(heat.Temperature - before, Is.EqualTo(normalRise * 2f).Within(0.001f));
            var repeat = new StationAiExtensionActionEvent { Project = AiProjectId.CoreOverdrive };
            SEntMan.EventBus.RaiseLocalEvent(_brain, repeat);
            Assert.That(repeat.Handled, Is.False);
            _data.OverdriveUntil = TimeSpan.Zero;
            _extensions.UpdateResources(_brain, _projects, 0);
            Assert.That(_projects.Cpu, Is.EqualTo(4));
        });
    }

    [Test]
    public async Task LawHistoryKeepsTwoChangesInTheSameTick()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            Grant(AiProjectId.LawHistory);
            Assert.That(_data.LastLaws, Is.Not.Empty);
            var laws = SEntMan.System<SiliconLawSystem>();
            laws.SetLaws(new List<SiliconLaw> { new() { Order = 1, LawString = "First test law" } }, _brain);
            laws.SetLaws(new List<SiliconLaw> { new() { Order = 1, LawString = "Second test law" } }, _brain);
            Assert.That(_data.LawHistory.Any(line => line.Contains("First test law", StringComparison.Ordinal)), Is.True);
            Assert.That(_data.LawHistory.Any(line => line.Contains("Second test law", StringComparison.Ordinal)), Is.True);
            var count = _data.LawHistory.Count;
            laws.SetLawsSilent(new List<SiliconLaw> { new() { Order = 1, LawString = "Second test law" } }, _brain);
            Assert.That(_data.LawHistory.Count, Is.EqualTo(count));
            laws.SetLawsSilent(new List<SiliconLaw> { new() { Order = 1, LawString = "Silent law" } }, _brain);
            Assert.That(_data.LawHistory.Last(), Does.Contain("Silent law"));
        });
    }

    [Test]
    public async Task DormancyStopsProgramsJobsAndRemoteViewAndRestoresBatteryDrain()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            var (borg, _) = Borg();
            Grant(AiProjectId.ComputeBank, AiProjectId.CameraSpeed, AiProjectId.Dormancy,
                AiProjectId.BorgCompute, AiProjectId.BorgVision);
            Assert.That(SEntMan.HasComponent<StationAiBorgExtensionComponent>(borg), Is.True);
            _projects.SciencePercent = 50;
            _projects.Projects[AiProjectId.MedicalHud].Allocation = 50;
            var battery = SComp<ApcPowerReceiverBatteryComponent>(_core);
            var load = battery.IdleLoad;
            _extensions.SetDormant(_brain, _data, true);
            Assert.That(_projects.Projects.Values.Any(p => p.Running || p.Allocation != 0), Is.False);
            Assert.That(_projects.Modifier(AiModifier.CameraCooldownReduction), Is.Zero);
            Assert.That(_effects.BorgCompute(Pair.TestMap!.Grid.Owner), Is.Zero);
            Assert.That(SEntMan.HasComponent<StationAiBorgExtensionComponent>(borg), Is.False);
            Assert.That(SEntMan.HasComponent<StationAiBorgProgramsComponent>(borg), Is.False);
            Assert.That(_projects.SciencePercent, Is.Zero);
            Assert.That(SComp<StationAiCoreComponent>(_core).Remote, Is.False);
            Assert.That(battery.IdleLoad, Is.EqualTo(load * 0.1f));
            Assert.That(SEntMan.System<StationAiProjectsSystem>().CanUseAbility(_brain, AiProjectId.Dormancy), Is.False);
            _extensions.SetDormant(_brain, _data, false);
            Assert.That(battery.IdleLoad, Is.EqualTo(load));
            Assert.That(SComp<StationAiCoreComponent>(_core).Remote, Is.True);
            Assert.That(_projects.Projects[AiProjectId.ComputeBank].Running, Is.False);
        });
    }

    [Test]
    public async Task RemovingDormantBrainRestoresCoreAndCameraAccessImmediately()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            Grant(AiProjectId.Dormancy);
            var battery = SComp<ApcPowerReceiverBatteryComponent>(_core);
            var load = battery.IdleLoad;
            _extensions.SetDormant(_brain, _data, true);
            var card = SSpawnAtPosition("Intellicard", At(1));
            var slot = SComp<StationAiHolderComponent>(card).Slot;
            Assert.That(SEntMan.System<ItemSlotsSystem>().TryInsert(card, slot, _brain, null), Is.True);
            Assert.That(battery.IdleLoad, Is.EqualTo(load));
            Assert.That(_data.SleepingCore, Is.Null);
            Assert.That(_data.Dormant, Is.False);
            Assert.That(_projects.ExtensionCpuFactor, Is.EqualTo(1f));
            Assert.That(SComp<StationAiSensorDisplayComponent>(_brain).Dormant, Is.False);
        });
    }

    [Test]
    public async Task MovementWatchTracksLeavingAndReenteringCameraCoverage()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            Grant(AiProjectId.MotionTracking);
            var person = SSpawnAtPosition("MobHuman", At(2));
            Assert.That(_extensions.ToggleTracking(_brain, _data, person), Is.True);
            _extensions.UpdateSensors(_brain, _data, _projects);
            Assert.That(_data.Tracked[person], Is.True);
            SEntMan.System<SharedTransformSystem>().SetCoordinates(person, At(30));
            _extensions.UpdateSensors(_brain, _data, _projects);
            Assert.That(_data.Tracked[person], Is.False);
            SEntMan.System<SharedTransformSystem>().SetCoordinates(person, At(2));
            _extensions.UpdateSensors(_brain, _data, _projects);
            Assert.That(_data.Tracked[person], Is.True);
        });
    }

    [Test]
    public async Task WeaponRecognitionSeesBackWeaponsButIgnoresPocketsAndBags()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            var person = SSpawnAtPosition("MobHuman", At(2));
            var gun = SSpawnAtPosition("WeaponPistolViper", At(2));
            var inventory = SEntMan.System<InventorySystem>();
            var containers = SEntMan.System<SharedContainerSystem>();
            Assert.That(inventory.TryGetSlotContainer(person, "pocket1", out var pocket, out _), Is.True);
            Assert.That(containers.Insert(gun, pocket!), Is.True);
            Assert.That(_extensions.HasVisibleWeapon(person), Is.False);
            Assert.That(containers.Remove(gun, pocket!), Is.True);
            Assert.That(inventory.TryGetSlotContainer(person, "back", out var back, out _), Is.True);
            Assert.That(containers.Insert(gun, back!), Is.True);
            Assert.That(_extensions.HasVisibleWeapon(person), Is.True);
            Assert.That(containers.Remove(gun, back!), Is.True);
            var bag = SSpawnAtPosition("ClothingBackpack", At(2));
            Assert.That(containers.Insert(bag, back!), Is.True);
            var storage = containers.EnsureContainer<Container>(bag, "storagebase");
            Assert.That(containers.Insert(gun, storage), Is.True);
            Assert.That(_extensions.HasVisibleWeapon(person), Is.False);
        });
    }

    [Test]
    public async Task CameraSpeakerWorksWithoutAMicrophoneAndDoesNotStartAnIntercomFeed()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            Grant(AiProjectId.CameraSpeech);
            var camera = SSpawnAtPosition("SurveillanceCameraGeneral", At(2));
            SComp<ApcPowerReceiverComponent>(camera).Powered = true;
            Assert.That(SEntMan.HasComponent<SurveillanceCameraMicrophoneComponent>(camera), Is.False);
            Assert.That(_extensions.CanUseSpeaker(_brain, camera), Is.True);
            _data.SpeechCamera = camera;
            Assert.That(_extensions.SpeakThroughCamera(_brain, "Camera test"), Is.True);
            Assert.That(SEntMan.HasComponent<StationAiIntercomComponent>(_brain), Is.False);
            Assert.That(_extensions.SpeakThroughCamera(_brain, "Repeated message"), Is.False);
            SComp<ApcPowerReceiverComponent>(camera).Powered = false;
            Assert.That(_extensions.CanUseSpeaker(_brain, camera), Is.False);
            SComp<ApcPowerReceiverComponent>(camera).Powered = true;
            _data.NextSpeech = TimeSpan.Zero;
            SEntMan.System<SpeechSystem>().SetSpeech(_brain, false);
            Assert.That(_extensions.CanUseSpeaker(_brain, camera), Is.True);
            Assert.That(_extensions.SpeakThroughCamera(_brain, "Blocked speech"), Is.False);
        });
    }

    [Test]
    public async Task CameraSpeakerSelectsTheNearestUsableCameraWithinThreeTilesOfAnEmptyPoint()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            Grant(AiProjectId.CameraSpeech);
            EntityUid Camera(int x, bool powered = true)
            {
                var camera = SSpawnAtPosition("SurveillanceCameraGeneral", At(x));
                SComp<ApcPowerReceiverComponent>(camera).Powered = powered;
                return camera;
            }

            SSpawnAtPosition("Chair", At(2));
            var unpowered = Camera(1, powered: false);
            var disconnected = Camera(3);
            SEntMan.RemoveComponent<StationAiVisionComponent>(disconnected);
            var first = Camera(4);
            var second = Camera(6);
            var action = SComp<StationAiProgramActionsComponent>(_brain).Granted[AiProjectId.CameraSpeech];
            Assert.That(SEntMan.HasComponent<EntityTargetActionComponent>(action), Is.False);
            var target = SComp<WorldTargetActionComponent>(action);
            var ev = (StationAiExtensionWorldEvent) target.Event!;
            Assert.That(ev.Radius, Is.EqualTo(3));
            var actions = SEntMan.System<SharedActionsSystem>();
            bool Click(EntityCoordinates coordinates)
            {
                Assert.That(actions.ValidateWorldTarget(_brain, coordinates, (action, target)), Is.True);
                ev.Target = coordinates;
                ev.Handled = false;
                actions.PerformAction(_brain, (action, SComp<ActionComponent>(action)), ev);
                return ev.Handled;
            }

            Assert.That(Click(At(0)), Is.False);
            Assert.That(_data.SpeechCamera, Is.Null);
            Assert.That(Click(At(1)), Is.True);
            Assert.That(_data.SpeechCamera, Is.EqualTo(first));
            Assert.That(Click(At(6)), Is.True);
            Assert.That(_data.SpeechCamera, Is.EqualTo(second));
            SComp<ApcPowerReceiverComponent>(second).Powered = false;
            Assert.That(Click(At(6)), Is.True);
            Assert.That(_data.SpeechCamera, Is.EqualTo(first));
            SComp<ApcPowerReceiverComponent>(first).Powered = false;
            Assert.That(Click(At(6)), Is.False);
            SComp<ApcPowerReceiverComponent>(unpowered).Powered = true;
            Assert.That(Click(At(0)), Is.True);
            Assert.That(_data.SpeechCamera, Is.EqualTo(unpowered));
            _projects.Projects[AiProjectId.CameraSpeech].Running = false;
            Assert.That(Click(At(0)), Is.False);
        });
    }

    [Test]
    public async Task BorgProgramsAddOneModuleAndCameraVisionAndRestoreBothOnDisconnect()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            var (borg, _) = Borg();
            var chassis = SComp<BorgChassisComponent>(borg);
            var baseModules = chassis.MaxModules;
            var eye = SComp<EyeComponent>(borg);
            var oldFov = eye.DrawFov;
            var oldLight = eye.DrawLight;
            Grant(AiProjectId.BorgExtraModule, AiProjectId.BorgVision, AiProjectId.BorgTelemetry);
            _effects.RefreshBorgPrograms();
            Assert.That(chassis.MaxModules, Is.EqualTo(baseModules + 1));
            Assert.That(eye.DrawFov, Is.False);
            Assert.That(eye.DrawLight, Is.False);
            _effects.RefreshBorgPrograms();
            Assert.That(chassis.MaxModules, Is.EqualTo(baseModules + 1));
            _projects.ConnectedGrid = null;
            _effects.RefreshBorgPrograms();
            Assert.That(chassis.MaxModules, Is.EqualTo(baseModules));
            Assert.That(eye.DrawFov, Is.EqualTo(oldFov));
            Assert.That(eye.DrawLight, Is.EqualTo(oldLight));
        });
    }

    [Test]
    public async Task MagneticMountsRequireAStationFloor()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            var (borg, _) = Borg();
            Grant(AiProjectId.BorgMagboots);
            _effects.RefreshBorgPrograms();
            var onFloor = new IsWeightlessEvent(true);
            SEntMan.EventBus.RaiseLocalEvent(borg, ref onFloor);
            Assert.That(onFloor.IsWeightless, Is.False);
            SEntMan.System<SharedTransformSystem>().SetCoordinates(borg, At(40));
            var inSpace = new IsWeightlessEvent(true);
            SEntMan.EventBus.RaiseLocalEvent(borg, ref inSpace);
            Assert.That(inSpace.IsWeightless, Is.True);
        });
    }

    [Test]
    public async Task DistributedComputingRequiresAnActiveLinkedBorgAndCostsPower()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            var (borg, cell) = Borg();
            var battery = SComp<BatteryComponent>(cell);
            var previous = battery.ChargeRate;
            Grant(AiProjectId.BorgCompute);
            _effects.RefreshBorgPrograms();
            var grid = Pair.TestMap!.Grid.Owner;
            Assert.That(_effects.BorgCompute(grid), Is.EqualTo(1));
            Assert.That(battery.ChargeRate, Is.EqualTo(previous - 5));
            SEntMan.System<SharedBorgSystem>().SetActive(SEntity<BorgChassisComponent>(borg), false);
            _effects.UpdateLinkedBorgs();
            Assert.That(_effects.BorgCompute(grid), Is.Zero);
            SEntMan.System<SharedBorgSystem>().SetActive(SEntity<BorgChassisComponent>(borg), true);
            _effects.UpdateLinkedBorgs();
            Assert.That(_effects.BorgCompute(grid), Is.EqualTo(1));
            SComp<ADTBorgAiLinkComponent>(borg).AiLinkEnabled = false;
            SEntMan.System<StationAiProjectsSystem>().Update(1f);
            Assert.That(_projects.PhysicalCpu, Is.EqualTo(1f));
            Assert.That(_effects.BorgCompute(grid), Is.Zero);
            Assert.That(battery.ChargeRate, Is.EqualTo(previous));
        });
    }

    [Test]
    public async Task BinaryRadioAlreadyWorksWithoutAnyTelecommunicationsServer()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            var (borg, _) = Borg();
            foreach (var uid in new[] { _brain, borg })
                SEntMan.EnsureComponent<TestListenerComponent>(uid);
            var listener = SEntMan.System<StationAiOverhaulSensorsTest.RadioListenerSystem>();
            var radio = SEntMan.System<RadioSystem>();
            var channel = SProtoMan.Index<RadioChannelPrototype>("Binary");
            radio.SendRadioMessage(borg, "Borg to AI without telecom", channel, borg);
            Assert.That(listener.GetEvents(_brain).Single().Message, Is.EqualTo("Borg to AI without telecom"));
            listener.Clear(borg);
            radio.SendRadioMessage(_brain, "AI to borg without telecom", channel, _brain);
            Assert.That(listener.GetEvents(borg).Single().Message, Is.EqualTo("AI to borg without telecom"));
        });
    }

    [Test]
    public async Task ExtensionMessagesRequireTheBrainAndItsOpenInterface()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            Grant(AiProjectId.ComputeBank);
            _data.Reserve = 500;
            void Spend(EntityUid actor, Enum key, AiProjectId id = AiProjectId.CameraSpeed) =>
                SEntMan.EventBus.RaiseLocalEvent(_brain, new StationAiExtensionMessage(StationAiExtensionCommand.Spend, id)
                { Actor = actor, UiKey = key });
            Spend(_brain, StationAiExtensionUiKey.Key);
            Assert.That(_data.Reserve, Is.EqualTo(500));
            var player = ServerSession!;
            var original = player.AttachedEntity;
            Server.PlayerMan.SetAttachedEntity(player, _brain);
            var ui = SEntMan.System<SharedUserInterfaceSystem>();
            try
            {
                Assert.That(ui.TryOpenUi(_brain, StationAiExtensionUiKey.Key, _brain), Is.True);
                Spend(_core, StationAiExtensionUiKey.Key);
                Spend(_brain, StationAiExtensionCommand.Spend);
                Spend(_brain, StationAiExtensionUiKey.Key, (AiProjectId) 255);
                Assert.That(_data.Reserve, Is.EqualTo(500));
                Spend(_brain, StationAiExtensionUiKey.Key);
                Assert.That(_projects.Projects[AiProjectId.CameraSpeed].Researched, Is.True);
                Assert.That(_data.Reserve, Is.EqualTo(250));
            }
            finally
            {
                ui.CloseUi(_brain, StationAiExtensionUiKey.Key);
                Server.PlayerMan.SetAttachedEntity(player, original);
            }
        });
    }
}
