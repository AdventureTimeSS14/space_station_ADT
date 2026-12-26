using Content.Shared.ADT.Fluids;
using Content.Shared.Chemistry.Components;
using Content.Shared.FixedPoint;
using Content.Shared.Timing;

namespace Content.Shared.Fluids;

public abstract partial class SharedAbsorbentSystem
{
    /// <summary>
    ///     Набор воды из ёмкости, из которой можно только наливать (раковина).
    /// </summary>
    private bool TryDrainableInteract(Entity<AbsorbentComponent, UseDelayComponent?> absorbEnt,
        Entity<SolutionComponent> absorbentSoln,
        EntityUid user,
        EntityUid target)
    {
        var (used, absorber, useDelay) = absorbEnt;

        if (!HasComp<ADTDrawFromDrainableComponent>(used)
            || HasComp<RefillableSolutionComponent>(target)
            || !SolutionContainer.TryGetDrainableSolution(target, out var drainableSoln, out var drainableSolution))
            return false;

        var space = absorbentSoln.Comp.Solution.AvailableVolume;
        if (space <= FixedPoint2.Zero)
        {
            _popups.PopupEntity(Loc.GetString("mopping-system-puddle-space", ("used", used)), user, user);
            return false;
        }

        var drawn = drainableSolution.SplitSolutionWithOnly(FixedPoint2.Min(space, absorber.PickupAmount),
            Puddle.GetAbsorbentReagents(drainableSolution));
        SolutionContainer.UpdateChemicals(drainableSoln.Value);

        if (drawn.Volume <= FixedPoint2.Zero)
        {
            _popups.PopupEntity(Loc.GetString("mopping-system-target-container-empty-water", ("target", target)),
                user,
                user);
            return false;
        }

        SolutionContainer.TryAddSolution(absorbentSoln, drawn);
        _audio.PlayPredicted(absorber.TransferSound, target, user);

        if (useDelay != null)
            _useDelay.TryResetDelay((used, useDelay));

        return true;
    }
}
