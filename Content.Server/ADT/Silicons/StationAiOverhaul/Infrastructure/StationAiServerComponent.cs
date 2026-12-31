using Content.Shared.ADT.Silicons.StationAiOverhaul;

namespace Content.Server.ADT.Silicons.StationAiOverhaul;

[RegisterComponent]
public sealed partial class StationAiServerComponent : Component
{
    [DataField(required: true)] public float PerformancePerTier;
    [DataField(required: true)] public float MaxPerformanceFactor;
    [DataField(required: true)] public float PowerSavingDivisor;
    [DataField(required: true)] public float HeatSavingDivisor;
    [DataField(required: true)] public float OverdriveHeatFactor;
    [DataField(required: true)] public float MinCoolingMoles;

    public bool HardwareDirty = true;
    public float InstalledCpu;
    public int InstalledRam;
    public float InstalledWatts;
    public float Cpu;
    public int Ram;
    public float TemperatureC;
    public StationAiCabinetUpgrades Upgrades;
    public float SpeedFactor = 1f;
    public float CpuFactor = 1f;
    public float RamFactor = 1f;
    public float PowerFactor = 1f;
    public float HeatFactor = 1f;
    public float Watts;
    public float Reserve;
    public LocId? Fault;
}

public struct StationAiCabinetUpgrades
{
    public float Cooling;
    public float Efficiency;
    public float HeatRecovery;
    public float Reserve;
    public float Recovery;
    public float Damage;
    public float Vacuum;
    public float HeatSink;
    public float ThrottleFloor;
    public bool Overdrive;

    public void Include(StationAiProjectsComponent data)
    {
        Overdrive |= data.ExtensionCpuFactor > 1f;
        Cooling = Math.Max(Cooling, data.Modifier(AiModifier.Cooling));
        Efficiency = Math.Max(Efficiency, data.Modifier(AiModifier.RackEfficiency));
        HeatRecovery = Math.Max(HeatRecovery, data.Modifier(AiModifier.HeatRecovery));
        Reserve = Math.Max(Reserve, data.Modifier(AiModifier.ReserveCells));
        Recovery = Math.Max(Recovery, data.Modifier(AiModifier.RecoveryDrive));
        Damage = Math.Max(Damage, data.Modifier(AiModifier.DamageTolerance));
        Vacuum = Math.Max(Vacuum, data.Modifier(AiModifier.VacuumSeal));
        HeatSink = Math.Max(HeatSink, data.Modifier(AiModifier.HeatSink));
        ThrottleFloor = Math.Max(ThrottleFloor, data.Modifier(AiModifier.ThrottleFloor));
    }
}
