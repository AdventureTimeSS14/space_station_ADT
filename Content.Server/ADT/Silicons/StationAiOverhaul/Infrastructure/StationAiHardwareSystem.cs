using System.Linq;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Construction;
using Content.Server.Research.Systems;
using Content.Server.Temperature.Systems;
using Content.Shared.ADT.Construction;
using Content.Shared.ADT.Construction.Events;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Atmos;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Damage.Components;
using Content.Shared.Emp;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Temperature.Components;
using Content.Shared.Tools;
using Content.Shared.Tools.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Silicons.StationAiOverhaul;

public sealed partial class StationAiHardwareSystem : EntitySystem
{
    [Dependency] private ResearchSystem _research = default!;
    [Dependency] private SharedToolSystem _tools = default!;
    [Dependency] private ItemSlotsSystem _slots = default!;
    [Dependency] private SharedPowerReceiverSystem _power = default!;
    [Dependency] private TemperatureSystem _temperature = default!;
    [Dependency] private AtmosphereSystem _atmosphere = default!;
    [Dependency] private SharedContainerSystem _containers = default!;

    private static readonly ProtoId<ToolQualityPrototype> Prying = "Prying";

    private const float ThermalLimit = Atmospherics.T0C + 40f;
    private const float ReserveSeconds = 30f;
    private const float DamageLimit = 100f;
    private const float CoolingMoles = 10f;
    private const float ShutdownMargin = 5f;
    private const float RecoveryMargin = 3f;
    private const float MinSpeedFactor = 0.25f;
    private const float ThrottlePerDegree = 0.15f;
    private const float MaxThrottlePerSecond = 0.2f;
    private const float RecoveryPerSecond = 0.05f;
    private const float UpdateInterval = 1f;
    private float _elapsed;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<StationAiRackComponent, ExaminedEvent>(OnExamineRack);
        SubscribeLocalEvent<StationAiRackComponent, ContainerIsInsertingAttemptEvent>(OnRackInsert);
        SubscribeLocalEvent<StationAiRackComponent, EntInsertedIntoContainerMessage>(OnRackContentsInserted);
        SubscribeLocalEvent<StationAiRackComponent, EntRemovedFromContainerMessage>(OnRackContentsRemoved);
        SubscribeLocalEvent<StationAiServerComponent, InteractUsingEvent>(OnInteract, before: [typeof(ConstructionSystem)]);
        SubscribeLocalEvent<StationAiServerComponent, EntInsertedIntoContainerMessage>(OnInsert);
        SubscribeLocalEvent<StationAiServerComponent, EntRemovedFromContainerMessage>(OnRemove);
        SubscribeLocalEvent<StationAiServerComponent, RefreshPartsEvent>(OnUpgrade);
        SubscribeLocalEvent<StationAiServerComponent, UpgradeExamineEvent>(OnExamineUpgrade);
        SubscribeLocalEvent<StationAiServerComponent, EmpPulseEvent>(OnEmp);
        SubscribeLocalEvent<StationAiServerComponent, ExaminedEvent>(OnExamineServer);
    }

    private bool IsSlotUnlocked(Entity<StationAiRackComponent> rack, string slot)
    {
        if (!rack.Comp.SlotTechnologies.TryGetValue(slot, out var tech))
            return true;

        foreach (var server in _research.GetServers(rack))
        {
            if (_research.IsTechnologyUnlocked(server, tech.Id))
                return true;
        }
        return false;
    }

    private void OnRackInsert(Entity<StationAiRackComponent> rack, ref ContainerIsInsertingAttemptEvent args)
    {
        if (!args.Cancelled && !IsSlotUnlocked(rack, args.Container.ID))
            args.Cancel();
    }

    private void OnInteract(Entity<StationAiServerComponent> server, ref InteractUsingEvent args)
    {
        if (args.Handled || !_tools.HasQuality(args.Used, Prying) ||
            !TryComp<ItemSlotsComponent>(server, out var slots) || !slots.Slots.Values.Any(slot => slot.HasItem))
            return;

        args.Handled = true;
        _slots.EjectFromAllSlots((server.Owner, slots));
    }

    internal static float PerformanceFactor(float rating, float perTier, float limit) =>
        Math.Clamp(RefreshPartsEvent.GetTierMultiplier(rating, perTier), 1f, Math.Max(1f, limit));

    private static float SavingsFactor(float rating, float divisor) =>
        divisor > 0f ? Math.Clamp(1f - (rating - 1f) / divisor, 0f, 1f) : 1f;

    private void OnUpgrade(Entity<StationAiServerComponent> server, ref RefreshPartsEvent args)
    {
        var capacitors = args.GetPartRating(MachinePartIds.Capacitor);
        var bins = args.GetPartRating(MachinePartIds.MatterBin);
        var comp = server.Comp;
        comp.CpuFactor = PerformanceFactor(capacitors, comp.PerformancePerTier, comp.MaxPerformanceFactor);
        comp.RamFactor = PerformanceFactor(bins, comp.PerformancePerTier, comp.MaxPerformanceFactor);
        comp.PowerFactor = SavingsFactor(capacitors, comp.PowerSavingDivisor);
        comp.HeatFactor = SavingsFactor(bins, comp.HeatSavingDivisor);
        Refresh(server, 0f);
    }

    private void OnExamineUpgrade(Entity<StationAiServerComponent> server, ref UpgradeExamineEvent args)
    {
        args.AddPercentageUpgrade("adt-ai-server-cpu", server.Comp.CpuFactor, true);
        args.AddPercentageUpgrade("adt-ai-server-memory", server.Comp.RamFactor, true);
        args.AddPercentageUpgrade("adt-ai-server-power", server.Comp.PowerFactor, false);
        args.AddPercentageUpgrade("adt-ai-server-heat", server.Comp.HeatFactor, false);
    }

    private void OnEmp(Entity<StationAiServerComponent> server, ref EmpPulseEvent args)
    {
        args.Affected = true;
        args.Disabled = true;
    }

    private void OnInsert(Entity<StationAiServerComponent> server, ref EntInsertedIntoContainerMessage args)
    {
        if (HasComp<StationAiRackComponent>(args.Entity))
        {
            server.Comp.HardwareDirty = true;
            Refresh(server, 0f);
        }
    }

    private void OnRemove(Entity<StationAiServerComponent> server, ref EntRemovedFromContainerMessage args)
    {
        if (!TerminatingOrDeleted(server) && HasComp<StationAiRackComponent>(args.Entity))
        {
            server.Comp.HardwareDirty = true;
            Refresh(server, 0f);
        }
    }

    private void OnRackContentsInserted(Entity<StationAiRackComponent> rack, ref EntInsertedIntoContainerMessage args)
    {
        RefreshRackOwner(rack);
    }

    private void OnRackContentsRemoved(Entity<StationAiRackComponent> rack, ref EntRemovedFromContainerMessage args)
    {
        RefreshRackOwner(rack);
    }

    private void RefreshRackOwner(EntityUid rack)
    {
        if (_containers.TryGetContainingContainer(rack, out var container) &&
            !TerminatingOrDeleted(container.Owner) && TryComp<StationAiServerComponent>(container.Owner, out var server))
        {
            server.HardwareDirty = true;
            Refresh((container.Owner, server), 0f);
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        _elapsed += frameTime;
        if (_elapsed < UpdateInterval)
            return;
        var seconds = _elapsed;
        _elapsed = 0f;

        var servers = EntityQueryEnumerator<StationAiServerComponent>();
        while (servers.MoveNext(out var uid, out var server))
            Refresh((uid, server), seconds);
    }

    internal void Refresh(Entity<StationAiServerComponent> server, float seconds)
    {
        var (uid, comp) = server;
        if (comp.HardwareDirty)
        {
            comp.InstalledCpu = 0f;
            comp.InstalledRam = 0;
            comp.InstalledWatts = 0f;
            foreach (var slot in Comp<ItemSlotsComponent>(uid).Slots.Values)
            {
                if (slot.Item is { } rack)
                    AddRack(rack, ref comp.InstalledCpu, ref comp.InstalledRam, ref comp.InstalledWatts);
            }
            comp.HardwareDirty = false;
        }

        var upgrades = comp.Upgrades;
        var watts = comp.InstalledWatts * comp.PowerFactor * Math.Max(0f, 1f - upgrades.Efficiency);
        if (comp.Watts != watts)
        {
            comp.Watts = watts;
            _power.SetLoad(uid, watts);
        }
        var temperature = Comp<TemperatureComponent>(uid);
        comp.TemperatureC = temperature.Temperature - Atmospherics.T0C;
        var excess = temperature.Temperature - (ThermalLimit + upgrades.Cooling);
        var powered = _power.IsPowered(uid);
        var damage = Comp<DamageableComponent>(uid).TotalDamage;
        comp.Fault = !Transform(uid).Anchored ? "adt-ai-server-unanchored" :
            HasComp<EmpDisabledComponent>(uid) ? "adt-ai-server-emp" :
            !powered ? "adt-ai-server-unpowered" :
            damage.Float() >= DamageLimit + upgrades.Damage ? "adt-ai-server-damaged" :
            (_atmosphere.GetTileMixture(uid)?.TotalMoles ?? 0f) < Math.Max(comp.MinCoolingMoles, CoolingMoles - upgrades.Vacuum) ? "adt-ai-server-vacuum" :
            excess > ShutdownMargin + upgrades.HeatSink ? "adt-ai-server-overheat" : null;

        var floor = Math.Min(1f, MinSpeedFactor + upgrades.ThrottleFloor);
        comp.SpeedFactor = Math.Max(floor, comp.SpeedFactor);
        if (excess > 0f)
        {
            var target = Math.Max(1f - ThrottlePerDegree * excess, floor);
            comp.SpeedFactor = Math.Min(comp.SpeedFactor, Math.Max(target, comp.SpeedFactor - MaxThrottlePerSecond * seconds));
        }
        else if (excess <= -RecoveryMargin)
            comp.SpeedFactor = Math.Min(1f, comp.SpeedFactor + (RecoveryPerSecond + upgrades.Recovery) * seconds);

        var maxReserve = ReserveSeconds + upgrades.Reserve;
        comp.Reserve = comp.Fault == null ? maxReserve : Math.Clamp(comp.Reserve - seconds, 0f, maxReserve);
        comp.Cpu = comp.Reserve > 0f ? comp.InstalledCpu * comp.CpuFactor * comp.SpeedFactor : 0f;
        comp.Ram = comp.Reserve > 0f ? (int) (comp.InstalledRam * comp.RamFactor) : 0;
        if (powered && comp.Watts > 0f && seconds > 0f)
        {
            var heat = comp.Watts * comp.HeatFactor * Math.Max(0, 1f - upgrades.HeatRecovery) * seconds;
            _temperature.ChangeHeat((uid, temperature), upgrades.Overdrive ? heat * comp.OverdriveHeatFactor : heat);
        }
    }

    private void AddRack(EntityUid rack, ref float cpu, ref int ram, ref float watts)
    {
        foreach (var slot in Comp<ItemSlotsComponent>(rack).Slots.Values)
        {
            if (slot.Item is not { } part)
                continue;
            if (TryComp<StationAiCpuComponent>(part, out var chip))
            {
                var tuning = Comp<StationAiCpuTuningComponent>(part);
                cpu += tuning.Speed;
                watts += chip.BasePower * tuning.Multiplier;
            }
            else if (TryComp<StationAiRamComponent>(part, out var memory))
            {
                ram += memory.Capacity;
                watts += memory.WattsPerTerabyte * memory.Capacity;
            }
        }
    }

    private void OnExamineRack(Entity<StationAiRackComponent> rack, ref ExaminedEvent args)
    {
        var cpu = 0f;
        var ram = 0;
        var watts = 0f;
        AddRack(rack, ref cpu, ref ram, ref watts);
        args.PushMarkup(HardwareStats(cpu, ram, watts));
    }

    private string HardwareStats(float cpu, int ram, float watts) =>
        Loc.GetString("adt-ai-hardware-stats", ("cpu", Math.Round(cpu, 2)), ("ram", ram), ("watts", Math.Round(watts, 2)));

    private void OnExamineServer(Entity<StationAiServerComponent> server, ref ExaminedEvent args)
    {
        var comp = server.Comp;
        args.PushMarkup(HardwareStats(comp.Cpu, comp.Ram, comp.Watts));
        args.PushMarkup(Loc.GetString("adt-ai-server-thermal",
            ("temperature", Math.Round(Comp<TemperatureComponent>(server).Temperature - Atmospherics.T0C, 1)),
            ("limit", Math.Round(ThermalLimit + comp.Upgrades.Cooling - Atmospherics.T0C, 1)),
            ("speed", Math.Round(comp.SpeedFactor * 100f))));
        if (comp.Fault is { } fault)
            args.PushMarkup(Loc.GetString("adt-ai-server-fault", ("fault", Loc.GetString(fault)), ("seconds", comp.Reserve)));
    }
}
