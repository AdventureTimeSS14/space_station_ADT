using System.Linq;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.SpawnMenu;

public static class ADTSpawnDeliveryRules
{
    public const int MaxItems = 15;
    public static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(3);

    private static readonly ProtoId<EntityCategoryPrototype> EffectCategory = "ADTSpawnEffect";

    public static bool RequiresCooldown(int itemCount) => itemCount > 1;

    public static bool CanDeliver(EntityPrototype prototype, IComponentFactory factory)
    {
        if (prototype.Abstract || prototype.HideSpawnMenu)
            return false;

        if (prototype.TryComp(out TransformComponent? transform, factory) && transform.Anchored)
            return false;

        return !prototype.Categories.Any(category => category.ID == EffectCategory.Id);
    }
}
