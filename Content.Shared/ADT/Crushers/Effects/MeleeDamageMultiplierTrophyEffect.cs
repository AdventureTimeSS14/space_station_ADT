using Content.Shared.ADT.Crushers.Components;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Wieldable.Components;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared.ADT.Crushers.Effects;

[Serializable, NetSerializable]
public sealed partial class MeleeDamageMultiplierTrophyEffect : TrophyEffect
{
    [DataField]
    public float DamageMultiplier = 2f;

    [DataField]
    public bool RequireWielded = true;

    public override FormattedMessage GetDescription()
    {
        return FormattedMessage.FromMarkupOrThrow(Loc.GetString("crusher-effect-melee-damage-multiplier",
            ("multiplier", DamageMultiplier.ToString("0.##"))));
    }

    public override void OnMeleeHit(
        Entity<TrophyComponent> trophy,
        Entity<TrophyHolderComponent> holder,
        EntityManager entManager,
        ref MeleeHitEvent args)
    {
        if (DamageMultiplier <= 1f || args.HitEntities.Count == 0)
            return;

        if (RequireWielded &&
            entManager.TryGetComponent<WieldableComponent>(holder.Owner, out var wieldable) &&
            !wieldable.Wielded)
        {
            return;
        }

        args.BonusDamage += args.BaseDamage * (DamageMultiplier - 1f);
    }
}
