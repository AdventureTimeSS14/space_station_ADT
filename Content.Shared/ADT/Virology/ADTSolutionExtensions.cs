using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Reagent;

namespace Content.Shared.ADT.Virology;

public static class ADTSolutionExtensions
{
    public static ReagentId GetStoredId(this Solution solution, ReagentId id)
    {
        return solution.TryGetReagent(id, out var stored) ? stored.Reagent : id;
    }
}
