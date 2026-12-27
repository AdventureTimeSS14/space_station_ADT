using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Components;
using Content.Shared.IdentityManagement;

namespace Content.Shared.Chemistry.EntitySystems;

public sealed partial class InjectorSystem
{
    [Dependency] private readonly BloodstreamSystem _bloodOverflow = default!;

    private bool ReturnBloodOverflow(Entity<InjectorComponent> injector, EntityUid user, EntityUid target, Solution removed)
    {
        if (injector.Comp.Solution is not { } source)
            return true;

        _solutionContainer.TryAddSolution(source, _bloodOverflow.SplitBloodOverflow(target, removed));
        if (removed.Volume > 0)
            return true;

        var message = target == user ? "injector-component-target-already-full-message-self" : "injector-component-target-already-full-message";
        _popup.PopupEntity(Loc.GetString(message, ("target", Identity.Entity(target, EntityManager))), injector.Owner, user);
        return false;
    }
}
