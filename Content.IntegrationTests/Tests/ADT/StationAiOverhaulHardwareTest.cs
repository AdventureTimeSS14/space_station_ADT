using System;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Tests.Atmos;
using Content.IntegrationTests.Tests.Interaction;
using Content.Server.ADT.Silicons.StationAiOverhaul;
using Content.Server.Power.Components;
using Content.Server.Research.Systems;
using Content.Server.Temperature.Systems;
using Content.Shared.ADT.Construction;
using Content.Shared.ADT.Construction.Events;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Atmos;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Emp;
using Content.Shared.Examine;
using Content.Shared.Power;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Storage;
using Content.Shared.Temperature.Components;
using Content.Shared.Tests;
using Content.Shared.Wires;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests.ADT;

[TestFixture]
public sealed class StationAiOverhaulHardwareTest : GameTest
{
    [Test]
    public async Task CoresNeverSpawnCabinets()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var maps = SEntMan.System<SharedMapSystem>();
            maps.SetTile(map.Grid, new Vector2i(1, 0), map.Tile.Tile);
            SSpawnAtPosition("PlayerStationAiEmpty", map.GridCoords);
            Assert.That(SEntMan.AllEntities<StationAiServerComponent>(), Is.Empty);
            SSpawnAtPosition("PlayerStationAi", map.GridCoords);
            Assert.That(SEntMan.AllEntities<StationAiServerComponent>(), Is.Empty);
        });
    }

    [Test]
    public async Task PopulatedCabinetSupportsBothRacks()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var cabinet = SEntity<StationAiServerComponent>(SSpawnAtPosition("ADTStationAiServerFilled", map.GridCoords));
            Assert.That(SComp<TransformComponent>(cabinet).Anchored);
            var items = SEntMan.System<ItemSlotsSystem>();
            var rack = items.GetItemOrNull(cabinet.Owner, "AiRack1");
            Assert.That(rack, Is.Not.Null);
            Assert.That(items.GetItemOrNull(cabinet.Owner, "AiRack2"), Is.Null);
            Assert.That(items.GetItemOrNull(rack!.Value, "CpuSlot1"), Is.Not.Null);
            Assert.That(items.GetItemOrNull(rack.Value, "RamSlot1"), Is.Not.Null);
            Assert.That(SComp<ItemSlotsComponent>(rack.Value).Slots.Count, Is.EqualTo(8));
            Assert.That(SComp<ItemSlotsComponent>(cabinet).Slots.Count, Is.EqualTo(2));
            Assert.That(cabinet.Comp.Watts, Is.EqualTo(100));
            var second = SSpawnAtPosition("ADTStationAiRackFilled", map.GridCoords);
            Assert.That(items.TryInsert(cabinet.Owner, "AiRack2", second, null), Is.True);
            Assert.That(cabinet.Comp.Watts, Is.EqualTo(200));
            items.EjectFromAllSlots(SEntity<ItemSlotsComponent>(cabinet.Owner));
            Assert.That(cabinet.Comp.Watts, Is.Zero);
            Assert.That(items.GetItemOrNull(second, "CpuSlot1"), Is.Not.Null);
            Assert.That(items.GetItemOrNull(second, "RamSlot1"), Is.Not.Null);
        });
    }

    [Test]
    public async Task ServerAndBenchApplyTheirOwnUpgradeSettings()
    {
        var map = await Pair.CreateTestMap();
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
            Assert.That(server.Watts, Is.EqualTo(50f));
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
    public async Task ExamineShowsNumericTemperatureThresholdAndSpeed()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var cabinet = SSpawnAtPosition("ADTStationAiServerFilled", map.GridCoords);
            var examiner = SSpawnAtPosition("MobHuman", map.GridCoords);
            var server = SComp<StationAiServerComponent>(cabinet);
            var temp = SComp<TemperatureComponent>(cabinet);
            SEntMan.System<TemperatureSystem>().ChangeHeat(cabinet, (Atmospherics.T0C + 42.36f - temp.Temperature) * temp.HeatCapacity);
            server.SpeedFactor = 0.726f;
            var examine = SEntMan.System<ExamineSystemShared>();
            var text = examine.GetExamineText(cabinet, examiner).ToString();
            Assert.That(text, Does.Not.Contain("adt-ai-server-thermal"));
            Assert.That(text, Does.Match(@"42[.,]4\s*°C"));
            Assert.That(text, Does.Contain("40 °C"));
            Assert.That(text, Does.Match(@"73\s*%"));
            server.Upgrades.Cooling = 10;
            Assert.That(examine.GetExamineText(cabinet, examiner).ToString(), Does.Contain("50 °C"));
        });
    }

    [Test]
    public async Task LosingResearchAllowsRemovalButPreventsReinsertion()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var database = SSpawnAtPosition("ResearchAndDevelopmentServer", map.GridCoords);
            var rack = SSpawnAtPosition("ADTStationAiRack", map.GridCoords);
            var cpu = SSpawnAtPosition("ADTStationAiCpu", map.GridCoords);
            var slots = SEntMan.System<ItemSlotsSystem>();
            var wires = SEntMan.System<SharedWiresSystem>();
            SEntMan.System<ResearchSystem>().AddTechnology(database, "ADTStationAiCpuSlot2");
            Assert.That(wires.TogglePanel(rack, SComp<WiresPanelComponent>(rack), true));
            Assert.That(slots.TryInsert(rack, "CpuSlot2", cpu, null));
            SEntMan.DeleteEntity(database);
            Assert.That(slots.TryEject(rack, "CpuSlot2", null, out var part));
            Assert.That(part, Is.EqualTo(cpu));
            Assert.That(slots.TryInsert(rack, "CpuSlot2", cpu, null), Is.False);
        });
    }

    [Test]
    public async Task SlotsRequireResearchAndRetainIndividualParts()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            EntityUid SpawnHere(string id) => SSpawnAtPosition(id, map.GridCoords);
            var items = SEntMan.System<ItemSlotsSystem>();
            var research = SEntMan.System<ResearchSystem>();
            var wires = SEntMan.System<SharedWiresSystem>();
            var database = SpawnHere("ResearchAndDevelopmentServer");
            var cabinet = SpawnHere("ADTStationAiServer");
            var rack = SpawnHere("ADTStationAiRack");
            var second = SpawnHere("ADTStationAiRack");
            var chip = SpawnHere("ADTStationAiCpu");
            var memory = SpawnHere("ADTStationAiRam");
            void Panel(EntityUid uid, bool open) => Assert.That(wires.TogglePanel(uid, SComp<WiresPanelComponent>(uid), open));

            Assert.That(items.TryInsert(cabinet, "AiRack1", rack, null), Is.False, "Empty");
            Assert.That(items.TryInsert(rack, "CpuSlot1", chip, null), Is.False, "Closed");
            Panel(rack, true);
            Assert.That(items.TryInsert(rack, "RamSlot1", chip, null), Is.False);
            Assert.That(items.TryInsert(rack, "CpuSlot1", memory, null), Is.False);
            Assert.That(items.TryInsert(rack, "CpuSlot1", chip, null));
            Assert.That(items.TryInsert(cabinet, "AiRack1", rack, null), Is.False, "Open");
            Panel(rack, false);
            Assert.That(items.TryEject(rack, "CpuSlot1", null, out _), Is.False);
            Assert.That(items.TryInsert(cabinet, "AiRack1", rack, null), Is.True, "CPU only");
            Panel(second, true);
            Assert.That(items.TryInsert(second, "RamSlot1", memory, null));
            Panel(second, false);
            Assert.That(items.TryInsert(cabinet, "AiRack2", second, null), Is.True, "RAM only");
            Assert.That(SComp<StationAiServerComponent>(cabinet).Watts, Is.EqualTo(100));
            Assert.That(items.TryInsert(cabinet, "AiRack2", SpawnHere("ADTStationAiRackFilled"), null), Is.False);
            Assert.That(wires.TogglePanel(rack, SComp<WiresPanelComponent>(rack), true), Is.False);
            items.EjectFromAllSlots(SEntity<ItemSlotsComponent>(cabinet));
            Assert.That(SComp<StationAiServerComponent>(cabinet).Watts, Is.Zero);
            Assert.That(items.GetItemOrNull(rack, "CpuSlot1"), Is.EqualTo(chip));
            Assert.That(items.GetItemOrNull(second, "RamSlot1"), Is.EqualTo(memory));
            Panel(rack, true);
            Panel(second, true);
            Assert.That(items.TryEject(second, "RamSlot1", null, out var original));
            Assert.That(original, Is.EqualTo(memory));
            Assert.That(items.TryInsert(rack, "RamSlot1", memory, null));
            var cpuModels = new[] { "Advanced", "Experimental", "Bluespace" };
            var ramModels = new[] { "Advanced", "Super", "Bluespace" };
            for (var i = 2; i <= 4; ++i)
            {
                var cpu = SpawnHere("ADTStationAiCpu" + cpuModels[i - 2]);
                var ram = SpawnHere("ADTStationAiRam" + ramModels[i - 2]);
                Assert.That(items.TryInsert(rack, $"CpuSlot{i}", cpu, null), Is.False);
                research.AddTechnology(database, $"ADTStationAiCpuSlot{i}");
                Assert.That(items.TryInsert(rack, $"CpuSlot{i}", cpu, null), Is.True, $"CPU {i}");
                Assert.That(items.TryInsert(rack, $"RamSlot{i}", ram, null), Is.False);
                research.AddTechnology(database, $"ADTStationAiRamSlot{i}");
                Assert.That(items.TryInsert(rack, $"RamSlot{i}", ram, null), Is.True, $"RAM {i}");
            }
            Panel(rack, false);
            Assert.That(items.TryInsert(cabinet, "AiRack1", rack, null));
            Assert.That(SComp<StationAiServerComponent>(cabinet).Watts, Is.EqualTo(793.75f));
        });
    }

    [Test]
    public async Task ExperimentalProcessorHasWiderOverclockRanges()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var standard = SComp<StationAiCpuTuningComponent>(SSpawnAtPosition("ADTStationAiCpu", map.GridCoords));
            var experimental = SComp<StationAiCpuTuningComponent>(SSpawnAtPosition("ADTStationAiCpuExperimental", map.GridCoords));
            Assert.That(experimental.GrowthRange.Min, Is.LessThan(standard.GrowthRange.Min));
            Assert.That(experimental.GrowthRange.Max, Is.GreaterThan(standard.GrowthRange.Max));
            Assert.That(experimental.MultiplierLimitRange.Min, Is.LessThan(standard.MultiplierLimitRange.Min));
            Assert.That(experimental.MultiplierLimitRange.Max, Is.GreaterThan(standard.MultiplierLimitRange.Max));
            foreach (var chip in new[] { standard, experimental })
            {
                Assert.That(chip.Growth, Is.InRange(chip.GrowthRange.Min, chip.GrowthRange.Max));
                var limits = chip.MultiplierLimitRange;
                Assert.That(chip.MaxMultiplier / chip.Multiplier, Is.InRange(limits.Min, limits.Max));
            }
        });
    }

    [Test]
    public async Task DefaultValuesAfterTwoOppositeSpinSteps()
    {
        var map = await Pair.CreateTestMap();
        var machine = await SpawnAtPosition("ADTStationAiOverclocker", map.GridCoords);
        var cpu = await SpawnAtPosition("ADTStationAiCpu", map.GridCoords);
        var items = SEntMan.System<ItemSlotsSystem>();
        var system = SEntMan.System<StationAiOverclockSystem>();
        var bench = SEntity<StationAiOverclockerComponent>(machine);
        var tuning = SComp<StationAiCpuTuningComponent>(cpu);
        await Server.WaitAssertion(() =>
        {
            Assert.That(items.TryInsert(machine, "Processor", cpu, null));
            SEntMan.System<SharedPowerReceiverSystem>().SetNeedsPower(machine, false);
            SComp<ApcPowerReceiverComponent>(machine).Powered = true;
            var multiplier = tuning.Multiplier;
            multiplier += StationAiOverclock.MultiplierStep;
            multiplier -= StationAiOverclock.MultiplierStep;
            Assert.That(MathF.Round(multiplier, StationAiOverclock.Precision), Is.EqualTo(1f));
            Assert.That(system.TryStart(bench, tuning.Speed, multiplier));
        });
        await RunSeconds(5.25f);
        Assert.That(tuning.History.Single().Result, Is.EqualTo(StationAiOverclockResult.Stable));
    }

    [Test]
    public async Task InstalledPartChangesRefreshTheCabinetImmediately()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var cabinet = SSpawnAtPosition("ADTStationAiServerFilled", map.GridCoords);
            var server = SComp<StationAiServerComponent>(cabinet);
            var slots = SEntMan.System<ItemSlotsSystem>();
            var rack = slots.GetItemOrNull(cabinet, "AiRack1")!.Value;
            var memory = slots.GetItemOrNull(rack, "RamSlot1")!.Value;
            Assert.That(server.Watts, Is.EqualTo(100));

            SEntMan.DeleteEntity(memory);
            Assert.That(server.Watts, Is.EqualTo(75));

            var replacement = SSpawnAtPosition("ADTStationAiRam", map.GridCoords);
            var containers = SEntMan.System<SharedContainerSystem>();
            Assert.That(containers.Insert(replacement, containers.GetContainer(rack, "RamSlot1"), force: true));
            Assert.That(server.Watts, Is.EqualTo(100));
        });
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task LosingPowerOrUnanchoringCancelsTheProcessorTestAndUnlocksTheSlot(bool powerLoss)
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var machine = SSpawnAtPosition("ADTStationAiOverclocker", map.GridCoords);
            var cpu = SSpawnAtPosition("ADTStationAiCpu", map.GridCoords);
            var slots = SEntMan.System<ItemSlotsSystem>();
            var power = SEntMan.System<SharedPowerReceiverSystem>();
            power.SetNeedsPower(machine, false);
            SComp<ApcPowerReceiverComponent>(machine).Powered = true;
            Assert.That(slots.TryInsert(machine, "Processor", cpu, null));
            var bench = SEntity<StationAiOverclockerComponent>(machine);
            Assert.That(SEntMan.System<StationAiOverclockSystem>().TryStart(bench, 1, 1));

            if (powerLoss)
            {
                var ev = new PowerChangedEvent(false, 0f);
                SEntMan.EventBus.RaiseLocalEvent(machine, ref ev);
            }
            else
                SEntMan.System<SharedTransformSystem>().Unanchor(machine);

            Assert.That(bench.Comp.SecondsLeft, Is.Zero);
            Assert.That(slots.TryEject(machine, "Processor", null, out var ejected));
            Assert.That(ejected, Is.EqualTo(cpu));
            Assert.That(SComp<StationAiCpuTuningComponent>(cpu).History, Is.Empty);
        });
    }

    [Test]
    public async Task OverclockIsTimedAndTiedToThePhysicalChip()
    {
        var map = await Pair.CreateTestMap();
        var machine = await SpawnAtPosition("ADTStationAiOverclocker", map.GridCoords);
        var cpu = await SpawnAtPosition("ADTStationAiCpuExperimental", map.GridCoords);
        var items = SEntMan.System<ItemSlotsSystem>();
        var system = SEntMan.System<StationAiOverclockSystem>();
        var bench = SEntity<StationAiOverclockerComponent>(machine);
        var tuning = SComp<StationAiCpuTuningComponent>(cpu);
        await Server.WaitAssertion(() =>
        {
            Assert.That(items.TryInsert(machine, "Processor", cpu, null));
            Assert.That(system.TryStart(bench, 2.01f, 1.1f), Is.False, "No power");
            SEntMan.System<SharedPowerReceiverSystem>().SetNeedsPower(machine, false);
            SComp<ApcPowerReceiverComponent>(machine).Powered = true;
            Assert.That(system.TryStart(bench, float.NaN, 1.1f), Is.False);
            Assert.That(system.TryStart(bench, 2f, float.PositiveInfinity), Is.False);
            Assert.That(system.TryStart(bench, 10.1f, 1f), Is.False);
            Assert.That(system.TryStart(bench, 2.01f, 1.1f));
            Assert.That(system.TryStart(bench, 1f, 1f), Is.False);
            Assert.That(items.TryEject(machine, "Processor", null, out _), Is.False);
        });
        await RunSeconds(4);
        Assert.That(tuning.History, Is.Empty);
        await RunSeconds(1.25f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(tuning.Speed, Is.EqualTo(2.01f));
            Assert.That(tuning.History.Single().Result, Is.EqualTo(StationAiOverclockResult.Stable));
            Assert.That(items.GetItemOrNull(machine, "Processor"), Is.Null);
            var rack = SSpawnAtPosition("ADTStationAiRack", map.GridCoords);
            var cabinet = SSpawnAtPosition("ADTStationAiServer", map.GridCoords);
            var panel = SComp<WiresPanelComponent>(rack);
            var wires = SEntMan.System<SharedWiresSystem>();
            wires.TogglePanel(rack, panel, true);
            Assert.That(items.TryInsert(rack, "CpuSlot1", cpu, null));
            wires.TogglePanel(rack, panel, false);
            Assert.That(items.TryInsert(cabinet, "AiRack1", rack, null));
            Assert.That(SComp<StationAiServerComponent>(cabinet).Watts, Is.EqualTo(165f));
            items.EjectFromAllSlots(SEntity<ItemSlotsComponent>(cabinet));
            wires.TogglePanel(rack, panel, true);
            Assert.That(items.TryEject(rack, "CpuSlot1", null, out var ejected));
            Assert.That(ejected, Is.EqualTo(cpu));
            Assert.That(items.TryInsert(machine, "Processor", cpu, null));
        });
        for (var i = 0; i < 5; ++i)
        {
            await Server.WaitAssertion(() => Assert.That(system.TryStart(bench, 10f, i == 0 ? 3.5f : 1f)));
            await RunSeconds(5.25f);
        }
        Assert.That(tuning.History.Count, Is.EqualTo(5));
        Assert.That(tuning.History[0].Result, Is.EqualTo(StationAiOverclockResult.ExcessPower));
        Assert.That(tuning.History[^1].Result, Is.EqualTo(StationAiOverclockResult.ExcessSpeed));
        Assert.That(tuning.Speed, Is.EqualTo(2f));
        Assert.That(tuning.Multiplier, Is.EqualTo(1f));
    }
}

