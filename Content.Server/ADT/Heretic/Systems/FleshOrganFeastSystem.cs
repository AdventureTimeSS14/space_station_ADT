using Content.Shared.ADT.Heretic.Systems;
using Content.Shared.Body;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Heretic;
using Content.Shared.Medical;
using Content.Shared.Mind.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Nutrition;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;

namespace Content.Server.ADT.Heretic.Systems;

public sealed partial class FleshOrganFeastSystem : EntitySystem
{
    [Dependency] private readonly SharedHereticSystem _heretic = default!;
    [Dependency] private readonly DamageableSystem _damage = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly StatusEffectsSystem _status = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MindContainerComponent, IngestingEvent>(OnIngesting);
        SubscribeLocalEvent<MindContainerComponent, TryVomitEvent>(OnTryVomit);
        SubscribeLocalEvent<OrganComponent, IngestedEvent>(OnOrganEaten);
    }

    private void OnIngesting(Entity<MindContainerComponent> ent, ref IngestingEvent args)
    {
        if (!_heretic.TryGetHereticComponent(ent, out var heretic, out _) || heretic.CurrentPath != "Flesh")
            return;

        if (!HasComp<OrganComponent>(args.Food))
            return;

        args.Split.RemoveReagent("UncookedAnimalProteins", args.Split.GetTotalPrototypeQuantity("UncookedAnimalProteins"));
        args.Split.RemoveReagent("GreyMatter", args.Split.GetTotalPrototypeQuantity("GreyMatter"));
        args.Split.RemoveReagent("Toxin", args.Split.GetTotalPrototypeQuantity("Toxin"));
        args.Split.RemoveReagent("Poison", args.Split.GetTotalPrototypeQuantity("Poison"));
    }

    private void OnTryVomit(Entity<MindContainerComponent> ent, ref TryVomitEvent args)
    {
        if (args.Forced || !_heretic.TryGetHereticComponent(ent, out var heretic, out _) || heretic.CurrentPath != "Flesh")
            return;

        args.Handled = false;
    }

    private void OnOrganEaten(Entity<OrganComponent> ent, ref IngestedEvent args)
    {
        var eater = args.User;
        if (!_heretic.TryGetHereticComponent(eater, out var heretic, out _))
            return;
        if (heretic.CurrentPath != "Flesh")
            return;
        if (!TryComp<DamageableComponent>(eater, out var damageable))
            return;

        var healable = FixedPoint2.Zero;
        foreach (var (_, amount) in damageable.Damage.DamageDict)
        {
            if (amount > FixedPoint2.Zero)
                healable += amount;
        }

        var sideHeal = new DamageSpecifier();
        if (healable > FixedPoint2.Zero)
        {
            var budget = FixedPoint2.New(15f);
            var scale = Math.Min(1f, budget.Float() / healable.Float());
            var heal = new DamageSpecifier();
            foreach (var (type, amount) in damageable.Damage.DamageDict)
            {
                if (amount > FixedPoint2.Zero)
                {
                    heal.DamageDict[type] = amount * -scale;
                    if (type == "Poison" || type == "Caustic" || type == "Cellular")
                        sideHeal.DamageDict[type] = -amount;
                }
            }

            _damage.TryChangeDamage(eater, heal, true);
        }

        if (sideHeal.DamageDict.Count > 0)
            _damage.TryChangeDamage(eater, sideHeal, true);

        _status.TryRemoveStatusEffect(eater, MovementModStatusSystem.VomitingSlowdown);

        _popup.PopupEntity(Loc.GetString("heretic-flesh-eat-organ"), eater, eater);
    }
}
