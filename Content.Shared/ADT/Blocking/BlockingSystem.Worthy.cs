using Content.Shared.ADT.Armor;
using Content.Shared.Blocking.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Item.ItemToggle.Components;

namespace Content.Shared.Blocking;

public sealed partial class BlockingSystem
{
    private bool CanShieldProtect(EntityUid shield, EntityUid user)
    {
        var ev = new ArmorProtectAttemptEvent(user);
        RaiseLocalEvent(shield, ref ev);
        return !ev.Cancelled;
    }

    public DamageSpecifier GetShieldedDamage(EntityUid user, DamageSpecifier damage)
    {
        if (!TryComp<BlockingUserComponent>(user, out var blockingUser)
            || blockingUser.BlockingItem is not { } item
            || !_blockQuery.TryComp(item, out var blocking))
        {
            return damage;
        }

        if (damage.GetTotal() <= 0 || !HasComp<DamageableComponent>(item) || !CanShieldProtect(item, user))
            return damage;

        if (blocking.IsToggle && TryComp<ItemToggleComponent>(item, out var toggle) && !toggle.Activated)
            return damage;

        if (blocking.IsCharging && HasEnoughBatteryCharge(item, blocking))
            return damage;

        var fraction = Math.Clamp(blocking.IsRaised ? blocking.ActiveBlockFraction : blocking.PassiveBlockFraction, 0f, 1f);
        fraction = ApplyBatteryLimitToBlockFraction(item, blocking, fraction, damage);
        if (fraction <= 0f)
            return damage;

        var split = damage * fraction;
        var blowthrough = ClampBlowthrough(split, DamageSpecifier.ApplyModifierSet(split, GetBlockingModifier((item, blocking))));
        return damage * (1f - fraction) + blowthrough;
    }
}
