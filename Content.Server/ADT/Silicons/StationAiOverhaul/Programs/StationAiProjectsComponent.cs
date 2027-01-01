using Content.Shared.ADT.Silicons.StationAiOverhaul;

namespace Content.Server.ADT.Silicons.StationAiOverhaul;

[RegisterComponent]
public sealed partial class StationAiProjectsComponent : Component
{
    public StationAiProjectNetwork Network = new();
    public Dictionary<AiProjectId, AiProjectProgress> Projects => Network.Projects;
    public IReadOnlyDictionary<AiProjectId, AiProjectDefinition> Catalog = default!;
    private readonly Dictionary<AiModifier, float> _modifiers = new();
    public IReadOnlyDictionary<AiModifier, float> Modifiers => _modifiers;

    public AiProjectResources? LastResources;
    public StationAiHudUpdateEvent? LastHud;
    public bool HudRequestAnswered;
    public readonly Dictionary<AiProjectId, AiProjectView> LastViews = new();
    public bool Connected => ConnectedGrid != null;
    public EntityUid? ConnectedGrid;
    public float PhysicalCpu;
    private float _cpuFactor = 1f;
    public int SciencePercent { get => Network.SciencePercent; set => Network.SciencePercent = value; }
    public int CargoPercent { get => Network.CargoPercent; set => Network.CargoPercent = value; }
    public int PhysicalRam;
    public int Cabinets;
    public int Faults;
    public float PeakTemperature;
    public float Load;
    public AiResourceExchange Exchange { get; private set; }
    public float ExtensionCpuFactor = 1f;
    public float LocalCpu => PhysicalCpu * _cpuFactor * ExtensionCpuFactor;
    public float Cpu => Connected ? (Network.Cpu ?? PhysicalCpu * ExtensionCpuFactor) * _cpuFactor : 0f;
    public int Ram => Connected ? (Network.Ram ?? PhysicalRam) +
        (Projects[AiProjectId.Compression].Running ? Exchange.CompressionRam : 0) : 0;
    public int UsedRam
    {
        get
        {
            if (!Connected)
                return 0;

            var used = 0;
            foreach (var (id, state) in Projects)
            {
                if (state.Running)
                    used += Exchange.RamCost(Catalog[id]);
            }
            return used;
        }
    }

    public int UsedCpuPercent => SciencePercent + CargoPercent + AiUsedPercent;
    public int AiUsedPercent
    {
        get
        {
            var used = Projects[AiProjectId.Compression].Running ? Exchange.CompressionCost : 0;
            foreach (var project in Projects.Values)
                used += project.Allocation;
            return used;
        }
    }

    public float Modifier(AiModifier kind) => Connected ? _modifiers.GetValueOrDefault(kind) : 0f;

    public void RebuildModifiers()
    {
        Network.ReserveJobs = null;
        _modifiers.Clear();
        foreach (var (id, state) in Projects)
        {
            var def = Catalog[id];
            if (!state.Researched || def.Toggle && !state.Running)
                continue;
            foreach (var (kind, value) in def.Modifiers)
                _modifiers[kind] = Math.Max(_modifiers.GetValueOrDefault(kind), value);
        }
        Exchange = new AiResourceExchange((int) Modifier(AiModifier.CompressionSaving), (int) Modifier(AiModifier.CompressionGain),
            (int) Modifier(AiModifier.ComputingSaving), Modifier(AiModifier.ComputingGain));
        _cpuFactor = Projects[AiProjectId.MemoryComputing].Running
            ? 1f + Exchange.ComputingBoost(Catalog[AiProjectId.MemoryComputing]) : 1f;
    }

    public int Capacity(AiProjectId id) => Catalog[id].MaxCharges + (int) (id switch
    {
        AiProjectId.ChargeApc or AiProjectId.ChargeBorg => Modifier(AiModifier.InductionCapacity),
        AiProjectId.UnlockBorg or AiProjectId.ResetBorg => Modifier(AiModifier.ServiceCache),
        _ => 0f,
    });
}

public sealed class AiProjectProgress
{
    public float Progress;
    public int Allocation;
    public int Priority = 2;
    public bool Researched;
    public bool Running;
    public int Charges;
}

[RegisterComponent]
public sealed partial class StationAiProjectNetworkComponent : Component
{
    public StationAiProjectNetwork Network = new();
}

public sealed class StationAiProjectNetwork
{
    public EntityUid? Owner;
    public bool ProjectsDirty;
    public AiProjectId[]? ReserveJobs;
    public readonly Dictionary<AiProjectId, AiProjectProgress> Projects = new();
    public readonly HashSet<Entity<StationAiProjectsComponent>> Brains = new();
    public int SciencePercent;
    public int CargoPercent;
    public float? Cpu;
    public int? Ram;
}

[RegisterComponent]
public sealed partial class StationAiIncomeComponent : Component
{
    public double Points;
    public double Credits;
}
