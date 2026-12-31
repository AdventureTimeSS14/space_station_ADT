using System;
using System.Linq;
using System.Numerics;
using Content.Client.Actions;
using Content.Client.ADT.Guidebook;
using Content.Client.ADT.Silicons.StationAiOverhaul.UI;
using Content.IntegrationTests.Tests.Interaction;
using Content.Server.ADT.Silicons.StationAiOverhaul;
using Content.Server.ADT.StationAi;
using Content.Server.Power.Components;
using Content.Server.Station.Systems;
using Content.Shared.Actions.Components;
using Content.Shared.ADT.Medical.CrewMonitoring;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Cargo.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Movement.Components;
using Content.Shared.Research.Components;
using Content.Shared.Silicons.StationAi;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using static Content.Shared.ADT.Silicons.StationAiOverhaul.AiProjectId;
using static Content.Shared.ADT.Silicons.StationAiOverhaul.AiProjectCommand;

namespace Content.IntegrationTests.Tests.ADT;

[TestFixture]
public sealed partial class StationAiOverhaulProjectsTest : InteractionTest
{
    protected override string PlayerPrototype => "StationAiBrain";
    private const StationAiProgramUiKey Key = StationAiProgramUiKey.Projects;
    private StationAiProjectsSystem _projects = null!;
    private StationAiProjectsComponent _data = null!;
    private EntityUid _core;

    [TestPrototypes]
    private const string Station = @"
- type: entity
  id: ADTAiTestStation
  components:
  - type: StationData
  - type: StationBankAccount
    increasePerSecond: 0
";

    private EntityUid Machine(string prototype, int x)
    {
        var uid = SEntMan.SpawnAttachedTo(prototype, MapData.GridCoords.Offset(new Vector2(x + 0.5f, 0.5f)));
        var receiver = SComp<ApcPowerReceiverComponent>(uid);
        receiver.NeedsPower = false;
        receiver.Powered = true;
        return uid;
    }

    private void Insert(EntityUid brain, EntityUid holder)
    {
        var slot = SComp<StationAiHolderComponent>(holder).Slot;
        Assert.That(SEntMan.System<ItemSlotsSystem>().TryInsert(holder, slot, brain, null), Is.True);
        Assert.That(slot.Item, Is.EqualTo(brain));
    }

