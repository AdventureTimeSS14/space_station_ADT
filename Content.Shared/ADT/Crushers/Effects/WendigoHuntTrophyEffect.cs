using Content.Shared.ADT.Crushers.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.StatusEffectNew;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared.ADT.Crushers.Effects;

[Serializable, NetSerializable]
public sealed partial class WendigoHuntTrophyEffect : TrophyEffect
{
    [DataField]
    public EntProtoId FrostbiteEffect = "ADTStatusEffectWendigoFrostbite";

    [DataField]
    public TimeSpan FrostbiteDuration = TimeSpan.FromSeconds(3.5);

    [DataField]
    public EntProtoId FrenzyEffect = "ADTStatusEffectWendigoFrenzy";

    [DataField]
    public TimeSpan FrenzyDuration = TimeSpan.FromSeconds(3);

    [DataField]
    public DamageSpecifier ColdDamage = new()
    {
        DamageDict = { { "Cold", 8 } },
    };

    [DataField]
    public float BleedAmount = 3.5f;

    [DataField]
    public EntProtoId SlashEffectProto = "ADTWendigoClawSlash";

    public override FormattedMessage GetDescription()
    {
        return FormattedMessage.FromMarkupOrThrow(Loc.GetString("crusher-effect-wendigo-hunt",
            ("cold", ColdDamage.GetTotal().ToString()),
            ("bleed", BleedAmount.ToString("0.#")),
            ("frostDuration", FrostbiteDuration.TotalSeconds.ToString("0.#")),
            ("frenzyDuration", FrenzyDuration.TotalSeconds.ToString("0.#"))));
    }

    public override void OnMarkDetonation(
        Entity<TrophyComponent> trophy,
        Entity<TrophyHolderComponent> holder,
        EntityUid user,
        EntityUid target,
        EntityManager entManager,
        ref MeleeHitEvent args)
    {
        entManager.System<DamageableSystem>().TryChangeDamage(target, ColdDamage, origin: user);
        entManager.System<BloodstreamSystem>().TryModifyBleedAmount(target, BleedAmount);

        var status = entManager.System<StatusEffectsSystem>();
        status.TryUpdateStatusEffectDuration(target, FrostbiteEffect, FrostbiteDuration);
        status.TryUpdateStatusEffectDuration(user, FrenzyEffect, FrenzyDuration);

        if (entManager.TryGetComponent<TransformComponent>(target, out var xform))
            entManager.SpawnEntity(SlashEffectProto, xform.Coordinates);
    }
}
