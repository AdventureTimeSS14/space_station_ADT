using Content.Shared.ADT.Silicons.StationAiOverhaul;

namespace Content.Server.ADT.Silicons.StationAiOverhaul;

public sealed partial class StationAiProjectsSystem
{
    private void ApplyDebugCore(StationAiProjectsComponent data)
    {
        List<AiProjectId>? researched = null;
        foreach (var (id, state) in data.Projects)
        {
            if (state.Researched)
                continue;

            state.Researched = true;
            state.Progress = 0;
            state.Allocation = 0;
            (researched ??= new()).Add(id);
        }

        if (researched == null)
            return;

        data.Network.ProjectsDirty = true;
        RebuildNetworkModifiers(data);
        foreach (var id in researched)
        {
            if (Catalog[id].Recharge <= 0)
                continue;

            data.Projects[id].Charges = data.Capacity(id);
            SetNetworkProgram(data, id, true);
        }
    }
}