[TestFixture]
public sealed class StationAiOverhaulHardwareInteractionTest : InteractionTest
{
    [Test]
    public async Task OverclockControlsFollowTheInstalledProcessor()
    {
        await SpawnTarget("ADTStationAiOverclocker");
        await Server.WaitPost(() => ToggleNeedPower());
        await RunTicks(2);
        await Activate();
        await RunUntilSynced();
        var window = GetWindow<DefaultWindow>();
        var body = window.Contents.Children.OfType<BoxContainer>().Single();
        var run = body.Children.OfType<Button>().Single();
        var settings = body.Children.OfType<BoxContainer>().Single();
        Assert.That(run.VisibleInTree, Is.False);
        Assert.That(settings.VisibleInTree, Is.False);

        await InteractUsing("ADTStationAiCpu");
        await RunUntilSynced();
        Assert.That(settings.VisibleInTree, Is.True);
        Assert.That(run.VisibleInTree, Is.True);
        await ClickControl(run);
        await RunUntilSynced();
        Assert.That(Comp<StationAiOverclockerComponent>().SecondsLeft, Is.Positive);
        Assert.That(settings.VisibleInTree, Is.False);
        await ClickControl(run);
        await RunUntilSynced();
        Assert.That(Comp<StationAiOverclockerComponent>().SecondsLeft, Is.Zero);
        Assert.That(settings.VisibleInTree, Is.True);
        await CloseBui(StationAiOverclockUiKey.Key);
    }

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
            Assert.That(bench.Comp.TestSpeed, Is.EqualTo(1.5f));
            Assert.That(SEntMan.System<StationAiOverclockSystem>().TryStart(bench, 1, 1));
            Assert.That(bench.Comp.SecondsLeft, Is.EqualTo(5f / 1.5f).Within(0.001f));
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
            cabinet.Reserve = 30;
            var second = SSpawnAtPosition("ADTStationAiRackFilled", SEntMan.GetCoordinates(PlayerCoords));
            var slots = SEntMan.System<ItemSlotsSystem>();
            Assert.That(slots.TryInsert(uid, "AiRack2", second, null));
            Assert.That(cabinet.Cpu, Is.EqualTo(3f));
            Assert.That(cabinet.Ram, Is.EqualTo(3));
            Assert.That(slots.TryEject(uid, "AiRack2", null, out _));
            Assert.That(cabinet.Cpu, Is.EqualTo(1.5f));
            Assert.That(cabinet.Ram, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task RpedUpgradesCabinetAndCrowbarEjectsBeforeDisassembly()
    {
        await SpawnTarget("ADTStationAiServerFilled");
        var cabinet = Comp<StationAiServerComponent>();
        Assert.That(cabinet.Watts, Is.EqualTo(100));
        await UpgradeWithRped(Capacitor4, Capacitor4, MatterBin4, MatterBin4);
        Assert.That(cabinet.CpuFactor, Is.EqualTo(1.3f));
        Assert.That(cabinet.RamFactor, Is.EqualTo(1.3f));
        Assert.That(cabinet.PowerFactor, Is.EqualTo(0.85f).Within(0.001f));
        Assert.That(cabinet.HeatFactor, Is.EqualTo(0.8f).Within(0.001f));
        Assert.That(cabinet.Watts, Is.EqualTo(85f).Within(0.01f));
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
        Assert.That(cabinet.Cpu, Is.EqualTo(1f));
        Assert.That(cabinet.Ram, Is.EqualTo(1));
        Assert.That(cabinet.Reserve, Is.EqualTo(30));
        await Server.WaitPost(() => heat.ChangeHeat(uid, (Atmospherics.T0C + 53f - temp.Temperature) * temp.HeatCapacity));
        await RunSeconds(5);
        Assert.That(cabinet.SpeedFactor, Is.EqualTo(0.25f).Within(0.001f));
        Assert.That(cabinet.Fault?.ToString(), Is.EqualTo("adt-ai-server-overheat"));
        StationAiProjectsComponent projects = null!;
        await Server.WaitAssertion(() =>
        {
            Assert.That(GetMarker(SEntMan.AllEntities<TestMarkerComponent>(), "point1", out var coreMarker));
            var coords = SComp<TransformComponent>(coreMarker).Coordinates;
            var core = SSpawnAtPosition("PlayerStationAiEmpty", coords);
            power.SetNeedsPower(core, false);
            SComp<ApcPowerReceiverComponent>(core).Powered = true;
            var brain = SSpawnAtPosition("StationAiBrain", coords);
            var containers = SEntMan.System<SharedContainerSystem>();
            Assert.That(containers.Insert(brain, containers.GetContainer(core, StationAiCoreComponent.Container)));
            projects = SComp<StationAiProjectsComponent>(brain);
            var thermal = projects.Catalog.Values.Single(d => d.Modifiers.ContainsKey(AiModifier.ThrottleFloor));
            projects.Projects[thermal.Number].Researched = true;
        });
        await RunSeconds(3);
        Assert.That(cabinet.Upgrades.HeatSink, Is.EqualTo(3));
        Assert.That(cabinet.Upgrades.Recovery, Is.EqualTo(0.05f));
        Assert.That(cabinet.Fault?.ToString(), Is.EqualTo("adt-ai-server-overheat"));
        Assert.That(cabinet.SpeedFactor, Is.EqualTo(0.4f).Within(0.001f));
        Assert.That(cabinet.Cpu, Is.EqualTo(0.4f).Within(0.001f));
        await Server.WaitPost(() =>
        {
            projects.Projects[AiProjectId.Cooling].Researched = true;
            projects.RebuildModifiers();
        });
        await RunSeconds(3);
        Assert.That(cabinet.Upgrades.Cooling, Is.EqualTo(10));
        Assert.That(cabinet.Fault, Is.Null);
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
        Assert.That(cabinet.Cpu, Is.EqualTo(1));
        await RunSeconds(30);
        Assert.That(cabinet.Cpu, Is.Zero);
        Assert.That(cabinet.Ram, Is.Zero);
        Assert.That(projects.Cpu, Is.EqualTo(1));
        Assert.That(projects.PhysicalRam, Is.EqualTo(1));
        await Server.WaitPost(() => power.SetNeedsPower(uid, false));
        await RunSeconds(3);
        Assert.That(cabinet.Cpu, Is.EqualTo(1));
        Assert.That(projects.Cpu, Is.EqualTo(2));
        Assert.That(projects.PhysicalRam, Is.EqualTo(2));
        Assert.That(cabinet.Watts, Is.EqualTo(100));
        await Server.WaitPost(() =>
        {
            foreach (var modifier in new[] { AiModifier.RackEfficiency, AiModifier.ReserveCells })
            {
                var upgrade = projects.Catalog.Values.Single(d => d.Modifiers.ContainsKey(modifier));
                projects.Projects[upgrade.Number].Researched = true;
            }
            projects.RebuildModifiers();
            damage.SetDamage(uid, new DamageSpecifier { DamageDict = { ["Blunt"] = 101 } });
        });
        await RunSeconds(3);
        Assert.That(cabinet.Fault, Is.Null);
        Assert.That(cabinet.Watts, Is.EqualTo(85).Within(0.001f));
        Assert.That(cabinet.Upgrades.HeatRecovery, Is.EqualTo(0.25f));
        Assert.That(cabinet.Upgrades.Vacuum, Is.EqualTo(7));
        Assert.That(cabinet.Reserve, Is.EqualTo(45));
        await Server.WaitPost(() => SEntMan.System<SharedTransformSystem>().Unanchor(uid));
        await RunSeconds(2);
        Assert.That(cabinet.Fault?.ToString(), Is.EqualTo("adt-ai-server-unanchored"));
    }
}