    private async Task Connect()
    {
        for (var i = 0; i <= 4; i++)
            await SetTile(Plating, SEntMan.GetNetCoordinates(MapData.GridCoords.Offset(new Vector2(i + 0.5f, 0.5f))), MapData.Grid);

        await Server.WaitAssertion(() =>
        {
            _projects = SEntMan.System<StationAiProjectsSystem>();
            _core = Machine("PlayerStationAiEmpty", 0);
            Insert(SPlayer, _core);
            _data = SComp<StationAiProjectsComponent>(SPlayer);
            Target = Player;
        });
        await RunSeconds(2.2f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(_data.Connected, Is.True);
            Assert.That(SEntMan.AllEntities<StationAiServerComponent>(), Is.Empty);
            Assert.That(_data.Cpu, Is.EqualTo(1));
            Assert.That(_data.Ram, Is.EqualTo(1));
        });
        await ToggleProjects(open: true);
    }

    private bool IsProjectsAction(Entity<ActionComponent> action) =>
        CEntMan.GetComponent<MetaDataComponent>(action).EntityPrototype?.ID == "ActionStationAiProjects";

    private async Task ToggleProjects(bool open)
    {
        await Client.WaitPost(() =>
        {
            var actions = CEntMan.System<ActionsSystem>();
            actions.TriggerAction(actions.GetClientActions().Single(IsProjectsAction));
        });
        await RunTicks(15);
        await RunUntilSynced();
        Assert.That(SUiSys.IsUiOpen(SPlayer, Key, SPlayer), Is.EqualTo(open));
        Assert.That(TryFindWindow<AiProjectsWindow>(out _), Is.EqualTo(open));
    }

    private void Command(AiProjectId id, AiProjectCommand action, int value = 0, EntityUid? actor = null)
    {
        SEntMan.EventBus.RaiseLocalEvent(SPlayer, new AiProjectCommandMessage(id, action, value)
        {
            Actor = actor ?? SPlayer,
            UiKey = Key,
        });
    }

    private void AllocateCpu(int science, int cargo, EntityUid? actor = null)
    {
        SEntMan.EventBus.RaiseLocalEvent(SPlayer, new AiCpuAllocationMessage(science, cargo)
        {
            Actor = actor ?? SPlayer,
            UiKey = Key,
        });
    }

    private AiProjectProgress Project(AiProjectId id) => _data.Projects[id];

    private AiProjectId ProjectWithModifier(AiModifier modifier) =>
        _data.Catalog.Values.Single(d => d.Modifiers.ContainsKey(modifier)).Number;

    [Test]
    public async Task CpuControlsKeepDraftAndRespectRunningProjects()
    {
        await Connect();
        var panel = GetWindow<AiProjectsWindow>().Panel;
        await Client.WaitAssertion(() =>
        {
            Assert.That(panel.SciencePercent.Value, Is.Zero);
            Assert.That(panel.CargoPercent.Value, Is.Zero);
            panel.SciencePercent.LineEditControl.SetText("40", invokeEvent: true);
            panel.CargoPercent.Value = 61;
            Assert.That(panel.ApplyCpu.Disabled, Is.True);
            panel.CargoPercent.LineEditControl.SetText("40", invokeEvent: true);
        });
        await RunSeconds(1.25f);
        await RunUntilSynced();
        Assert.That(panel.SciencePercent.Value, Is.EqualTo(40));
        Assert.That(panel.CargoPercent.Value, Is.EqualTo(40));
        Assert.That(panel.AiPercent.Text, Does.Contain("20"));
        Assert.That(panel.ApplyCpu.Disabled, Is.False);
        await ClickControl(panel.ApplyCpu);
        await RunUntilSynced();
        Assert.That(panel.ApplyCpu.Disabled, Is.True);
        await ClickControl(panel.Tree[CameraSpeed]);
        Assert.That(panel.Quarter.Disabled, Is.True);
        await ClickControl(panel.AllocateFree);
        await RunSeconds(1.25f);
        await RunUntilSynced();
        await Server.WaitAssertion(() =>
        {
            Assert.That(_data.SciencePercent, Is.EqualTo(40));
            Assert.That(_data.CargoPercent, Is.EqualTo(40));
            Assert.That(Project(CameraSpeed).Allocation, Is.EqualTo(20));
            Assert.That(_data.UsedCpuPercent, Is.EqualTo(100));
        });
        await Client.WaitAssertion(() =>
        {
            panel.CargoPercent.Value = 41;
            Assert.That(panel.CpuLimit.Visible, Is.True);
            Assert.That(panel.ApplyCpu.Disabled, Is.True);
            var size = new Vector2(900, 570);
            panel.Measure(size);
            panel.Arrange(UIBox2.FromDimensions(Vector2.Zero, size));
            Assert.That(panel.SciencePercent.GlobalRect.Right, Is.LessThan(panel.CargoPercent.GlobalRect.Left));
            Assert.That(panel.CargoPercent.GlobalRect.Right, Is.LessThan(panel.AiPercent.GlobalRect.Left));
            Assert.That(panel.AiPercent.GlobalRect.Right, Is.LessThan(panel.CpuLimit.GlobalRect.Left));
            Assert.That(panel.CpuLimit.GlobalRect.Right, Is.LessThan(panel.ApplyCpu.GlobalRect.Left));
            Assert.That(panel.GlobalRect.Encloses(panel.ApplyCpu.GlobalRect), Is.True);
            panel.CargoPercent.Value = 80;
            panel.SciencePercent.Value = 0;
            Assert.That(panel.ApplyCpu.Disabled, Is.False);
        });
        await ClickControl(panel.ApplyCpu);
        await RunUntilSynced();
        await ToggleProjects(open: false);
        await Server.WaitAssertion(() =>
        {
            Assert.That(_data.SciencePercent, Is.Zero);
            Assert.That(_data.CargoPercent, Is.EqualTo(80));
            Assert.That(Project(CameraSpeed).Allocation, Is.EqualTo(20));
        });
        await ToggleProjects(open: true);
        panel = GetWindow<AiProjectsWindow>().Panel;
        Assert.That(panel.CargoPercent.Value, Is.EqualTo(80));
        Assert.That(panel.SciencePercent.Value, Is.Zero);
        await CloseBui(Key);
    }

    [Test]
    public async Task CpuSharesPayOnlySelectedDestinationsAndNeverOvercommit()
    {
        await Connect();
        await Server.WaitAssertion(() =>
        {
            var station = SEntMan.Spawn("ADTAiTestStation", MapData.MapCoords);
            SEntMan.System<StationSystem>().AddGridToStation(station, MapData.Grid);
            var bank = SComp<StationBankAccountComponent>(station);
            var database = SComp<ResearchServerComponent>(Machine("ResearchAndDevelopmentServer", 3));
            var money = bank.Accounts[bank.PrimaryAccount];
            var points = database.Points;
            _projects.Update(1);
            AllocateCpu(40, 40);
            AllocateCpu(40, 40);
            Command(MedicalHud, Allocate, 21);
            Assert.That(Project(MedicalHud).Allocation, Is.Zero);
            Command(MedicalHud, Allocate, 20);
            AllocateCpu(41, 40);
            AllocateCpu(0, 101);
            AllocateCpu(-1, 20);
            AllocateCpu(35, -1);
            AllocateCpu(int.MaxValue, int.MaxValue);
            Assert.That(_data.SciencePercent, Is.EqualTo(40));
            Assert.That(_data.CargoPercent, Is.EqualTo(40));
            Assert.That(_data.UsedCpuPercent, Is.EqualTo(100));
            _projects.Update(1000);
            Assert.That(database.Points - points, Is.EqualTo(20));
            Assert.That(bank.Accounts[bank.PrimaryAccount] - money, Is.EqualTo(10));
            Assert.That(Project(MedicalHud).Progress, Is.EqualTo(200).Within(0.001f));

            Command(MedicalHud, Allocate, 0);
            AllocateCpu(0, 100);
            _projects.Update(200);
            Assert.That(database.Points - points, Is.EqualTo(20));
            Assert.That(bank.Accounts[bank.PrimaryAccount] - money, Is.EqualTo(15));
            AllocateCpu(100, 0);
            _projects.Update(200);
            Assert.That(database.Points - points, Is.EqualTo(30));
            Assert.That(bank.Accounts[bank.PrimaryAccount] - money, Is.EqualTo(15));
            AllocateCpu(0, 0);
            _projects.Update(200);
            Assert.That(database.Points - points, Is.EqualTo(30));
            Assert.That(bank.Accounts[bank.PrimaryAccount] - money, Is.EqualTo(15));
            Assert.That(Project(MedicalHud).Progress, Is.EqualTo(200).Within(0.001f));
        });
    }

    [Test]
    public async Task MiningFailoverRedirectsOnlyResearchAndRestoresItWhenPowerReturns()
    {
        await Connect();
        await Server.WaitAssertion(() =>
        {
            var station = SEntMan.Spawn("ADTAiTestStation", MapData.MapCoords);
            SEntMan.System<StationSystem>().AddGridToStation(station, MapData.Grid);
            var bank = SComp<StationBankAccountComponent>(station);
            var server = Machine("ResearchAndDevelopmentServer", 3);
            var database = SComp<ResearchServerComponent>(server);
            var power = SComp<ApcPowerReceiverComponent>(server);
            Research(Mining);
            Research(ResearchBoost);
            Research(ProjectWithModifier(AiModifier.MiningYield));
            Research(ProjectWithModifier(AiModifier.ScienceYield));
            var fallback = ProjectWithModifier(AiModifier.ScienceFallback);
            Research(fallback);
            var money = bank.Accounts[bank.PrimaryAccount];
            var points = database.Points;
            _projects.Update(200);
            Assert.That(database.Points, Is.EqualTo(points));
            Assert.That(bank.Accounts[bank.PrimaryAccount], Is.EqualTo(money));

            AllocateCpu(40, 40);
            _projects.Update(400);
            Assert.That(database.Points - points, Is.EqualTo(33));
            Assert.That(bank.Accounts[bank.PrimaryAccount] - money, Is.EqualTo(21));
            Command(MedicalHud, Allocate, 20);
            power.Powered = false;
            _projects.Update(400);
            Assert.That(database.Points - points, Is.EqualTo(33));
            Assert.That(bank.Accounts[bank.PrimaryAccount] - money, Is.EqualTo(26));
            Command(fallback, Start);
            _projects.Update(400);
            Assert.That(database.Points - points, Is.EqualTo(33));
            Assert.That(bank.Accounts[bank.PrimaryAccount] - money, Is.EqualTo(36));
            power.Powered = true;
            _projects.Update(400);
            Assert.That(database.Points - points, Is.EqualTo(67));
            Assert.That(bank.Accounts[bank.PrimaryAccount] - money, Is.EqualTo(41));
            Assert.That(Project(MedicalHud).Progress, Is.EqualTo(240).Within(0.001f));
            Assert.That(_data.SciencePercent, Is.EqualTo(40));
            Assert.That(_data.CargoPercent, Is.EqualTo(40));
        });
    }

    [Test]
    public async Task ComputingUsesFreeMemoryAndUpdatesRunningProjects()
    {
        await Connect();
        await Server.WaitAssertion(() =>
        {
            Research(Compression);
            Research(MemoryComputing);
            Research(CameraSpeed);
            Command(MemoryComputing, Start);
            Assert.That(Project(MemoryComputing).Running, Is.False);
            Command(Compression, Start);
            Assert.That(_data.Ram, Is.EqualTo(4));
            Command(MemoryComputing, Start);
            Assert.That(Project(MemoryComputing).Running, Is.False);
            Command(Compression, Stop);

            var server = SComp<StationAiServerComponent>(Machine("ADTStationAiServer", 2));
            server.Ram = 2;
            server.Cpu = 9;
            _projects.Update(1);
            Command(MemoryComputing, Start);
            Command(MemoryComputing, Start);
            Command(Compression, Start);
            Assert.That(Project(Compression).Running, Is.False);
            Assert.That(_data.UsedRam, Is.EqualTo(3));
            Assert.That(_data.Cpu, Is.EqualTo(11.5f).Within(0.001f));
            Assert.That(_data.UsedCpuPercent, Is.Zero);

            Research(ProjectWithModifier(AiModifier.ComputingGain));
            Assert.That(_data.UsedRam, Is.EqualTo(2));
            Assert.That(_data.Cpu, Is.EqualTo(12f).Within(0.001f));
            Command(MedicalHud, Allocate, 50);
            _projects.Update(2);
            Assert.That(Project(MedicalHud).Progress, Is.EqualTo(12f).Within(0.001f));
            Command(MemoryComputing, Stop);
            Assert.That(_data.Cpu, Is.EqualTo(10));
            Assert.That(_data.UsedRam, Is.Zero);

            Command(CameraSpeed, Start);
            Command(MemoryComputing, Start);
            Assert.That(_data.UsedRam, Is.EqualTo(3));
            Command(MemoryComputing, Priority, 1);
            server.Ram = 0;
            _projects.Update(1);
            Assert.That(Project(MemoryComputing).Running, Is.False);
            Assert.That(Project(CameraSpeed).Running, Is.True);
            Assert.That(_data.UsedRam, Is.EqualTo(1));
            Assert.That(_data.Cpu, Is.EqualTo(10));

            Command(MemoryComputing, Start);
            Assert.That(Project(MemoryComputing).Running, Is.False);
            server.Ram = 2;
            _projects.Update(1);
            Command(MemoryComputing, Start);
            Assert.That(_data.Cpu, Is.EqualTo(12f).Within(0.001f));
            var power = SComp<ApcPowerReceiverComponent>(_core);
            power.Powered = false;
            _projects.Update(1);
            Assert.That(Project(MemoryComputing).Running, Is.True);
            Assert.That(_projects.IsRunning(SPlayer, MemoryComputing), Is.False);
            Assert.That(_data.UsedRam, Is.Zero);
            Assert.That(_data.Cpu, Is.Zero);
            power.Powered = true;
            _projects.Update(1);
            Assert.That(_data.Cpu, Is.EqualTo(12));
        });
    }

    [Test]
    public async Task ProjectsShowGuideAndCurrentExchangeRates()
    {
        await Connect();
        var window = GetWindow<AiProjectsWindow>();
        Assert.That(window.HelpButton.VisibleInTree, Is.True);
        await ClickControl(window.HelpButton);
        var guide = GetWindow<ADTGuidebookWindow>();
        Assert.That(guide.Selected?.Id, Is.EqualTo("ADTStationAi"));
        await Client.WaitPost(() => guide.HandleClick("ADTStationAiServers"));
        Assert.That(guide.Selected?.Id, Is.EqualTo("ADTStationAiServers"));
        await Client.WaitPost(() => guide.HandleClick("ADTStationAi"));
        Assert.That(guide.Selected?.Id, Is.EqualTo("ADTStationAi"));
        await Client.WaitPost(guide.Close);
        await Server.WaitAssertion(() =>
        {
            Research(MemoryComputing);
            Research(Compression);
        });
        await RunUntilSynced();
        var panel = window.Panel;
        var computing = panel.Tree[MemoryComputing];
        await ClickControl(panel.Tree[Compression]);
        await ClickControl(panel.Toggle);
        await RunUntilSynced();
        await ClickControl(computing);
        Assert.That(computing.Description, Does.Contain("15"));
        Assert.That(panel.ProjectType.Text, Does.Contain("3"));
        Assert.That(panel.Toggle.Disabled, Is.True);
        Assert.That(panel.Toggle.ToolTip, Does.Contain(panel.Tree[Compression].Title.Text));
        await Server.WaitAssertion(() =>
        {
            Command(Compression, Stop);
            Research(ProjectWithModifier(AiModifier.ComputingGain));
            Research(ProjectWithModifier(AiModifier.CompressionGain));
        });
        await RunUntilSynced();
        Assert.That(computing.Description, Does.Contain("20"));
        Assert.That(panel.ProjectType.Text, Does.Contain("2"));
        Assert.That(panel.Tree[Compression].Description, Does.Contain("10").And.Contain("4"));
    }

    [Test]
    public async Task CompressionAndAutoRechargeOnlyUseTheAiShare()
    {
        await Connect();
        await Server.WaitAssertion(() =>
        {
            Research(Compression);
            Research(Induction);
            Research(ChargeBorg);
            var auto = ProjectWithModifier(AiModifier.AutoRecharge);
            Research(auto);
            Command(auto, Start);
            AllocateCpu(40, 46);
            Command(Compression, Start);
            Assert.That(Project(Compression).Running, Is.False);
            AllocateCpu(40, 40);
            Command(Compression, Start);
            Assert.That(_data.UsedCpuPercent, Is.EqualTo(95));
            Assert.That(_projects.TryConsumeCharge(SPlayer, ChargeBorg), Is.True);
            Assert.That(Project(ChargeBorg).Allocation, Is.EqualTo(5));
            AllocateCpu(0, 81);
            Assert.That(_data.CargoPercent, Is.EqualTo(40));
            Assert.That(_data.UsedCpuPercent, Is.EqualTo(100));
            _projects.Update(100);
            Assert.That(Project(ChargeBorg).Progress, Is.EqualTo(6.25f).Within(0.001f));
        });
    }

    [Test]
    public async Task CameraProgramHalvesTheCrewMonitorJumpCooldown()
    {
        await Connect();
        await Server.WaitAssertion(() =>
        {
            var target = SEntMan.SpawnAttachedTo("SurveillanceCameraGeneral", MapData.GridCoords);
            var cooldown = SComp<AiEyeTeleportComponent>(_core);
            void Jump()
            {
                SEntMan.EventBus.RaiseLocalEvent(SPlayer, new ADTCrewMonitoringAiEyeTeleportMessage(SEntMan.GetNetEntity(target))
                {
                    Actor = SPlayer,
                    UiKey = ADTCrewMonitoringUIKey.Key,
                });
            }

            Jump();
            Assert.That(cooldown.NextTeleportAt - Server.Timing.CurTime, Is.EqualTo(TimeSpan.FromSeconds(10)));
            Research(CameraSpeed);
            Command(CameraSpeed, Start);
            cooldown.NextTeleportAt = TimeSpan.Zero;
            Jump();
            Assert.That(cooldown.NextTeleportAt - Server.Timing.CurTime, Is.EqualTo(TimeSpan.FromSeconds(5)));
        });
    }

    [Test]
    public async Task BorgResearchCardAllocatesAndPausesCoreCpu()
    {
        await Connect();
        var panel = GetWindow<AiProjectsWindow>().Panel;
        await Client.WaitPost(() => panel.Branches.CurrentTab = (int) AiProjectBranch.Borg);
        await ClickControl(panel.Tree[BorgMaintenance]);
        await ClickControl(panel.Half);
        for (var i = 0; i < 10; i++)
            await ClickControl(panel.More);
        await ClickControl(panel.ApplyAllocation);
        await ClickControl(panel.ApplyAllocation);
        await RunSeconds(2.25f);
        await RunUntilSynced();
        await Server.WaitAssertion(() =>
        {
            Assert.That(Project(BorgMaintenance).Allocation, Is.EqualTo(60));
            Assert.That(Project(BorgMaintenance).Progress, Is.Positive);
            Assert.That(_data.UsedCpuPercent, Is.EqualTo(60));
        });
        Assert.That(panel.Progress.Value, Is.Positive);
        Assert.That(panel.Pause.Disabled, Is.False);
        await ClickControl(panel.Pause);
        await RunSeconds(1.25f);
        await RunUntilSynced();
        Assert.That(panel.Allocation, Is.Zero);
        Assert.That(panel.Pause.Disabled, Is.True);
        var paused = panel.Progress.Value;
        await RunSeconds(1.25f);
        await RunUntilSynced();
        await Server.WaitAssertion(() =>
        {
            Assert.That(_data.UsedCpuPercent, Is.Zero);
            Assert.That(Project(BorgMaintenance).Progress, Is.EqualTo(paused).Within(0.001f));
        });
        await CloseBui(Key);
    }

    [Test]
    public async Task ProgramControlsUpdateTheSelectedProjectAcrossServerRefreshes()
    {
        await Connect();
        await Server.WaitAssertion(() =>
        {
            Research(CameraSpeed);
            Research(MedicalHud);
        });
        await RunUntilSynced();

        var panel = GetWindow<AiProjectsWindow>().Panel;
        await ClickControl(panel.Completed);
        await ClickControl(panel.Tree[MedicalHud]);
        Assert.That(panel.ProgramRow.Visible, Is.True);
        Assert.That(panel.AllocationRow.Visible, Is.False);
        Assert.That(panel.Toggle.Disabled, Is.False);
        await ClickControl(panel.Toggle);
        await ClickControl(panel.High);
        await RunSeconds(1.25f);
        await RunUntilSynced();

        await Server.WaitAssertion(() =>
        {
            Assert.That(Project(MedicalHud).Running, Is.True);
            Assert.That(Project(MedicalHud).Priority, Is.EqualTo(3));
            Assert.That(Project(CameraSpeed).Running, Is.False);
            Assert.That(Project(CameraSpeed).Priority, Is.EqualTo(2));
            Assert.That(_data.UsedRam, Is.EqualTo(1));
        });
        Assert.That(panel.Completed.Pressed, Is.True);
        Assert.That(panel.Tree.Selected, Is.EqualTo(MedicalHud));
        Assert.That(panel.High.Pressed, Is.True);
        await ClickControl(panel.High);
        await RunUntilSynced();
        Assert.That(panel.High.Pressed, Is.True, "Повторный щелчок снял отметку текущего приоритета.");
        Assert.That(panel.Toggle.Disabled, Is.False);
        await ClickControl(panel.Tree[CameraSpeed]);
        Assert.That(panel.Toggle.Disabled, Is.True);
        Assert.That(panel.High.Pressed, Is.False);
        await ClickControl(panel.Tree[MedicalHud]);
        Assert.That(panel.High.Pressed, Is.True);
        await ClickControl(panel.Toggle);
        await RunUntilSynced();
        await Server.WaitAssertion(() =>
        {
            Assert.That(Project(MedicalHud).Running, Is.False);
            Assert.That(_data.UsedRam, Is.Zero);
        });
        await ClickControl(panel.Tree[CameraSpeed]);
        Assert.That(panel.Toggle.Disabled, Is.False);
        await CloseBui(Key);
    }

    [Test]
    public async Task ProjectsRequireTheCoreOwnerAndPersistOnIntellicard()
    {
        await Connect();
        await SendBui(Key, new AiProjectCommandMessage(CameraSpeed, Allocate, 75));
        await SendBui(Key, new AiProjectCommandMessage(CameraSpeed, Allocate, 75));
        await SendBui(Key, new AiProjectCommandMessage(Cooling, Allocate, 26));
        await SendBui(Key, new AiProjectCommandMessage(Examine, Allocate, 25));
        await Server.WaitAssertion(() =>
        {
            Assert.That(_data.UsedCpuPercent, Is.EqualTo(75));
            var visitor = SEntMan.SpawnAttachedTo("MobHuman", MapData.GridCoords);
            SEntMan.EnsureComponent<StationAiOverlayComponent>(visitor);
            Assert.That(SUiSys.TryOpenUi(SPlayer, Key, visitor), Is.False);
            Command(CameraSpeed, Allocate, 100, visitor);
            AllocateCpu(10, 15, visitor);
            Assert.That(_data.UsedCpuPercent, Is.EqualTo(75));
            Assert.That(SEntMan.HasComponent<StationAiProjectsComponent>(visitor), Is.False);
            Command((AiProjectId) 9, Allocate, 20);
            Command(CameraSpeed, Allocate, -1);
            Command(CameraSpeed, Allocate, 101);
            Command(CameraSpeed, Start);
            Assert.That(Project(CameraSpeed).Running, Is.False);
            Assert.That(Project(CameraSpeed).Allocation, Is.EqualTo(75));
            var power = SComp<ApcPowerReceiverComponent>(_core);
            power.Powered = false;
            AllocateCpu(10, 15);
            Assert.That(_data.UsedCpuPercent, Is.EqualTo(75));
            Command(CameraSpeed, Allocate, 0);
            Assert.That(Project(CameraSpeed).Allocation, Is.EqualTo(75));
            _projects.Update(1);
            Assert.That(SUiSys.IsUiOpen(SPlayer, Key, SPlayer), Is.False);
            Assert.That(SUiSys.TryOpenUi(SPlayer, Key, SPlayer), Is.False);
            power.Powered = true;
            _projects.Update(1);
        });
        await RunUntilSynced();
        Assert.That(TryFindWindow<AiProjectsWindow>(out _), Is.False);
        await Server.WaitAssertion(() =>
        {
            Command(CameraSpeed, Allocate, 0);
            Assert.That(Project(CameraSpeed).Allocation, Is.EqualTo(75));
            AllocateCpu(10, 15);
            Assert.That(_data.UsedCpuPercent, Is.EqualTo(75));
            var before = Project(CameraSpeed).Progress;
            _projects.Update(10);
            Assert.That(Project(CameraSpeed).Progress - before, Is.InRange(7.5f, 8.26f));
        });

        await ToggleProjects(open: true);
        await Server.WaitAssertion(() =>
        {
            var card = SEntMan.SpawnAttachedTo("Intellicard", MapData.GridCoords);
            Insert(SPlayer, card);
            Assert.That(SUiSys.TryOpenUi(SPlayer, Key, SPlayer), Is.False);
            Command(CameraSpeed, Allocate, 0);
            Assert.That(Project(CameraSpeed).Allocation, Is.EqualTo(75));
            var stored = Project(CameraSpeed).Progress;
            _projects.Update(30);
            Assert.That(_data.Connected, Is.False);
            Assert.That(_data.Cpu, Is.Zero);
            Assert.That(_data.PhysicalRam, Is.Zero);
            Assert.That(Project(CameraSpeed).Progress, Is.EqualTo(stored));
        });
        await CheckClientRelay(false);
        Assert.That(TryFindWindow<AiProjectsWindow>(out _), Is.False);
        await Server.WaitAssertion(() =>
        {
            Insert(SPlayer, _core);
            _projects.Update(350);
            Assert.That(_data.Cpu, Is.EqualTo(1));
            Assert.That(_data.PhysicalRam, Is.EqualTo(1));
            Assert.That(Project(CameraSpeed).Researched, Is.True);
            Assert.That(_data.UsedCpuPercent, Is.Zero);
        });
        await CheckClientRelay(true);
        await ToggleProjects(open: true);
        await CloseBui(Key);

        async Task CheckClientRelay(bool inCore)
        {
            await RunTicks(15);
            await RunUntilSynced();
            await Client.WaitAssertion(() =>
            {
                Assert.That(CEntMan.System<ActionsSystem>().GetClientActions().Any(IsProjectsAction), Is.EqualTo(inCore));
                Assert.That(CEntMan.HasComponent<StationAiHeldComponent>(CPlayer), Is.EqualTo(inCore));
                Assert.That(CEntMan.HasComponent<RelayInputMoverComponent>(CPlayer), Is.EqualTo(inCore));
                Assert.That(CEntMan.GetComponent<InputMoverComponent>(CPlayer).CanMove, Is.EqualTo(inCore));
            });
        }
    }

    private void Research(AiProjectId id)
    {
        var state = Project(id);
        Command(id, Allocate, 100);
        Assert.That(state.Allocation, Is.EqualTo(100), id.ToString());
        _projects.Update(_data.Catalog[id].Cost / _data.Cpu + 1);
        Assert.That(state.Researched, Is.True, id.ToString());
        Assert.That(state.Allocation, Is.Zero);
    }

    [Test]
    public async Task AllProjectsRespectPrerequisitesPrioritiesAndCompressionBudget()
    {
        await Connect();
        await Server.WaitAssertion(() =>
        {
            Assert.That(_data.Catalog.Keys.Where(id => (byte) id <= 23).Select(id => (int) id), Is.EquivalentTo(new[]
                { 1, 2, 4, 6, 7, 8, 10, 11, 12, 13, 14, 15, 16, 17, 18, 21, 23 }));
            foreach (var (id, def) in _data.Catalog)
            {
                if (def.Requires == null)
                    continue;
                Command(id, Allocate, 10);
                Assert.That(Project(id).Allocation, Is.Zero, id.ToString());
            }
            foreach (var id in _data.Catalog.Keys.Where(id => (byte) id <= 23))
                Research(id);
            Command(ResearchBoost, Start);
            Assert.That(Project(ResearchBoost).Running, Is.False);
            Command(CameraSpeed, Start);
            Command(MedicalHud, Start);
            Assert.That(Project(MedicalHud).Running, Is.False);
            Command(Compression, Start);
            Command(Compression, Start);
            Command(MedicalHud, Start);
            Command(Firewall, Start);
            Assert.That(_data.Ram, Is.EqualTo(4));
            Assert.That(_data.UsedRam, Is.EqualTo(4));
            Assert.That(_data.UsedCpuPercent, Is.EqualTo(15));
            Command(CameraSpeed, Priority, 0);
            Assert.That(Project(CameraSpeed).Priority, Is.EqualTo(2));
            Command(CameraSpeed, Priority, 1);
            Command(MedicalHud, Priority, 3);
            Command(MedicalHud, Priority, 4);
            Assert.That(Project(MedicalHud).Priority, Is.EqualTo(3));
            Command(Compression, Stop);
            Assert.That(Project(CameraSpeed).Running, Is.False);
            Assert.That(Project(MedicalHud).Running, Is.True);
            Assert.That(Project(Firewall).Running, Is.False);
            Assert.That(_data.UsedRam, Is.EqualTo(1));
            var cabinet = Machine("ADTStationAiServer", 2);
            var server = SComp<StationAiServerComponent>(cabinet);
            server.Reserve = 30;
            var rack = SEntMan.SpawnAttachedTo("ADTStationAiRackFilled", MapData.GridCoords);
            var slots = SEntMan.System<ItemSlotsSystem>();
            Assert.That(slots.TryInsert(cabinet, "AiRack1", rack, null), Is.True);
            _projects.Update(1);
            Assert.That(server.Upgrades.Cooling, Is.EqualTo(10));
            Assert.That(_data.Cpu, Is.EqualTo(2));
            Assert.That(_data.PhysicalRam, Is.EqualTo(2));
            Assert.That(Project(CameraSpeed).Running, Is.False);
            Command(CameraSpeed, Start);
            Assert.That(Project(CameraSpeed).Running, Is.True);
            Command(CameraSpeed, Priority, 3);
            slots.EjectFromAllSlots(SEntity<ItemSlotsComponent>(cabinet));
            _projects.Update(1);
            Assert.That(_data.Cpu, Is.EqualTo(1));
            Assert.That(_data.PhysicalRam, Is.EqualTo(1));
            Assert.That(Project(CameraSpeed).Running, Is.False);
            Assert.That(Project(MedicalHud).Running, Is.True);
            Command(Compression, Start);
            Assert.That(Project(Compression).Running, Is.True);
            Insert(SPlayer, SEntMan.SpawnAttachedTo("Intellicard", MapData.GridCoords));
            _projects.Update(1);
            Assert.That(Project(Compression).Running, Is.True);
            Assert.That(_data.Cpu, Is.Zero);
            Assert.That(_data.Ram, Is.Zero);
            Assert.That(_data.UsedRam, Is.Zero);
            Insert(SPlayer, _core);
            _projects.Update(1);
            Assert.That(SEntMan.HasComponent<StationAiHeldComponent>(SPlayer), Is.True);
            Assert.That(_data.Projects.Where(pair => (byte) pair.Key <= 23).All(pair => pair.Value.Researched), Is.True);
        });
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task SharedInductionChargeSurvivesBothResearchOrders(bool apcFirst)
    {
        await Connect();
        await Server.WaitAssertion(() =>
        {
            Research(Induction);
            Assert.That(_data.Modifier(AiModifier.ChargeAcceleration), Is.EqualTo(0.25f));
            Research(Compression);
            var first = apcFirst ? ChargeApc : ChargeBorg;
            var second = apcFirst ? ChargeBorg : ChargeApc;
            Research(first);
            Assert.That(_projects.CanUseAbility(SPlayer, second), Is.False);
            Assert.That(_projects.TryConsumeCharge(SPlayer, first), Is.True);
            Assert.That(_projects.TryConsumeCharge(SPlayer, first), Is.False);
            Command(first, Allocate, 86);
            Command(Compression, Start);
            Assert.That(Project(Compression).Running, Is.False);
            Command(first, Allocate, 85);
            Command(Compression, Start);
            Assert.That(_data.UsedCpuPercent, Is.EqualTo(100));
            Command(Compression, Stop);
            Command(first, Allocate, 20);
            Command(second, Allocate, 80);
            _projects.Update(3126);
            Assert.That(Project(second).Researched, Is.True);
            Assert.That(Project(ChargeBorg).Allocation, Is.EqualTo(20));
            Assert.That(Project(ChargeBorg).Progress, Is.EqualTo(781.5f).Within(0.01f));
            Command(ChargeApc, Allocate, 80);
            Assert.That(Project(ChargeApc).Allocation, Is.Zero);
            Assert.That(_projects.CanUseAbility(SPlayer, second), Is.False);
            _projects.Update(4400);
            Assert.That(_data.UsedCpuPercent, Is.Zero);
            Assert.That(_projects.TryConsumeCharge(SPlayer, second), Is.True);
            Assert.That(_projects.TryConsumeCharge(SPlayer, first), Is.False);
            Research(Shock);
            Assert.That(_projects.TryConsumeCharge(SPlayer, Shock), Is.True);
            Assert.That(_projects.TryConsumeCharge(SPlayer, Shock), Is.True);
            Assert.That(_projects.TryConsumeCharge(SPlayer, Shock), Is.False);
            Command(Shock, Allocate, 100);
            _projects.Update(2000);
            Assert.That(Project(Shock).Charges, Is.EqualTo(1));
            Assert.That(Project(Shock).Progress, Is.EqualTo(500));
            _projects.Update(1200);
            Assert.That(Project(Shock).Charges, Is.EqualTo(2));
            Assert.That(Project(Shock).Progress, Is.Zero);
            Assert.That(_data.UsedCpuPercent, Is.Zero);
        });

        await RunUntilSynced();
        var panel = GetWindow<AiProjectsWindow>().Panel;
        await Client.WaitPost(() => panel.Branches.CurrentTab = (int) AiProjectBranch.General);
        await ClickControl(panel.Completed);
        await ClickControl(panel.Tree[ChargeApc]);
        Assert.That(panel.AllocationRow.Visible, Is.False);
        Assert.That(panel.ProgramRow.Visible, Is.False);
        await ClickControl(panel.Tree[ChargeBorg]);
        Assert.That(panel.AllocationRow.Visible, Is.True);
        Assert.That(panel.Progress.MaxValue, Is.EqualTo(_data.Catalog[ChargeBorg].Recharge));
        await ClickControl(panel.Quarter);
        await ClickControl(panel.ApplyAllocation);
        await RunSeconds(1.25f);
        await RunUntilSynced();
        await Server.WaitAssertion(() =>
        {
            Assert.That(Project(ChargeApc).Allocation, Is.Zero);
            Assert.That(Project(ChargeBorg).Allocation, Is.EqualTo(25));
        });
        await ClickControl(panel.Active);
        Assert.That(panel.Tree.Selected, Is.EqualTo(ChargeBorg));
        Assert.That(panel.Progress.Value, Is.Positive);
        await ClickControl(panel.Pause);
        await RunUntilSynced();
        Assert.That(panel.Empty.Visible, Is.True);
        Assert.That(panel.Details.Visible, Is.False);
        await CloseBui(Key);
    }

    [Test]
    public async Task SharedStationProjectsAccountForEachCpuOnce()
    {
        await Connect();
        await Server.WaitAssertion(() =>
        {
            var station = SEntMan.Spawn("ADTAiTestStation", MapData.MapCoords);
            SEntMan.System<StationSystem>().AddGridToStation(station, MapData.Grid);
            var maps = SEntMan.System<SharedMapSystem>();
            var separateGrid = maps.CreateGridEntity(MapData.MapId);
            maps.SetTile(separateGrid, new Vector2i(20, 0), MapData.Tile.Tile);
            SEntMan.System<StationSystem>().AddGridToStation(station, separateGrid);
            var remote = SEntMan.SpawnAttachedTo("ADTStationAiServerFilled", new EntityCoordinates(separateGrid.Owner, 20.5f, 0.5f));
            var remoteServer = SComp<StationAiServerComponent>(remote);
            remoteServer.Cpu = 12;
            remoteServer.Ram = 24;
            var bank = SComp<StationBankAccountComponent>(station);
            var database = SComp<ResearchServerComponent>(Machine("ResearchAndDevelopmentServer", 3));
            var other = SEntMan.SpawnAttachedTo("StationAiBrain", MapData.GridCoords);
            var otherCore = Machine("PlayerStationAiEmpty", 4);
            var server = SComp<StationAiServerComponent>(Machine("ADTStationAiServer", 2));
            server.Cpu = 6;
            server.Ram = 15;
            server.TemperatureC = 34f;
            server.Watts = 125f;
            remoteServer.TemperatureC = 59f;
            remoteServer.Watts = 400f;
            _projects.Update(1);
            Assert.That(_data.Cpu, Is.EqualTo(19));
            Assert.That(_data.Ram, Is.EqualTo(40));
            Insert(other, otherCore);
            var otherData = SComp<StationAiProjectsComponent>(other);
            _projects.Update(1);
            Assert.That(_data.Cpu, Is.EqualTo(20));
            Assert.That(otherData.Cpu, Is.EqualTo(20));
            Assert.That(_data.Load, Is.EqualTo(525f));
            Assert.That(otherData.Load, Is.EqualTo(_data.Load));
            Assert.That(_data.PeakTemperature, Is.EqualTo(59f));
            Assert.That(otherData.PeakTemperature, Is.EqualTo(_data.PeakTemperature));
            Assert.That(_data.Ram, Is.EqualTo(41));
            Assert.That(otherData.Ram, Is.EqualTo(41));
            Assert.That(_data.PhysicalRam + otherData.PhysicalRam, Is.EqualTo(41));
            Research(Mining);
            Research(ResearchBoost);
            Research(Cooling);
            otherData.Projects[Cooling].Researched = true;
            otherData.RebuildModifiers();
            Command(ResearchBoost, Start);
            Command(Mining, Start);
            Assert.That(Project(ResearchBoost).Running, Is.True);
            Assert.That(Project(Mining).Running, Is.True);
            AllocateCpu(50, 50);
            Assert.That(_data.UsedCpuPercent, Is.EqualTo(100));
            Assert.That(otherData.UsedCpuPercent, Is.EqualTo(100));
            var money = bank.Accounts[bank.PrimaryAccount];
            var points = database.Points;
            _projects.Update(200);
            Assert.That(database.Points - points, Is.EqualTo(125));
            Assert.That(bank.Accounts[bank.PrimaryAccount] - money, Is.EqualTo(62));
            Assert.That(server.Upgrades.Cooling, Is.EqualTo(10));
            Assert.That(remoteServer.Upgrades.Cooling, Is.EqualTo(10));
            Assert.That(otherData.Projects[Mining].Researched, Is.True);
            Assert.That(otherData.SciencePercent, Is.EqualTo(50));
            Assert.That(otherData.CargoPercent, Is.EqualTo(50));
            AllocateCpu(0, 0);
            Command(Induction, Allocate, 100);
            points = database.Points;
            _projects.Update(40);
            Assert.That(Project(Induction).Progress, Is.EqualTo(800));
            Assert.That(database.Points, Is.EqualTo(points));
            Assert.That(bank.Accounts[bank.PrimaryAccount] - money, Is.EqualTo(62));
            Insert(other, SEntMan.SpawnAttachedTo("Intellicard", MapData.GridCoords));
            _projects.Update(1);
            Assert.That(_data.Cpu, Is.EqualTo(19));
            Assert.That(_data.Ram, Is.EqualTo(40));
            Assert.That(otherData.Cpu, Is.Zero);
            Assert.That(otherData.PhysicalRam, Is.Zero);
        });
    }

    [Test]
    public async Task NetworkDiagnosticsAndResearchRateReflectInstalledUpgrades()
    {
        await Connect();
        await Server.WaitAssertion(() =>
        {
            var server = SComp<StationAiServerComponent>(Machine("ADTStationAiServer", 2));
            server.TemperatureC = 38;
            server.Watts = 125;
            server.Fault = "adt-ai-server-vacuum";
            _projects.Update(1);
            Assert.That(_data.LastResources, Is.Not.Null);
            Assert.That(_data.LastResources.Value.Cabinets, Is.Null);
            Assert.That(_data.LastResources.Value.Faults, Is.Null);
            Assert.That(_data.LastResources.Value.PeakTemperature, Is.Null);
            Assert.That(_data.LastResources.Value.Load, Is.Null);

            Research(ProjectWithModifier(AiModifier.GridInventory));
            var report = _data.LastResources.Value;
            Assert.That(report.Cabinets, Is.EqualTo(1));
            Assert.That(report.Faults, Is.EqualTo(1));
            Assert.That(report.PeakTemperature, Is.EqualTo(38));
            Assert.That(report.Load, Is.EqualTo(125));

            Command(MedicalHud, Allocate, 100);
            _projects.Update(10);
            Assert.That(Project(MedicalHud).Progress, Is.EqualTo(10));
            Command(MedicalHud, Allocate, 0);
            Research(ProjectWithModifier(AiModifier.ProjectAcceleration));
            Command(MedicalHud, Allocate, 100);
            Assert.That(_data.LastViews[MedicalHud].WorkRate, Is.EqualTo(1.2f));
            _projects.Update(10);
            Assert.That(Project(MedicalHud).Progress, Is.EqualTo(22).Within(0.001f));
        });
    }

    [Test]
    public async Task SchedulerRedistributesOnlyCompletedWorkOnTheNextTick()
    {
        await Connect();
        await Server.WaitAssertion(() =>
        {
            var scheduler = ProjectWithModifier(AiModifier.CpuScheduler);
            Research(ProjectWithModifier(AiModifier.GridInventory));
            Research(scheduler);
            Command(scheduler, Start);
            Assert.That(Project(scheduler).Running, Is.True);

            Command(CameraSpeed, Allocate, 50);
            Command(MedicalHud, Allocate, 30);
            Command(Firewall, Allocate, 20);
            _projects.Update(500);
            Assert.That(Project(CameraSpeed).Researched, Is.True);
            Assert.That(Project(MedicalHud).Allocation, Is.EqualTo(80));
            Assert.That(Project(MedicalHud).Progress, Is.EqualTo(150).Within(0.001f));
            Assert.That(Project(Firewall).Allocation, Is.EqualTo(20));
            Assert.That(Project(Firewall).Progress, Is.EqualTo(100).Within(0.001f));
            Assert.That(_data.UsedCpuPercent, Is.EqualTo(100));

            Command(Firewall, Allocate, 0);
            _projects.Update(10);
            Assert.That(Project(MedicalHud).Progress, Is.EqualTo(158).Within(0.001f));
            Assert.That(Project(Firewall).Progress, Is.EqualTo(100).Within(0.001f));
            Assert.That(_data.UsedCpuPercent, Is.EqualTo(80));

            Command(scheduler, Stop);
            Command(Firewall, Allocate, 20);
            _projects.Update(1100);
            Assert.That(Project(MedicalHud).Researched, Is.True);
            Assert.That(Project(Firewall).Allocation, Is.EqualTo(20));
            Assert.That(_data.UsedCpuPercent, Is.EqualTo(20));
        });
    }

    [Test]
    public async Task EveryProjectCanBeResearchedAndEveryModifierCanBeApplied()
    {
        await Connect();
        await Server.WaitAssertion(() =>
        {
            var catalog = _data.Catalog;
            var modifiers = catalog.Values.SelectMany(d => d.Modifiers.Keys);
            Assert.That(modifiers, Is.EquivalentTo(Enum.GetValues<AiModifier>().Except([AiModifier.None])));
            Assert.That(catalog.Values.Select(d => d.Name), Is.Unique);
            Assert.That(catalog.Values.Select(d => d.Branch).Distinct(), Is.EquivalentTo(Enum.GetValues<AiProjectBranch>()));
            foreach (var project in catalog.Values.Where(d => !d.Toggle && d.Action == null))
                Assert.That(project.Modifiers, Is.Not.Empty, project.ID);
            var server = SComp<StationAiServerComponent>(Machine("ADTStationAiServer", 2));
            server.Cpu = 49;
            server.Ram = 64;
            _projects.Update(1);
            foreach (var def in catalog.Values)
            {
                if (def.Requires != null)
                {
                    Command(def.Number, Allocate, 1);
                    Assert.That(Project(def.Number).Allocation, Is.Zero, def.ID);
                }
            }
            var pending = catalog.Values.ToList();
            while (pending.Count > 0)
            {
                var next = pending.First(d => d.Requires is not { } parent || Project(SProtoMan.Index(parent).Number).Researched);
                Research(next.Number);
                pending.Remove(next);
                if (next.Toggle)
                {
                    foreach (var modifier in next.Modifiers.Keys)
                        Assert.That(_data.Modifier(modifier), Is.Zero, next.ID);
                    Command(next.Number, Start);
                    Command(next.Number, Start);
                    Assert.That(Project(next.Number).Running, Is.True, next.ID);
                    Assert.That(_data.UsedRam, Is.EqualTo(next.Ram), next.ID);
                }
                var view = _data.LastViews[next.Number];
                Assert.That(view.Researched, Is.True, next.ID);
                Assert.That(view.Running, Is.EqualTo(next.Toggle), next.ID);
                if (next.Action is { } action)
                {
                    var granted = SComp<StationAiProgramActionsComponent>(SPlayer).Granted[next.Number];
                    Assert.That(SComp<MetaDataComponent>(granted).EntityPrototype?.ID, Is.EqualTo(action.Id), next.ID);
                }
                if (next.Recharge > 0)
                    Assert.That(view.Charges, Is.EqualTo(view.MaxCharges), next.ID);
                foreach (var (modifier, value) in next.Modifiers)
                    Assert.That(_data.Modifier(modifier), Is.EqualTo(value), $"{next.ID} / {modifier}");
                if (next.Toggle)
                {
                    Command(next.Number, Stop);
                    Assert.That(Project(next.Number).Running, Is.False, next.ID);
                    Assert.That(_data.LastViews[next.Number].Running, Is.False, next.ID);
                    if (next.Action != null)
                        Assert.That(SComp<StationAiProgramActionsComponent>(SPlayer).Granted, Does.Not.ContainKey(next.Number), next.ID);
                    Assert.That(_data.UsedRam, Is.Zero, next.ID);
                    foreach (var modifier in next.Modifiers.Keys)
                        Assert.That(_data.Modifier(modifier), Is.Zero, next.ID);
                }
            }
            Assert.That(_data.Projects.Values.All(state => state.Researched), Is.True);
            Assert.That(_data.UsedCpuPercent, Is.Zero);
            Assert.That(_data.UsedRam, Is.Zero);
            Command(Compression, Start);
            Assert.That(_data.UsedCpuPercent, Is.EqualTo(10));
            Assert.That(_data.Ram, Is.EqualTo(69));
            Assert.That(server.Upgrades.Reserve, Is.EqualTo(15));
            Assert.That(server.Upgrades.Efficiency, Is.EqualTo(0.15f));
            Assert.That(_data.Capacity(ChargeApc), Is.EqualTo(2));
            Assert.That(_data.Capacity(UnlockBorg), Is.EqualTo(2));
            Assert.That(_data.Capacity(ResetBorg), Is.EqualTo(2));
            var autoCharge = ProjectWithModifier(AiModifier.AutoRecharge);
            Command(autoCharge, Start);
            Assert.That(_projects.TryConsumeCharge(SPlayer, ChargeApc), Is.True);
            Assert.That(Project(ChargeBorg).Allocation, Is.EqualTo(20));
            _projects.Update(1);
            Assert.That(Project(ChargeBorg).Progress, Is.EqualTo(12.5f).Within(0.01f));
            Insert(SPlayer, SEntMan.SpawnAttachedTo("Intellicard", MapData.GridCoords));
            _projects.Update(1);
            Assert.That(server.Upgrades.Reserve, Is.Zero);
            Assert.That(_data.Modifier(AiModifier.ChargeAcceleration), Is.Zero);
            Insert(SPlayer, _core);
            _projects.Update(1);
            Assert.That(_data.Modifier(AiModifier.ChargeAcceleration), Is.EqualTo(0.25f));
            Assert.That(_data.Modifier(AiModifier.AutoRecharge), Is.EqualTo(_data.Catalog[autoCharge].Modifiers[AiModifier.AutoRecharge]));
        });
    }
}
