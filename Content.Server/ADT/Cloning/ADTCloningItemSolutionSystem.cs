using Content.Shared.Chemistry.Components.SolutionManager;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Cloning.Events;

namespace Content.Server.ADT.Cloning;

public sealed class ADTCloningItemSolutionSystem : EntitySystem
{
    [Dependency] private SharedSolutionContainerSystem _solution = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SolutionManagerComponent, CloningItemEvent>(OnCloneItem);
    }

    private void OnCloneItem(Entity<SolutionManagerComponent> ent, ref CloningItemEvent args)
    {
        foreach (var (name, source) in _solution.EnumerateSolutions(ent.AsNullable(), includeSelf: false))
        {
            if (name == null || !_solution.TryGetSolution(args.CloneUid, name, out var target))
                continue;

            target.Value.Comp.Solution = source.Comp.Solution.Clone();
            _solution.UpdateChemicals(target.Value, needsReactionsProcessing: false);
        }
    }
}
