using System.Numerics;
using Content.Server.ADT.Silicons.StationAiOverhaul;
using Content.Server.Station.Systems;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Destructible;
using Content.Server.Power.Components;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.GameObjects;
using static Content.Shared.ADT.Silicons.StationAiOverhaul.AiProjectId;
using static Content.Shared.ADT.Silicons.StationAiOverhaul.AiProjectCommand;

namespace Content.IntegrationTests.Tests.ADT;

public sealed partial class StationAiOverhaulProjectsTest
{
    [Test]
    public async Task RejectedAndRepeatedCommandsDoNotFlushPendingChargeChanges()
    {
        await Connect();
        await Server.WaitAssertion(() =>
        {
            Research(Induction);
            Research(ChargeBorg);
            Assert.That(_projects.TryConsumeCharge(SPlayer, ChargeBorg));
            Command(ChargeBorg, Allocate, 0);
            AllocateCpu(0, 0);
            AllocateCpu(95, 10);
            Assert.That(_data.LastViews[ChargeBorg].Charges, Is.EqualTo(1));

            _projects.Update(1);
            Assert.That(_data.LastViews[ChargeBorg].Charges, Is.Zero);
            Assert.That(_data.LastViews[ChargeBorg].CanAllocate, Is.True);
        });
    }

    [Test]
    public async Task DetachedGridDoesNotShareTheStationsProjectNetwork()
    {
        await Connect();
        await Server.WaitAssertion(() =>
        {
            var stations = SEntMan.System<StationSystem>();
            var station = SEntMan.Spawn("ADTAiTestStation", MapData.MapCoords);
            var original = _data.Network;
            stations.AddGridToStation(station, MapData.Grid);
            _projects.Update(1);
            Command(MedicalHud, Allocate, 50);
            _projects.Update(2);
            Assert.That(original.Projects[MedicalHud].Progress, Is.EqualTo(1));

            stations.RemoveGridFromStation(station, MapData.Grid);
            _projects.Update(2);
            Assert.That(_data.Network, Is.Not.SameAs(original));
            Assert.That(_data.Network.Owner, Is.EqualTo(MapData.Grid.Owner));
            Assert.That(Project(MedicalHud).Progress, Is.Zero);
            Assert.That(original.Brains, Is.Empty);
            Assert.That(original.Projects[MedicalHud].Progress, Is.EqualTo(1));

            stations.AddGridToStation(station, MapData.Grid);
            _projects.Update(2);
            Assert.That(_data.Network, Is.SameAs(original));
            Assert.That(Project(MedicalHud).Progress, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task MovingAnAiBetweenStationsSelectsThatStationsProjects()
    {
        await Connect();
        await Server.WaitAssertion(() =>
        {
            var stations = SEntMan.System<StationSystem>();
            var originalStation = SEntMan.Spawn("ADTAiTestStation", MapData.MapCoords);
            stations.AddGridToStation(originalStation, MapData.Grid);
            _projects.Update(1);
            Research(CameraSpeed);
            Command(CameraSpeed, Start);
            AllocateCpu(20, 30);
            var original = _data.Network;

            var maps = SEntMan.System<SharedMapSystem>();
            var grid = maps.CreateGridEntity(MapData.MapId);
            maps.SetTile(grid, Vector2i.Zero, MapData.Tile.Tile);
            var destination = SEntMan.Spawn("ADTAiTestStation", MapData.MapCoords);
            stations.AddGridToStation(destination, grid);
            var core = SEntMan.SpawnAttachedTo("PlayerStationAiEmpty", new EntityCoordinates(grid.Owner, new Vector2(0.5f)));
            var receiver = SComp<ApcPowerReceiverComponent>(core);
            receiver.NeedsPower = false;
            receiver.Powered = true;
            Insert(SPlayer, core);
            _projects.Update(1);
            Assert.That(_data.Network, Is.Not.SameAs(original));
            Assert.That(Project(CameraSpeed).Researched, Is.False);
            Assert.That(_data.SciencePercent, Is.Zero);
            Assert.That(_data.CargoPercent, Is.Zero);
            Assert.That(original.Projects[CameraSpeed].Running, Is.True);
            Insert(SPlayer, _core);
            _projects.Update(1);
            Assert.That(_data.Network, Is.SameAs(original));
            Assert.That(_projects.IsRunning(SPlayer, CameraSpeed), Is.True);
            Assert.That(_data.SciencePercent, Is.EqualTo(20));
            Assert.That(_data.CargoPercent, Is.EqualTo(30));
        });
    }

    [Test]
    public async Task DebugCoreOverridesNetworkResourcesOnlyWhileOccupied()
    {
        await Connect();
        await Server.WaitAssertion(() =>
        {
            var core = Machine("ADTPlayerStationAiDebug", 1);
            var debug = SComp<StationAiDebugCoreComponent>(core);
            Assert.That(debug.Resources, Is.EqualTo(999));
            debug.Resources = 42;
            var other = SEntMan.SpawnAttachedTo("StationAiBrain", MapData.GridCoords);
            Insert(other, core);
            _projects.Update(1);
            Assert.That(_data.Cpu, Is.EqualTo(42));
            Assert.That(_data.Ram, Is.EqualTo(42));
            Assert.That(_data.PhysicalCpu, Is.EqualTo(1));
            Assert.That(SComp<StationAiProjectsComponent>(other).PhysicalRam, Is.EqualTo(42));
            Assert.That(Project(MedicalHud).Researched, Is.True);

            SEntMan.DeleteEntity(other);
            _projects.Update(1);
            Assert.That(_data.Cpu, Is.EqualTo(1));
            Assert.That(_data.Ram, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task StationProgramsChargesAndCpuSettingsAreSharedAndAppliedToEveryAi()
    {
        await Connect();
        await Server.WaitAssertion(() =>
        {
            var station = SEntMan.Spawn("ADTAiTestStation", MapData.MapCoords);
            SEntMan.System<StationSystem>().AddGridToStation(station, MapData.Grid);
            var hardware = SComp<StationAiServerComponent>(Machine("ADTStationAiServer", 2));
            hardware.Ram = 8;
            _projects.Update(1);
            Research(Firewall);
            Command(Firewall, Start);
            Research(Induction);
            Research(ChargeBorg);
            var maps = SEntMan.System<SharedMapSystem>();
            var grid = maps.CreateGridEntity(MapData.MapId);
            maps.SetTile(grid, Vector2i.Zero, MapData.Tile.Tile);
            SEntMan.System<StationSystem>().AddGridToStation(station, grid);
            var otherCore = SEntMan.SpawnAttachedTo("PlayerStationAiEmpty", new EntityCoordinates(grid.Owner, new Vector2(0.5f)));
            var receiver = SComp<ApcPowerReceiverComponent>(otherCore);
            receiver.NeedsPower = false;
            receiver.Powered = true;
            var other = SEntMan.SpawnAttachedTo("StationAiBrain", MapData.GridCoords);
            Insert(other, otherCore);
            _projects.Update(1);
            var peer = SComp<StationAiProjectsComponent>(other);
            Assert.That(peer.Network, Is.SameAs(_data.Network));
            Assert.That(SEntMan.HasComponent<StationAiFirewallComponent>(SPlayer), Is.True);
            Assert.That(SEntMan.HasComponent<StationAiFirewallComponent>(other), Is.True);
            Assert.That(SComp<StationAiProgramActionsComponent>(other).Granted, Does.ContainKey(ChargeBorg));
            Assert.That(_projects.TryConsumeCharge(other, ChargeBorg), Is.True);
            Assert.That(_projects.CanUseAbility(SPlayer, ChargeBorg), Is.False);
            Command(ChargeBorg, Allocate, 50);
            AllocateCpu(20, 30);
            Assert.That(peer.UsedCpuPercent, Is.EqualTo(100));
            Assert.That(peer.SciencePercent, Is.EqualTo(20));
            Assert.That(peer.CargoPercent, Is.EqualTo(30));
            Assert.That(peer.Projects[ChargeBorg].Allocation, Is.EqualTo(50));
            Assert.That(peer.LastViews, Is.Not.SameAs(_data.LastViews));

            Server.PlayerMan.SetAttachedEntity(ServerSession!, other);
            try
            {
                Assert.That(SUiSys.TryOpenUi(other, Key, other), Is.True);
                SEntMan.EventBus.RaiseLocalEvent(other, new AiProjectCommandMessage(Firewall, Stop)
                {
                    Actor = other,
                    UiKey = Key,
                });
                Assert.That(Project(Firewall).Running, Is.False);
                Assert.That(SEntMan.HasComponent<StationAiFirewallComponent>(SPlayer), Is.False);
                Assert.That(SEntMan.HasComponent<StationAiFirewallComponent>(other), Is.False);
                SEntMan.EventBus.RaiseLocalEvent(other, new AiCpuAllocationMessage(21, 30)
                {
                    Actor = other,
                    UiKey = Key,
                });
                Assert.That(_data.SciencePercent, Is.EqualTo(20));
                Assert.That(peer.LastViews.Keys, Is.EquivalentTo(_data.Projects.Keys));
            }
            finally
            {
                SUiSys.CloseUi(other, Key, other);
                Server.PlayerMan.SetAttachedEntity(ServerSession!, SPlayer);
            }
        });
    }

    [Test]
    public async Task StationKeepsProjectsAndSettingsAfterTheLastAiIsDestroyed()
    {
        await Connect();
        await Server.WaitAssertion(() =>
        {
            Research(CameraSpeed);
            Command(CameraSpeed, Start);
            var station = SEntMan.Spawn("ADTAiTestStation", MapData.MapCoords);
            SEntMan.System<StationSystem>().AddGridToStation(station, MapData.Grid);
            _projects.Update(1);
            Command(MedicalHud, Allocate, 25);
            AllocateCpu(20, 30);
            _projects.Update(10);
            var progress = Project(MedicalHud).Progress;
            var network = _data.Network;
            SEntMan.System<SharedDestructibleSystem>().DestroyEntity(_core);
            SEntMan.DeleteEntity(_core);
            Assert.That(SEntMan.EntityExists(SPlayer), Is.False);
            Assert.That(network.Brains, Is.Empty);
            _projects.Update(20);
            Assert.That(network.Projects[MedicalHud].Progress, Is.EqualTo(progress));
            Assert.That(SComp<StationAiProjectNetworkComponent>(station).Network, Is.SameAs(network));
            var replacement = SEntMan.SpawnAttachedTo("StationAiBrain", MapData.GridCoords);
            Insert(replacement, Machine("PlayerStationAiEmpty", 4));
            _projects.Update(1);
            var replacementData = SComp<StationAiProjectsComponent>(replacement);
            Assert.That(replacementData.Network, Is.SameAs(network));
            Assert.That(replacementData.Projects[CameraSpeed].Researched, Is.True);
            Assert.That(_projects.IsRunning(replacement, CameraSpeed), Is.True);
            Assert.That(replacementData.Projects[MedicalHud].Progress, Is.EqualTo(progress + 0.25f).Within(0.001f));
            Assert.That(replacementData.SciencePercent, Is.EqualTo(20));
            Assert.That(replacementData.CargoPercent, Is.EqualTo(30));
            Assert.That(replacementData.Projects[MedicalHud].Allocation, Is.EqualTo(25));
            Assert.That(replacementData.Modifier(AiModifier.CameraCooldownReduction), Is.EqualTo(0.5f));
            Server.PlayerMan.SetAttachedEntity(ServerSession!, replacement);
        });
    }
}
