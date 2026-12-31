using System;
using System.Collections.Generic;
using System.Linq;
using Content.Server.ADT.Medical.CrewMonitoring;
using Content.Server.ADT.Medical.SuitSensors;
using Content.Server.ADT.Silicons.StationAiOverhaul;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Light.Components;
using Content.Server.NPC.Components;
using Content.Server.NPC.HTN;
using Content.Server.NPC.Pathfinding;
using Content.Server.NPC.Systems;
using Content.Server.Power.Components;
using Content.Shared.ADT.Grab;
using Content.Shared.ADT.Medical.CrewMonitoring;
using Content.Shared.ADT.Medical.SuitSensors;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Atmos;
using Content.Shared.Item;
using Content.Shared.Inventory;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Silicons.StationAi;
using Robust.Shared.GameObjects;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests.ADT;

public sealed partial class StationAiOverhaulExtensionsTest
{
    [Test]
    public async Task AtmosphereAlertReadsTheEyeAndDisappearsWithoutCameraCoverage()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            Grant(AiProjectId.AtmosVision);
            var eye = SComp<StationAiCoreComponent>(_core).RemoteEntity!.Value;
            var transform = SEntMan.System<SharedTransformSystem>();
            transform.SetCoordinates(eye, At(1));
            var gas = SEntMan.System<AtmosphereSystem>().GetTileMixture(eye);
            if (gas is { Immutable: false })
            {
                gas.Temperature = Atmospherics.T20C;
                gas.SetMoles(Gas.Oxygen, 20);
            }
            _extensions.UpdateSensors(_brain, _data, _projects);
            var display = SComp<StationAiSensorDisplayComponent>(_brain);
            Assert.That(display.Atmosphere, Is.Not.Empty);
            transform.SetCoordinates(eye, At(30));
            _extensions.UpdateSensors(_brain, _data, _projects);
            Assert.That(display.Atmosphere, Is.Empty);
        });
    }

    [Test]
    public async Task EmergencyLightingRespectsRoomWallsAndConsumesACharge()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            Grant(AiProjectId.EmergencyLighting);
            for (var y = -2; y <= 2; y++)
                SSpawnAtPosition("WallSolid", At(4, y));
            var inside = SSpawnAtPosition("EmergencyLight", At(2));
            var outside = SSpawnAtPosition("EmergencyLight", At(6));
            SEntMan.System<SharedBatterySystem>().SetCharge(inside, 100);
            SEntMan.System<SharedBatterySystem>().SetCharge(outside, 100);
            Assert.That(_extensions.LightRoom(_brain, At(1)), Is.True);
            Assert.That(SEntMan.HasComponent<StationAiEmergencyLightComponent>(inside), Is.True);
            Assert.That(SEntMan.HasComponent<StationAiEmergencyLightComponent>(outside), Is.False);
            Assert.That(SComp<EmergencyLightComponent>(inside).State, Is.EqualTo(EmergencyLightState.On));
            Assert.That(_projects.Projects[AiProjectId.EmergencyLighting].Charges, Is.Zero);
            Assert.That(_extensions.LightRoom(_brain, At(1)), Is.False);
            SEntMan.RemoveComponent<StationAiEmergencyLightComponent>(inside);
            Assert.That(SComp<Robust.Server.GameObjects.PointLightComponent>(inside).Enabled, Is.False);
        });
    }

    [TestCase("MobCleanBot")]
    [TestCase("MobMedibot")]
    public async Task DispatchSelectsAnExistingBotAndRejectsASecondOrder(string prototype)
    {
        await Pair.CreateTestMap();
        EntityUid bot = default;
        await Server.WaitAssertion(Prepare);
        await Pair.RunTicksSync(30);
        await Server.WaitAssertion(() =>
        {
            var pathfinding = SEntMan.System<PathfindingSystem>();
            Assert.That(pathfinding.GetPoly(At(1)), Is.Not.Null);
            Assert.That(pathfinding.GetPoly(At(3)), Is.Not.Null);
            Grant(AiProjectId.DispatchBot);
            bot = SSpawnAtPosition(prototype, At(3));
            var previousRoute = SEntMan.System<NPCSteeringSystem>().Register(bot, At(4));
            previousRoute.Range = 4;
            previousRoute.ArriveOnLineOfSight = true;
            var available = new Dictionary<NetEntity, string>();
            _extensions.GetAvailableBots(_brain, available);
            Assert.That(available.ContainsKey(SEntMan.GetNetEntity(bot)), Is.True);
            _data.BotDestination = At(1);
            SEntMan.RemoveComponent<StationAiDispatchableComponent>(bot);
            Assert.That(_extensions.Dispatch(_brain, bot), Is.False);
            Assert.That(_data.BotDestination, Is.EqualTo(At(1)));
            Assert.That(_projects.Projects[AiProjectId.DispatchBot].Charges, Is.EqualTo(1));
            SEntMan.EnsureComponent<StationAiDispatchableComponent>(bot);
            Assert.That(_extensions.Dispatch(_brain, bot), Is.True);
            Assert.That(SComp<StationAiBotOrderComponent>(bot).Brain, Is.EqualTo(_brain));
            Assert.That(SComp<NPCSteeringComponent>(bot).Coordinates, Is.EqualTo(At(1)));
            Assert.That(SComp<NPCSteeringComponent>(bot).ArriveOnLineOfSight, Is.False);
            Assert.That(SComp<NPCSteeringComponent>(bot).Range, Is.LessThan(0.6f));
            Assert.That(_projects.Projects[AiProjectId.DispatchBot].Charges, Is.Zero);
            _projects.Projects[AiProjectId.DispatchBot].Charges = 1;
            _data.BotDestination = At(3);
            Assert.That(_extensions.Dispatch(_brain, bot), Is.False);
            Assert.That(_projects.Projects[AiProjectId.DispatchBot].Charges, Is.EqualTo(1));
            Assert.That(SComp<HTNComponent>(bot).Enabled, Is.False);
        });
        var finished = false;
        var progress = new List<string>();
        for (var i = 0; i < 36 && !finished; i++)
        {
            await Pair.RunTicksSync(10);
            await Server.WaitPost(() =>
            {
                finished = !SEntMan.HasComponent<StationAiBotOrderComponent>(bot);
                SEntMan.TryGetComponent<NPCSteeringComponent>(bot, out var steering);
                progress.Add($"{SGameTiming.CurTime}: {SComp<TransformComponent>(bot).Coordinates}, " +
                    $"steering={steering?.Status}, path={steering?.CurrentPath.Count}, failures={steering?.FailedPathCount}");
            });
        }
        await Server.WaitAssertion(() =>
        {
            Assert.That(finished, Is.True, "Bot did not finish the order");
            Assert.That(SComp<TransformComponent>(bot).Coordinates.TryDistance(SEntMan, At(1), out var distance), Is.True);
            Assert.That(distance, Is.LessThan(0.6f), string.Join("\n", progress));
            Assert.That(SComp<HTNComponent>(bot).Enabled, Is.True);
        });
    }

    [Test]
    public async Task MedicalWatchRequiresLiveVitalsFromAPoweredMonitoringServer()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            Grant(AiProjectId.MedicalWatch);
            var person = SSpawnAtPosition("MobHuman", At(2));
            Assert.That(_extensions.TogglePatient(_brain, _data, person), Is.False);
            var server = SSpawnAtPosition("CrewMonitoringServer", At(1));
            var power = SComp<ApcPowerReceiverComponent>(server);
            power.NeedsPower = false;
            power.Powered = true;
            var suit = SSpawnAtPosition("ClothingUniformJumpsuitColorGrey", At(2));
            Assert.That(SEntMan.System<InventorySystem>().TryEquip(person, suit, "jumpsuit", force: true), Is.True);
            var status = new ADTSuitSensorStatus(SEntMan.GetNetEntity(person), SEntMan.GetNetEntity(suit),
                "Test patient", "", "", new())
            {
                Mode = ADTSuitSensorMode.SensorVitals,
                IsAlive = true,
                IsActive = true,
                TotalDamage = 5,
                Timestamp = Server.ResolveDependency<IGameTiming>().CurTime,
            };
            var reports = SComp<ADTCrewMonitoringServerComponent>(server);
            var monitoring = SEntMan.System<ADTCrewMonitoringServerSystem>();
            Assert.That(reports.SubscriberConsoles, Does.Contain(_brain));
            void Report() => monitoring.IngestReport(new ADTSuitSensorReportEvent(suit, person, status,
                SEntMan.System<SharedTransformSystem>().GetMapCoordinates(person)));
            Report();
            Assert.That(_extensions.TogglePatient(_brain, _data, person), Is.True);
            power.Powered = false;
            status.TotalDamage = 80;
            Report();
            _extensions.UpdateSensors(_brain, _data, _projects);
            Assert.That(_data.Patients[person].Damage, Is.EqualTo(5));
            power.Powered = true;
            status.IsCritical = true;
            Report();
            Assert.That(_data.Patients[person].Damage, Is.EqualTo(80));
            Assert.That(_data.Patients[person].State, Is.EqualTo(Content.Shared.Mobs.MobState.Critical));
            Assert.That(reports.SnapshotDirty, Is.False);

            var delayed = new ADTCrewMonitoringServerUpdateEvent((server, reports), new()
            {
                ["delayed"] = new ADTSuitSensorStatus(SEntMan.GetNetEntity(person), SEntMan.GetNetEntity(suit),
                    "Test patient", "", "", new())
                {
                    Mode = ADTSuitSensorMode.SensorVitals,
                    IsAlive = true,
                    IsActive = true,
                    TotalDamage = 10,
                    Timestamp = status.Timestamp - TimeSpan.FromMilliseconds(1),
                },
            });
            SEntMan.EventBus.RaiseLocalEvent(_brain, ref delayed);
            Assert.That(delayed.Delivered, Is.True);
            Assert.That(_data.Patients[person].Damage, Is.EqualTo(80));
        });
    }

    [Test]
    public async Task DispatchStopsWithoutWakingABotControlledByAPlayer()
    {
        await Pair.CreateTestMap();
        EntityUid bot = default;
        EntityUid? original = null;
        await Server.WaitAssertion(() =>
        {
            Prepare();
            Grant(AiProjectId.DispatchBot);
            bot = SSpawnAtPosition("MobCleanBot", At(3));
            _data.BotDestination = At(1);
            Assert.That(_extensions.Dispatch(_brain, bot), Is.True);
            original = ServerSession!.AttachedEntity;
            Server.PlayerMan.SetAttachedEntity(ServerSession, bot);
        });
        try
        {
            await Pair.RunTicksSync(2);
            await Server.WaitAssertion(() =>
            {
                Assert.That(SEntMan.HasComponent<StationAiBotOrderComponent>(bot), Is.False);
                Assert.That(SComp<HTNComponent>(bot).Enabled, Is.True);
                Assert.That(SEntMan.HasComponent<ActiveNPCComponent>(bot), Is.False);
                Assert.That(SEntMan.HasComponent<NPCSteeringComponent>(bot), Is.False);
            });
        }
        finally
        {
            await Server.WaitPost(() => Server.PlayerMan.SetAttachedEntity(ServerSession!, original));
        }
    }

    [Test]
    public async Task DispatchStopsWithoutWakingAnIncapacitatedBot()
    {
        await Pair.CreateTestMap();
        EntityUid bot = default;
        await Server.WaitAssertion(() =>
        {
            Prepare();
            Grant(AiProjectId.DispatchBot);
            bot = SSpawnAtPosition("MobMedibot", At(3));
            _data.BotDestination = At(1);
            Assert.That(_extensions.Dispatch(_brain, bot), Is.True);
            SEntMan.System<MobStateSystem>().ChangeMobState(bot, MobState.Dead);
        });
        await Pair.RunTicksSync(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<StationAiBotOrderComponent>(bot), Is.False);
            Assert.That(SComp<HTNComponent>(bot).Enabled, Is.True);
            Assert.That(SEntMan.HasComponent<ActiveNPCComponent>(bot), Is.False);
            Assert.That(SEntMan.HasComponent<NPCSteeringComponent>(bot), Is.False);
        });
    }

    [Test]
    public async Task MedicalWatchKeepsConsoleSubscriptionsAndReleasesItsOwn()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            var server = SSpawnAtPosition("CrewMonitoringServer", At(1));
            var monitoring = SComp<ADTCrewMonitoringServerComponent>(server);
            var system = SEntMan.System<ADTCrewMonitoringServerSystem>();
            Grant(AiProjectId.MedicalWatch);
            Assert.That(monitoring.SubscriberConsoles, Does.Contain(_brain));
            Assert.That(system.HasAnySubscribers, Is.True);

            _projects.Projects[AiProjectId.MedicalWatch].Running = false;
            SEntMan.System<StationAiProjectsSystem>().SetNetworkProgram(_projects, AiProjectId.MedicalWatch, false);
            Assert.That(monitoring.SubscriberConsoles, Does.Not.Contain(_brain));
            Assert.That(system.HasAnySubscribers, Is.False);

            var console = SComp<ADTCrewMonitoringConsoleComponent>(_brain);
            SEntMan.EventBus.RaiseLocalEvent(_brain, new ADTCrewMonitoringScanCompleteMessage());
            SEntMan.EventBus.RaiseLocalEvent(_brain, new ADTCrewMonitoringSelectServerMessage(SEntMan.GetNetEntity(server)));
            Assert.That(console.SelectedServerUid, Is.EqualTo(server));
            Grant(AiProjectId.MedicalWatch);
            _projects.Projects[AiProjectId.MedicalWatch].Running = false;
            SEntMan.System<StationAiProjectsSystem>().SetNetworkProgram(_projects, AiProjectId.MedicalWatch, false);
            Assert.That(monitoring.SubscriberConsoles, Does.Contain(_brain));
            SEntMan.EventBus.RaiseLocalEvent(_brain, new ADTCrewMonitoringSelectServerMessage(SEntMan.GetNetEntity(server)));
            Assert.That(console.SelectedServerUid, Is.Null);
            Assert.That(system.HasAnySubscribers, Is.False);

            Grant(AiProjectId.MedicalWatch);
            system.RemoveSubscriber(monitoring, _brain);
            Assert.That(monitoring.SubscriberConsoles, Does.Contain(_brain));
            SEntMan.DeleteEntity(_brain);
            Assert.That(monitoring.SubscriberConsoles, Does.Not.Contain(_brain));
            Assert.That(system.HasAnySubscribers, Is.False);
        });
    }

    [Test]
    public async Task ConsoleResetSkipsServersDiscoveredOnlyByMedicalWatch()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            var known = SSpawnAtPosition("CrewMonitoringServer", At(1));
            SEntMan.EventBus.RaiseLocalEvent(_brain, new ADTCrewMonitoringScanCompleteMessage());
            Grant(AiProjectId.MedicalWatch);
            var other = SSpawnAtPosition("CrewMonitoringServer", At(2));
            var scanned = SComp<ADTCrewMonitoringServerComponent>(known);
            var unscanned = SComp<ADTCrewMonitoringServerComponent>(other);
            Assert.That(_data.MonitoringServers, Does.Contain(other));
            SComp<ApcPowerReceiverComponent>(known).Powered = true;
            SComp<ApcPowerReceiverComponent>(other).Powered = true;
            var patient = SSpawnAtPosition("MobHuman", At(3));
            var suit = SSpawnAtPosition("ClothingUniformJumpsuitColorGrey", At(3));
            var report = new ADTSuitSensorStatus(SEntMan.GetNetEntity(patient), SEntMan.GetNetEntity(suit),
                "Test patient", "", "", new()) { Mode = ADTSuitSensorMode.SensorBinary, IsAlive = true };
            SEntMan.System<ADTCrewMonitoringServerSystem>().IngestReport(new ADTSuitSensorReportEvent(
                suit, patient, report, SEntMan.System<SharedTransformSystem>().GetMapCoordinates(patient)));
            Assert.That(scanned.LastSensorSnapshot, Is.Not.Empty);
            Assert.That(unscanned.LastSensorSnapshot, Is.Not.Empty);

            SEntMan.EventBus.RaiseLocalEvent(_brain, new ADTCrewMonitoringResetSensorsMessage());
            Assert.That(scanned.LastSensorSnapshot, Is.Empty);
            Assert.That(unscanned.LastSensorSnapshot, Is.Not.Empty);
        });
    }

    [Test]
    public async Task MedicalWatchDoesNotResetTheSelectedConsoleWhenAnotherServerIsRemoved()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            var selected = SSpawnAtPosition("CrewMonitoringServer", At(1));
            var other = SSpawnAtPosition("CrewMonitoringServer", At(2));
            var console = SComp<ADTCrewMonitoringConsoleComponent>(_brain);
            var monitoring = SComp<ADTCrewMonitoringServerComponent>(selected);
            var select = new ADTCrewMonitoringSelectServerMessage(SEntMan.GetNetEntity(selected));
            SEntMan.EventBus.RaiseLocalEvent(_brain, new ADTCrewMonitoringScanCompleteMessage());
            SEntMan.EventBus.RaiseLocalEvent(_brain, select);
            Grant(AiProjectId.MedicalWatch);
            Assert.That(_data.MonitoringServers, Does.Contain(other));
            SEntMan.DeleteEntity(other);
            Assert.That(_data.MonitoringServers, Does.Not.Contain(other));
            Assert.That(console.SelectedServerUid, Is.EqualTo(selected));
            SEntMan.EventBus.RaiseLocalEvent(_brain, select);
            Assert.That(console.SelectedServerUid, Is.Null);
            Assert.That(monitoring.SubscriberConsoles, Does.Contain(_brain));
            Assert.That(SEntMan.System<ADTCrewMonitoringServerSystem>().HasAnySubscribers, Is.True);
        });
    }

    [TestCase(GrabStage.No, 1f, 1f)]
    [TestCase(GrabStage.Soft, 1f, 1f)]
    [TestCase(GrabStage.Hard, 1f, 1f)]
    [TestCase(GrabStage.Suffocate, 1f, 1f)]
    [TestCase(GrabStage.Hard, 0.8f, 0.6f)]
    public async Task StrongManipulatorsRemoveOnlyPullingPenalties(GrabStage stage, float walk, float sprint)
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            Prepare();
            var (borg, _) = Borg();
            SEntMan.EnsureComponent<GrabIntentComponent>(borg).GrabStage = stage;
            var crate = SSpawnAtPosition("WeaponMinigun", At(2));
            var puller = SEntMan.EnsureComponent<PullerComponent>(borg);
            puller.Pulling = crate;
            RefreshMovementSpeedModifiersEvent RefreshSpeed()
            {
                var ev = new RefreshMovementSpeedModifiersEvent();
                ev.ModifySpeed(walk, sprint);
                SEntMan.EventBus.RaiseLocalEvent(borg, ev);
                return ev;
            }

            var baseline = RefreshSpeed();
            Grant(AiProjectId.BorgStrongArms);
            _effects.RefreshBorgPrograms();
            var improved = RefreshSpeed();
            Assert.That(baseline.WalkSpeedModifier, Is.LessThan(improved.WalkSpeedModifier));
            Assert.That(improved.WalkSpeedModifier, Is.EqualTo(walk));
            Assert.That(improved.SprintSpeedModifier, Is.EqualTo(sprint));
            _projects.ConnectedGrid = null;
            _effects.RefreshBorgPrograms();
            var restored = RefreshSpeed();
            Assert.That(restored.WalkSpeedModifier, Is.EqualTo(baseline.WalkSpeedModifier));
            Assert.That(restored.SprintSpeedModifier, Is.EqualTo(baseline.SprintSpeedModifier));
        });
    }
}
