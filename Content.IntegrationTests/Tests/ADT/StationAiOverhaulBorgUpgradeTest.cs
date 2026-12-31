using System;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server.ADT.Silicons.Borgs.Components;
using Content.Server.ADT.Silicons.StationAiOverhaul;
using Content.Server.Power.Components;
using Content.Server.Silicons.Borgs;
using Content.Shared.ADT.Silicons;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Doors.Components;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Damage.Components;
using Content.Shared.HealthExaminable;
using Content.Shared.Verbs;
using Content.Shared.Movement.Components;
using Content.Shared.Power.Components;
using Content.Shared.Power.EntitySystems;
using Content.Shared.PowerCell.Components;
using Content.Shared.Prying.Systems;
using Content.Shared.Repairable;
using Content.Shared.Silicons.Borgs;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Tools.Components;
using Content.Shared.Tools.Systems;
using Content.Shared.Wires;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests.ADT;

public sealed class StationAiOverhaulBorgUpgradeTest : GameTest
{
    private EntityCoordinates At(int x) => new(Pair.TestMap!.Grid.Owner, x + 0.5f, 0.5f);

    private StationAiProjectsComponent AddAi(int x)
    {
        var core = SSpawnAtPosition("PlayerStationAiEmpty", At(x));
        var brain = SSpawnAtPosition("StationAiBrain", At(x));
        var receiver = SComp<ApcPowerReceiverComponent>(core);
        receiver.NeedsPower = false;
        receiver.Powered = true;
        var containers = SEntMan.System<SharedContainerSystem>();
        Assert.That(containers.Insert(brain, containers.GetContainer(core, StationAiCoreComponent.Container)), Is.True);
        var data = SComp<StationAiProjectsComponent>(brain);
        data.ConnectedGrid = Pair.TestMap!.Grid.Owner;
        data.PhysicalRam = 20;
        return data;
    }

    private StationAiProjectsComponent AddAiWithBorgPrograms(int x)
    {
        var data = AddAi(x);
        foreach (var def in data.Catalog.Values.Where(d => d.Branch == AiProjectBranch.Borg))
        {
            data.Projects[def.Number].Researched = true;
            data.Projects[def.Number].Running = def.Toggle;
        }
        data.RebuildModifiers();
        return data;
    }

    private (EntityUid Borg, EntityUid Cell) AddBorg()
    {
        var map = Pair.TestMap!;
        var maps = SEntMan.System<SharedMapSystem>();
        maps.SetTile(map.Grid, new Vector2i(1, 0), map.Tile.Tile);
        maps.SetTile(map.Grid, new Vector2i(2, 0), map.Tile.Tile);
        var containers = SEntMan.System<SharedContainerSystem>();
        var borg = SSpawnAtPosition("BorgChassisGeneric", At(1));
        var cell = SSpawnAtPosition("PowerCellHigh", At(1));
        var chassis = SEntity<BorgChassisComponent>(borg);
        Assert.That(containers.Insert(cell, containers.GetContainer(borg, "cell_slot")), Is.True);
        Assert.That(containers.Insert(SSpawnAtPosition("PositronicBrain", At(1)), chassis.Comp.BrainContainer), Is.True);
        SEntMan.System<SharedBorgSystem>().SetActive(chassis, true);
        return (borg, cell);
    }

