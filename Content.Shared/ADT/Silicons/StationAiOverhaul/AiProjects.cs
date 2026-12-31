using System.Linq;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared.ADT.Silicons.StationAiOverhaul;

[Serializable, NetSerializable]
public enum AiProjectId : byte
{
    CameraSpeed = 1,
    MedicalHud = 2,
    Examine = 4,
    Compression = 6,
    Cooling = 7,
    Firewall = 8,
    ResearchBoost = 10,
    Induction = 11,
    ChargeBorg = 12,
    ChargeApc = 13,
    Shock = 14,
    BorgMaintenance = 15,
    UnlockBorg = 16,
    ResetBorg = 17,
    HoloBroadcast = 18,
    Mining = 21,
    BorgEfficiency = 23,
    Intercom = 59,
    ScanBlackouts = 68,
    MemoryComputing = 106,
    MotionTracking = 140,
    ThreatRecognition = 141,
    CoreOverdrive = 142,
    ComputeBank = 143,
    LawHistory = 144,
    CameraSpeech = 145,
    Dormancy = 146,
    BackupCore = 147,
    AtmosVision = 148,
    PowerVision = 149,
    EmergencyLighting = 150,
    DispatchBot = 151,
    MedicalWatch = 152,
    BorgVision = 153,
    BorgTelemetry = 154,
    BorgExtraModule = 155,
    BorgMagboots = 156,
    BorgStrongArms = 157,
    BorgCompute = 159,
}

public enum AiProjectBranch : byte { Core, General, Borg }

[Serializable, NetSerializable]
public enum AiModifier : byte
{
    None,
    BorgTrickleCharge,
    BorgPowerReserve,
    BorgEmergencyDrive,
    BorgToolSpeed,
    BorgDamageScan,
    BorgCellScan,
    BorgPowerScan,
    BorgDoorScan,
    Intercom,
    IntercomRange,
    VoicePrint,
    SoundBearing,
    ScanBlackouts,
    RackEfficiency,
    HeatRecovery,
    ReserveCells,
    RecoveryDrive,
    DamageTolerance,
    VacuumSeal,
    HeatSink,
    ThrottleFloor,
    ResearchBoost,
    MiningBoost,
    ScienceYield,
    MiningYield,
    BackupGrant,
    IdleCredit,
    ScienceFallback,
    CpuScheduler,
    CompressionGain,
    CompressionSaving,
    ProjectAcceleration,
    ChargeAcceleration,
    AutoRecharge,
    InductionCapacity,
    BorgPulse,
    ApcPulse,
    ShockRadius,
    ShockDuration,
    IntrusionAlert,
    BroadcastDuration,
    DeliveryReceipt,
    ServiceCache,
    ThermalAlarm,
    GridInventory,
    FaultReport,
    LoadForecast,
    BorgEfficiency,
    Cooling,
    BorgReserveThreshold,
    CameraCooldownReduction,
    MemoryComputing,
    ComputingGain,
    ComputingSaving,
    BorgVision,
    BorgTelemetry,
    BorgExtraModule,
    BorgMagboots,
    BorgStrongArms,
    BorgCompute,
    BorgComputeWatts,
    MotionTrackingLimit,
    MedicalWatchLimit,
    DamageAlertThreshold,
    PowerVisionRange,
    SpeechCooldown,
    LawHistoryLimit,
    OverdriveCpuBoost,
    OverdriveDuration,
    DormantIdleLoad,
    LightingDuration,
    BotOrderTimeout,
}

[Prototype("aiProject")]
public sealed partial class AiProjectDefinition : IPrototype
{
    [IdDataField] public string ID { get; private set; } = default!;
    [DataField("number", required: true)] public byte Index;
    [DataField(required: true)] public AiProjectBranch Branch;
    [DataField(required: true)] public LocId Name;
    [DataField(required: true)] public SpriteSpecifier Icon = default!;
    [DataField(required: true)] public int Cost;
    [DataField] public ProtoId<AiProjectDefinition>? Requires;
    [DataField] public bool Toggle;
    [DataField] public bool SensorDisplay;
    [DataField] public int Ram;
    [DataField] public int Recharge;
    [DataField] public int MaxCharges = 1;
    [DataField] public EntProtoId? Action;
    [DataField] public Dictionary<AiModifier, float> Modifiers = new();

    public AiProjectId Number => (AiProjectId) Index;
    public string Description => Name + "-description";
}

public static class AiProjects
{
    public const int CompressionCost = 15;
    public const int CompressionRam = 3;
    public const float InductionCharge = 0.33f;
    public const int ShockRadius = 2;
    public const int ShockDamage = 30;
    public const float ShockSeconds = 4f;
    public const int BroadcastSeconds = 15;
    public const float ReserveCapacity = 6000f;

    public static float WorkPerSecond(float cpu, int allocation, float rate) => cpu * allocation / 100f * rate;

    public static IReadOnlyDictionary<AiProjectId, AiProjectDefinition> Load(IPrototypeManager prototypes)
    {
        var catalog = prototypes.EnumeratePrototypes<AiProjectDefinition>().OrderBy(d => d.Index)
            .ToDictionary(d => d.Number);
        foreach (var def in catalog.Values)
        {
            if (def.Index == 0 || def.Cost <= 0 || def.Ram < 0 || (def.Ram > 0 || def.SensorDisplay) && !def.Toggle ||
                def.Number == AiProjectId.MemoryComputing && (def.Ram == 0 || !def.Modifiers.ContainsKey(AiModifier.MemoryComputing)) ||
                def.Recharge < 0 || def.MaxCharges < 1 || def.Toggle && def.Recharge != 0 ||
                def.Action != null && !def.Toggle && def.Recharge == 0 ||
                def.Modifiers.Any(pair => pair.Key == AiModifier.None || !float.IsFinite(pair.Value) || pair.Value <= 0))
                throw new InvalidOperationException($"Invalid AI project parameters in {def.ID}");

            var seen = new HashSet<AiProjectId> { def.Number };
            var node = def;
            while (node.Requires is { } parent)
            {
                node = prototypes.Index(parent);
                if (node.Branch != def.Branch || !seen.Add(node.Number))
                    throw new InvalidOperationException($"Invalid AI project dependency in {def.ID} on {node.ID}");
            }
        }
        foreach (var id in Enum.GetValues<AiProjectId>())
        {
            if (!catalog.TryGetValue(id, out var project) || project.ID != id.ToString())
                throw new InvalidOperationException($"Missing AI project {id} at number {(byte) id}");
        }
        return catalog;
    }
}
