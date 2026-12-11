using System.Linq;
using Content.Shared.ADT.Devil;
using Content.Shared.ADT.SpawnMenu;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Devil;

public sealed partial class ADTDevilSystem
{
    private HashSet<string>? _restrictedContractItems;

    private bool IsRestrictedContractItem(string id)
    {
        if (_restrictedContractItems == null)
        {
            var index = new ADTEntitySpawnIndex();
            index.Rebuild(null);
            _restrictedContractItems = index.Entries
                .Where(entry => entry.ServiceCategory != null)
                .Select(entry => entry.Prototype.ID)
                .ToHashSet(StringComparer.Ordinal);
        }
        return _restrictedContractItems.Contains(id);
    }

    private bool TryGetContractItem(string? id, out EntityPrototype prototype)
    {
        if (id != null && _devilPrototypes.TryIndex<EntityPrototype>(id, out var item) &&
            DevilContractCatalog.IsEligible(item) && !IsRestrictedContractItem(id))
        {
            prototype = item;
            return true;
        }

        prototype = default!;
        return false;
    }
}
