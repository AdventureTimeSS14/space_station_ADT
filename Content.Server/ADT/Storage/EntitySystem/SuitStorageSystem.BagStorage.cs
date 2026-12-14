using Content.Shared.ADT.ModSuits;
using Content.Shared.Inventory;
using Robust.Shared.Prototypes;
using Robust.Shared.Map;

namespace Content.Server.ADT.Storage.System;

/// <summary>
/// МОД со стандартным рюкзачным модулем хранения подстраивается под то, что находится в слоте рюкзака:
/// сумка сама указывает нужный модуль через ADTBagStorageModule. Если ничего не указано - рюкзачный модуль.
/// Модули, оверврайтнутые в прототипе МОДа, не трогаем.
/// </summary>
public sealed partial class SuitStorageSystem
{
    private static readonly EntProtoId DefaultStorageModule = "ADTModsuitModStorage";

    private void TryFitStorageModule(EntityUid suitUid, EntityUid user)
    {
        if (!TryComp<ModSuitComponent>(suitUid, out var suit))
            return;

        if (FindDefaultStorageModule((suitUid, suit)) is not { } module)
            return;

        if (!TryComp<ModSuitModComponent>(module, out var oldMod))
            return;

        var wanted = GetStorageModuleForBag(user);
        if (wanted == DefaultStorageModule)
            return;

        var replacement = Spawn(wanted, MapCoordinates.Nullspace);

        if (!TryComp<ModSuitModComponent>(replacement, out var newMod)
            || suit.CurrentComplexity - oldMod.Complexity + newMod.Complexity > suit.MaxComplexity)
        {
            QueueDel(replacement);
            return;
        }

        _modSuit.DeactivateModule((suitUid, suit), (module, oldMod));
        suit.CurrentComplexity -= oldMod.Complexity;
        _container.Remove(module, suit.ModuleContainer);
        QueueDel(module);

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

    private EntityUid? FindDefaultStorageModule(Entity<ModSuitComponent> suit)
    {
        foreach (var module in suit.Comp.ModuleContainer.ContainedEntities)
        {
            if (MetaData(module).EntityPrototype?.ID == DefaultStorageModule.Id)
                return module;
        }

        return null;
    }

    private EntProtoId GetStorageModuleForBag(EntityUid user)
    {
        if (!_inventory.TryGetSlotEntity(user, "back", out var bag))
            return DefaultStorageModule;

        return TryComp<ADTBagStorageModuleComponent>(bag, out var bagModule)
            ? bagModule.Module
            : DefaultStorageModule;
    }
}
