using System.Linq;
using Content.Shared.ADT.ModSuits;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Storage.System;

public sealed partial class SuitStorageSystem
{
    private void TryFitStorageModule(EntityUid suitUid, EntProtoId? wanted)
    {
        if (wanted is not { } module || !ModSuitComponent.StorageModules.Contains(module))
            return;

        if (!TryComp<ModSuitComponent>(suitUid, out var suit))
            return;

        if (FindStorageModule((suitUid, suit)) is not { } old
            || !TryComp<ModSuitModComponent>(old, out var oldMod))
            return;

        if (MetaData(old).EntityPrototype?.ID == module.Id)
            return;

        var replacement = Spawn(module, MapCoordinates.Nullspace);

        if (!TryComp<ModSuitModComponent>(replacement, out var newMod)
            || suit.CurrentComplexity - oldMod.Complexity + newMod.Complexity > suit.MaxComplexity)
        {
            QueueDel(replacement);
            return;
        }

        _modSuit.DeactivateModule((suitUid, suit), (old, oldMod));
        suit.CurrentComplexity -= oldMod.Complexity;
        _container.Remove(old, suit.ModuleContainer);
        QueueDel(old);

        if (!_container.Insert(replacement, suit.ModuleContainer))
        {
            QueueDel(replacement);
            Dirty(suitUid, suit);
            return;
        }

        suit.CurrentComplexity += newMod.Complexity;

        if (newMod.IsInstantlyActive)
            _modSuit.ActivateModule((suitUid, suit), (replacement, newMod));

        Dirty(suitUid, suit);
    }

    private EntityUid? FindStorageModule(Entity<ModSuitComponent> suit)
    {
        foreach (var module in suit.Comp.ModuleContainer.ContainedEntities)
        {
            if (MetaData(module).EntityPrototype?.ID is { } proto
                && ModSuitComponent.StorageModules.Any(x => x.Id == proto))
                return module;
        }

        return null;
    }
}
