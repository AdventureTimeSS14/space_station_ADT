using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Shared.Armor;
using Content.Shared.Damage;
using Content.Shared.Damage.Events;
using Content.Shared.Inventory;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Mobs.Components;
using Content.Shared.Projectiles;

namespace Content.Shared.ADT.ArmorPenetration;

public sealed partial class ArmorPenetrationSystem : EntitySystem
{
    [Dependency] private InventorySystem _inventory = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ArmorPenetrationComponent, MeleeHitEvent>(OnMeleeHit);
        SubscribeLocalEvent<ArmorPenetrationComponent, DamageExamineEvent>(OnDamageExamine, after: [typeof(SharedMeleeWeaponSystem)]);
        SubscribeLocalEvent<ArmorPenetrationComponent, ProjectileHitEvent>(OnProjectileHit);
    }

    private void OnDamageExamine(Entity<ArmorPenetrationComponent> ent, ref DamageExamineEvent args)
    {
        var penetration = MathF.Round(Math.Clamp(ent.Comp.Penetration, 0f, 1f) * 100f);
        if (penetration <= 0f)
            return;

        if (!args.Message.IsEmpty)
            args.Message.PushNewline();

        args.Message.AddMarkupOrThrow(Loc.GetString("armor-penetration-examine", ("penetration", penetration)));

        if (ent.Comp.HeavyPenetration is not { } heavy)
            return;

        var heavyPenetration = MathF.Round(Math.Clamp(heavy, 0f, 1f) * 100f);
        if (heavyPenetration == penetration)
            return;

        args.Message.PushNewline();
        args.Message.AddMarkupOrThrow(Loc.GetString("armor-penetration-heavy-examine", ("penetration", heavyPenetration)));
    }

    private void OnMeleeHit(Entity<ArmorPenetrationComponent> ent, ref MeleeHitEvent args)
    {
        if (!args.IsHit || args.HitEntities.Count == 0)
            return;

        var target = args.HitEntities.FirstOrDefault(uid => HasComp<MobStateComponent>(uid));
        if (target == default)
            return;

        var penetration = args.Iswide && ent.Comp.HeavyPenetration is { } heavy
            ? heavy
            : ent.Comp.Penetration;

        if (TryGetCompensator(penetration, target, out var compensator))
            args.ModifiersList.Add(compensator);
    }

    private void OnProjectileHit(Entity<ArmorPenetrationComponent> ent, ref ProjectileHitEvent args)
    {
        if (!TryGetArmorCompensator(args.Target, ent.Comp.Penetration, out var compensator))
            return;

        args.Damage = DamageSpecifier.ApplyModifierSet(args.Damage, compensator);
    }

    public DamageSpecifier ApplyPenetration(EntityUid target, DamageSpecifier damage, float penetration)
    {
        if (!HasComp<MobStateComponent>(target) || !TryGetArmorCompensator(target, penetration, out var compensator))
            return damage;

        return DamageSpecifier.ApplyModifierSet(damage, compensator);
    }

    public bool TryGetCompensator(float rawPenetration, EntityUid target, [NotNullWhen(true)] out DamageModifierSet? compensator)
        => TryGetArmorCompensator(target, rawPenetration, out compensator);

    public bool TryGetArmorCompensator(EntityUid target, float penetration, [NotNullWhen(true)] out DamageModifierSet? compensator)
    {
        compensator = new();

        penetration = Math.Clamp(penetration, 0f, 1f);
        if (penetration <= 0f)
            return false;

        if (!TryComp<InventoryComponent>(target, out var inventory))
            return false;

        var query = new CoefficientQueryEvent(~SlotFlags.POCKET);
        _inventory.RelayEvent((target, inventory), query);

        if (query.DamageModifiers.Coefficients.Count == 0)
            return false;

        foreach (var (damageType, c) in query.DamageModifiers.Coefficients)
        {
            if (c <= 0f || c >= 1f)
                continue;

            var multiplier = (c + penetration * (1f - c)) / c;
            compensator.Coefficients[damageType] = multiplier;
        }

        return compensator.Coefficients.Count > 0;
    }
}