    [Test]
    public async Task DoorClicksRequireActiveBorgAndMatchingDoorComponent()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var (borg, _) = AddBorg();
            var door = SSpawnAtPosition("Airlock", At(2));
            var receiver = SComp<ApcPowerReceiverComponent>(door);
            receiver.NeedsPower = false;
            receiver.Powered = true;
            var ai = SEntMan.System<SharedStationAiSystem>();
            var bolts = SComp<DoorBoltComponent>(door);
            Assert.That(ai.TryDoorClick(borg, door, DoorClickAction.Bolt), Is.True);
            Assert.That(bolts.BoltsDown, Is.True);
            SEntMan.RemoveComponent<DoorBoltComponent>(door);
            Assert.That(ai.TryDoorClick(borg, door, DoorClickAction.Bolt), Is.False);
            SEntMan.System<SharedBorgSystem>().SetActive(SEntity<BorgChassisComponent>(borg), false);
            Assert.That(ai.TryDoorClick(borg, door, DoorClickAction.EmergencyAccess), Is.False);
        });
    }

    [Test]
    public async Task RemoteDoorUiRequiresAnIntactLinkAndExcludesWires()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var (borg, _) = AddBorg();
            var map = Pair.TestMap!;
            var maps = SEntMan.System<SharedMapSystem>();
            for (var x = 3; x <= 5; x++)
                maps.SetTile(map.Grid, new Vector2i(x, 0), map.Tile.Tile);
            var door = SSpawnAtPosition("Airlock", At(5));
            var power = SComp<ApcPowerReceiverComponent>(door);
            power.NeedsPower = false;
            power.Powered = true;

            bool Allowed(Enum key)
            {
                var attempt = new BoundUserInterfaceMessageAttempt(borg, door, key, new OpenBoundInterfaceMessage());
                SEntMan.EventBus.RaiseLocalEvent(door, ref attempt);
                return !attempt.Cancelled;
            }

            Assert.That(Allowed(AiUi.Key), Is.True);
            Assert.That(Allowed(WiresUiKey.Key), Is.False);
            SEntMan.System<SharedStationAiSystem>().SetWhitelistEnabled(SEntity<StationAiWhitelistComponent>(door), false);
            Assert.That(Allowed(AiUi.Key), Is.False);
        });
    }

    [Test]
    public async Task MaintenanceGrantsAllTechnicalScansWithoutRunningAProgram()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var (borg, cell) = AddBorg();
            var data = AddAi(0);
            data.Projects[AiProjectId.BorgMaintenance].Researched = true;
            data.RebuildModifiers();
            SEntMan.System<StationAiEffectsSystem>().RefreshBorgPrograms();

            Assert.That(data.UsedRam, Is.Zero);
            Assert.That(SComp<StationAiBorgProgramsComponent>(borg).Modifiers.Keys, Is.EquivalentTo(new[]
            {
                AiModifier.BorgDamageScan,
                AiModifier.BorgCellScan,
                AiModifier.BorgPowerScan,
                AiModifier.BorgDoorScan,
            }));
            var examine = SEntMan.System<ExamineSystemShared>();
            var effects = SEntMan.System<StationAiEffectsSystem>();
            var damage = Loc.GetString("adt-ai-hud-damage", ("value", 0));
            Assert.That(examine.GetExamineText(borg, borg).ToString(), Does.Not.Contain(damage));
            var battery = SComp<BatteryComponent>(cell);
            SEntMan.System<SharedBatterySystem>().SetCharge(cell, 450);
            var charge = Loc.GetString("adt-ai-borg-charge", ("current", 450),
                ("max", Math.Round(battery.MaxCharge)), ("rate", Math.Round(battery.ChargeRate, 2)));
            Assert.That(effects.Diagnostics(borg, borg)?.ToString(), Does.Contain(damage).And.Contain(charge));
            var human = SSpawnAtPosition("MobHuman", At(2));
            var health = SEntMan.System<HealthExaminableSystem>().CreateMarkup(human,
                SComp<HealthExaminableComponent>(human), SComp<DamageableComponent>(human), borg);
            Assert.That(health.ToString(), Does.Contain(damage));
            var door = SSpawnAtPosition("Airlock", At(2));
            var load = Loc.GetString("adt-ai-borg-load", ("load", SComp<ApcPowerReceiverComponent>(door).Load));
            var verbs = SEntMan.System<SharedVerbSystem>().GetLocalVerbs(door, borg, typeof(ExamineVerb));
            Assert.That(verbs.Count(v => v.Text == Loc.GetString("adt-ai-project-medical")), Is.EqualTo(1));
            Assert.That(effects.Diagnostics(borg, door)?.ToString(), Does.Contain(load)
                .And.Contain(Loc.GetString("adt-ai-borg-unbolted")).And.Contain(Loc.GetString("adt-ai-borg-unwelded")));
            Assert.That(examine.GetExamineText(door, borg).ToString(), Does.Not.Contain(load));
        });
    }

    [Test]
    public async Task ExtraModuleSurvivesATypeChangeWithTheSameCapacity()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var (borg, _) = AddBorg();
            var data = AddAi(0);
            var extra = data.Projects[AiProjectId.BorgExtraModule];
            extra.Researched = true;
            extra.Running = true;
            data.RebuildModifiers();
            var effects = SEntMan.System<StationAiEffectsSystem>();
            effects.RefreshBorgPrograms();
            var types = SEntMan.System<BorgSwitchableTypeSystem>();
            var chassis = SComp<BorgChassisComponent>(borg);
            var switchable = SComp<BorgSwitchableTypeComponent>(borg);
            void Select(string prototype)
            {
                Assert.That(types.TryResetBorgType((borg, switchable)), Is.True);
                SEntMan.EventBus.RaiseLocalEvent(borg, new BorgSelectTypeMessage(prototype)
                {
                    Actor = borg,
                    UiKey = BorgSwitchableTypeUiKey.SelectBorgType,
                });
                Assert.That(switchable.SelectedBorgType?.Id, Is.EqualTo(prototype));
            }

            Select("engineering");
            var engineeringCapacity = chassis.MaxModules;
            var generic = SProtoMan.Index<BorgTypePrototype>("generic");
            var genericCapacity = generic.ExtraModuleCount + generic.DefaultModules.Length;
            Assert.That(engineeringCapacity, Is.EqualTo(genericCapacity));
            Select("generic");
            Assert.That(chassis.MaxModules, Is.EqualTo(genericCapacity + (int) data.Modifier(AiModifier.BorgExtraModule)));
            effects.RefreshBorgPrograms();
            Assert.That(chassis.MaxModules, Is.EqualTo(genericCapacity + (int) data.Modifier(AiModifier.BorgExtraModule)));
        });
    }

    [Test]
    public async Task PowerProgramsDoNotStackAndStopWhenDisconnected()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var (borg, cell) = AddBorg();
            var first = AddAiWithBorgPrograms(0);
            var second = AddAiWithBorgPrograms(2);
            var effects = SEntMan.System<StationAiEffectsSystem>();
            var movement = SComp<MovementSpeedModifierComponent>(borg);
            var battery = SComp<BatteryComponent>(cell);
            var draw = SComp<PowerCellDrawComponent>(borg).DrawRate;
            var cells = SEntMan.System<SharedBatterySystem>();
            cells.SetCharge(cell, battery.MaxCharge * 0.1f);
            effects.RefreshBorgPrograms();
            effects.RefreshBorgPrograms();
            var programs = SComp<StationAiBorgProgramsComponent>(borg);
            Assert.That(programs.Modifiers, Is.EquivalentTo(first.Modifiers));
            Assert.That(battery.ChargeRate, Is.EqualTo(-draw * 0.45f + 0.1f - 5f).Within(0.001f));

            first.ConnectedGrid = null;
            cells.SetCharge(cell, battery.MaxCharge);
            effects.RefreshBorgPrograms();
            Assert.That(battery.ChargeRate, Is.EqualTo(-draw * 0.75f + 0.1f - 5f).Within(0.001f));
            var borgs = SEntMan.System<SharedBorgSystem>();
            var chassis = SEntity<BorgChassisComponent>(borg);
            borgs.SetActive(chassis, false);
            Assert.That(movement.WalkSpeedModifier, Is.EqualTo(1.15f).Within(0.001f));
            borgs.SetActive(chassis, true);
            Assert.That(movement.WalkSpeedModifier, Is.EqualTo(1f).Within(0.001f));

            second.ConnectedGrid = null;
            effects.RefreshBorgPrograms();
            Assert.That(SEntMan.HasComponent<StationAiBorgProgramsComponent>(borg), Is.False);
            Assert.That(battery.ChargeRate, Is.EqualTo(-draw).Within(0.001f));
        });
    }

    [Test]
    public async Task ToolControlRequiresOnlyMaintenanceAndSpeedsUpOnlyToolUse()
    {
        await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var (borg, _) = AddBorg();
            var data = AddAi(0);
            var tools = data.Catalog.Values.Single(d => d.Modifiers.ContainsKey(AiModifier.BorgToolSpeed));
            Assert.That(tools.Requires?.Id, Is.EqualTo(data.Catalog[AiProjectId.BorgMaintenance].ID));
            data.Projects[AiProjectId.BorgMaintenance].Researched = true;
            data.Projects[tools.Number].Researched = true;
            data.Projects[tools.Number].Running = true;
            data.RebuildModifiers();
            var effects = SEntMan.System<StationAiEffectsSystem>();
            effects.RefreshBorgPrograms();

            double Delay(DoAfterEvent action)
            {
                var doAfters = SEntMan.System<SharedDoAfterSystem>();
                var args = new DoAfterArgs(SEntMan, borg, 1f, action, borg);
                Assert.That(doAfters.TryStartDoAfter(args, out var id), Is.True);
                doAfters.Cancel(id);
                return args.Delay.TotalSeconds;
            }

            Assert.That(Delay(new DoorPryDoAfterEvent()), Is.EqualTo(1f));
            Assert.That(Delay(new SimpleToolDoAfterEvent()), Is.EqualTo(0.85f).Within(0.001f));
            Assert.That(Delay(new SharedToolSystem.ToolDoAfterEvent(1, new RepairDoAfterEvent(), null)),
                Is.EqualTo(0.85f).Within(0.001f));
            Assert.That(effects.Diagnostics(borg, borg), Is.Not.Null);

            SComp<ADTBorgAiLinkComponent>(borg).AiLinkEnabled = false;
            effects.RefreshBorgPrograms();
            Assert.That(Delay(new SharedToolSystem.ToolDoAfterEvent(1, new RepairDoAfterEvent(), null)), Is.EqualTo(1f));
            Assert.That(effects.Diagnostics(borg, borg), Is.Null);
        });
    }
}
