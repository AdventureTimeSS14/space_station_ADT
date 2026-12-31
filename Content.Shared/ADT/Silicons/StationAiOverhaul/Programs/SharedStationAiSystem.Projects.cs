using Content.Shared.ADT.Silicons.StationAiOverhaul;

namespace Content.Shared.Silicons.StationAi;

public abstract partial class SharedStationAiSystem
{
    private IReadOnlyDictionary<AiProjectId, AiProjectDefinition>? _projectCatalog;
    public IReadOnlyDictionary<AiProjectId, AiProjectDefinition> ProjectCatalog => _projectCatalog ??= AiProjects.Load(ProtoMan);
}
