using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Silicons.StationAiOverhaul;

[Serializable, NetSerializable]
public enum AiProjectCommand : byte
{
    Allocate,
    Start,
    Stop,
    Priority,
}

[Serializable, NetSerializable]
public sealed class AiCpuAllocationMessage(int sciencePercent, int cargoPercent) : BoundUserInterfaceMessage
{
    public readonly int SciencePercent = sciencePercent;
    public readonly int CargoPercent = cargoPercent;
}

[Serializable, NetSerializable]
public sealed class AiProjectCommandMessage(AiProjectId project, AiProjectCommand command, int value = 0)
    : BoundUserInterfaceMessage
{
    public readonly AiProjectId Project = project;
    public readonly AiProjectCommand Command = command;
    public readonly int Value = value;
}

[Serializable, NetSerializable]
public sealed class AiProjectsUpdateMessage : BoundUserInterfaceMessage
{
    public AiProjectResources Resources;
    public List<AiProjectView> Projects = new();
}

[Serializable, NetSerializable]
public readonly record struct AiResourceExchange(int CompressionSaving, int CompressionGain, int ComputingSaving, float ComputingGain)
{
    public int CompressionCost => Math.Max(0, AiProjects.CompressionCost - CompressionSaving);
    public int CompressionRam => AiProjects.CompressionRam + CompressionGain;

    public int RamCost(AiProjectDefinition project) => project.Number == AiProjectId.MemoryComputing
        ? Math.Max(1, project.Ram - ComputingSaving) : project.Ram;

    public float ComputingBoost(AiProjectDefinition project) => project.Modifiers[AiModifier.MemoryComputing] + ComputingGain;
}

[Serializable, NetSerializable]
public record struct AiProjectResources
{
    public float Cpu;
    public int Ram;
    public int UsedRam;
    public int UsedCpuPercent;
    public int SciencePercent;
    public int CargoPercent;
    public int? Cabinets;
    public int? Faults;
    public float? PeakTemperature;
    public float? Load;
    public AiResourceExchange Exchange;
    public AiProjectId? ActiveConversion;

    public readonly LocId? StartBlocker(AiProjectDefinition project)
    {
        if (project.Number is AiProjectId.MemoryComputing or AiProjectId.Compression &&
            ActiveConversion is { } active && active != project.Number)
            return active == AiProjectId.Compression ? "adt-ai-research-stop-compression" : "adt-ai-research-stop-computing";

        if (Exchange.RamCost(project) > Ram - UsedRam)
            return "adt-ai-research-insufficient";

        if (project.Number == AiProjectId.Compression && (Cpu <= 0 || UsedCpuPercent + Exchange.CompressionCost > 100))
            return "adt-ai-research-insufficient-cpu";

        return null;
    }
}

[Serializable, NetSerializable]
public readonly record struct AiProjectView(
    AiProjectId Id,
    float Progress,
    int Cost,
    bool Unlocked,
    bool Researched,
    bool Running,
    int Charges,
    int Allocation,
    int Priority,
    bool CanAllocate,
    int MaxCharges = 1,
    float WorkRate = 1f);
