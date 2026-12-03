using Content.Shared.ADT.Heretic.Components;
using Content.Shared.Clothing.Components;
using Content.Shared.Clothing.EntitySystems;
using Robust.Shared.GameObjects;

namespace Content.Server.ADT.Heretic.Systems;

public sealed class SandArmorSystem : EntitySystem
{
    private const string RobeRsi = "ADT/Heretic/HereticRobes/sand_armor.rsi";
    private const string RobeOldRsi = "ADT/Heretic/HereticRobes/sand_armor_old.rsi";
    private const string HoodRsi = "ADT/Heretic/HereticHoods/sand_hood.rsi";
    private const string HoodOldRsi = "ADT/Heretic/HereticHoods/sand_hood_old.rsi";

    [Dependency] private ClothingSystem _clothing = default!;

    public bool TryTransform(EntityUid uid)
    {
        if (!TryComp<ClothingComponent>(uid, out var clothing) ||
            clothing.InSlotFlag != null ||
            !TryComp<SandArmorComponent>(uid, out var armor))
            return false;

        armor.OldForm = !armor.OldForm;
        Dirty(uid, armor);

        _clothing.SetRsiPath(uid, armor.OldForm ? RobeOldRsi : RobeRsi, clothing);

        if (TryComp<ToggleableClothingComponent>(uid, out var toggle))
        {
            var hood = toggle.ClothingUid ?? toggle.Container?.ContainedEntity;
            if (hood != null)
                _clothing.SetRsiPath(hood.Value, armor.OldForm ? HoodOldRsi : HoodRsi);
        }

        return true;
    }
}