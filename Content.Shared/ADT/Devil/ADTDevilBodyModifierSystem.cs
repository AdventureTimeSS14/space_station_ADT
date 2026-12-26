using Content.Shared.ADT.Nutrition;
using Content.Shared.Body.Events;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Movement.Systems;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Temperature;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Devil;

public sealed class ADTDevilBodyModifierSystem : EntitySystem
{
    private static readonly (ProtoId<DamageTypePrototype> Damage, DevilBodyChangeKind Kind)[] DamageKinds =
    {
        ("Blunt", DevilBodyChangeKind.BluntDamage),
        ("Slash", DevilBodyChangeKind.SlashDamage),
        ("Piercing", DevilBodyChangeKind.PiercingDamage),
        ("Heat", DevilBodyChangeKind.HeatDamage),
        ("Shock", DevilBodyChangeKind.ShockDamage),
        ("Radiation", DevilBodyChangeKind.RadiationDamage),
        ("Poison", DevilBodyChangeKind.PoisonDamage),
    };

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTDevilBodyAdaptationComponent, RefreshFrictionModifiersEvent>(OnFriction);
        SubscribeLocalEvent<ADTDevilBodyAdaptationComponent, RefreshWeightlessModifiersEvent>(OnWeightless);
        SubscribeLocalEvent<ADTDevilBodyAdaptationComponent, ADTSatiationRateModifyEvent>(OnSatiation);
        SubscribeLocalEvent<ADTDevilBodyAdaptationComponent, BleedModifierEvent>(OnBleeding);
        SubscribeLocalEvent<ADTDevilBodyAdaptationComponent, BeforeHeatExchangeEvent>(OnHeatExchange);
        SubscribeLocalEvent<ADTDevilBodyAdaptationComponent, DamageModifyEvent>(OnDamage);
    }

    private static float Get(ADTDevilBodyAdaptationComponent adaptation, DevilBodyChangeKind kind)
    {
        return adaptation.Multipliers.GetValueOrDefault(kind, 1f);
    }

    private static void OnFriction(Entity<ADTDevilBodyAdaptationComponent> ent, ref RefreshFrictionModifiersEvent args)
    {
        args.ModifyAcceleration(Get(ent.Comp, DevilBodyChangeKind.Acceleration));
        args.ModifyFriction(1f, Get(ent.Comp, DevilBodyChangeKind.Braking));
    }

    private static void OnWeightless(Entity<ADTDevilBodyAdaptationComponent> ent, ref RefreshWeightlessModifiersEvent args)
    {
        args.ModifyAcceleration(Get(ent.Comp, DevilBodyChangeKind.WeightlessAcceleration), 1f);
    }

    private static void OnSatiation(Entity<ADTDevilBodyAdaptationComponent> ent, ref ADTSatiationRateModifyEvent args)
    {
        if (args.Type == SatiationSystem.Hunger)
            args.Multiplier *= Get(ent.Comp, DevilBodyChangeKind.Hunger);
        else if (args.Type == SatiationSystem.Thirst)
            args.Multiplier *= Get(ent.Comp, DevilBodyChangeKind.Thirst);
    }

    private static void OnBleeding(Entity<ADTDevilBodyAdaptationComponent> ent, ref BleedModifierEvent args)
    {
        args.BleedAmount *= Get(ent.Comp, DevilBodyChangeKind.Bleeding);
        args.BleedReductionAmount *= Get(ent.Comp, DevilBodyChangeKind.Clotting);
    }

    private static void OnHeatExchange(Entity<ADTDevilBodyAdaptationComponent> ent, ref BeforeHeatExchangeEvent args)
    {
        args.HeatTransferModifier *= Get(ent.Comp, DevilBodyChangeKind.HeatExchange);
    }

    private static void OnDamage(Entity<ADTDevilBodyAdaptationComponent> ent, ref DamageModifyEvent args)
    {
        DamageSpecifier? adjusted = null;
        foreach (var (type, kind) in DamageKinds)
        {
            if (!ent.Comp.Multipliers.TryGetValue(kind, out var multiplier)
                || !args.Damage.DamageDict.TryGetValue(type, out var value)
                || value <= FixedPoint2.Zero)
            {
                continue;
            }

            adjusted ??= new DamageSpecifier(args.Damage);
            adjusted.DamageDict[type] = value * multiplier;
        }

        if (adjusted != null)
            args.Damage = adjusted;
    }
}
