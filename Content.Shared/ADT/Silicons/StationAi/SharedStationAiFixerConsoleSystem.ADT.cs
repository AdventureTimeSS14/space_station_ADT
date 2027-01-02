using Content.Shared.Silicons.Borgs.Components;

namespace Content.Shared.Silicons.StationAi;

public abstract partial class SharedStationAiFixerConsoleSystem
{
    public EntityUid? GetInsertedBorgBrain(Entity<StationAiFixerConsoleComponent> ent)
    {
        if (!TryGetStationAiHolder(ent, out var holder) ||
            !HasComp<BorgBrainComponent>(holder) ||
            HasComp<StationAiBrainComponent>(holder) ||
            EntityManager.IsQueuedForDeletion(holder.Value))
            return null;

        return holder;
    }

    protected virtual void ResetLaws(Entity<StationAiFixerConsoleComponent> ent, EntityUid user)
    {
    }
}
