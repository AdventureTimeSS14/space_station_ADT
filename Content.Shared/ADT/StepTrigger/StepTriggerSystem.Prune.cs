using Content.Shared.StepTrigger.Components;
using Robust.Shared.Network;

namespace Content.Shared.StepTrigger.Systems;

public sealed partial class StepTriggerSystem
{
    [Dependency] private INetManager _net = default!;

    private void PruneDeleted(Entity<StepTriggerComponent> ent)
    {
        if (_net.IsClient)
            return;

        var removed = ent.Comp.Colliding.RemoveWhere(other => TerminatingOrDeleted(other));
        removed += ent.Comp.CurrentlySteppedOn.RemoveWhere(other => TerminatingOrDeleted(other));

        if (removed > 0)
            Dirty(ent);
    }
}
