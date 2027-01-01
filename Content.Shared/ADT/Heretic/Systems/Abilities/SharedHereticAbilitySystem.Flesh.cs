using Content.Shared.ADT.Body.Bones;
using Content.Shared.ADT.Body.OrganHealth;
using Content.Shared.ADT.Heretic.Components;
using Content.Shared.Damage;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.Heretic;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Components;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Nutrition.Prototypes;

namespace Content.Shared.ADT.Heretic.Systems.Abilities;

public abstract partial class SharedHereticAbilitySystem
{
    [Dependency] private SatiationSystem _satiation = default!;
    [Dependency] private OrganHealthSystem _organHealth = default!;
    [Dependency] private SharedADTBoneSystem _bones = default!;

    private static readonly SatiationValue StarvingThreshold = "Starving";
    private static readonly SatiationValue ParchedThreshold = "Parched";

    protected virtual void SubscribeFlesh()
    {
        SubscribeLocalEvent<EventHereticFleshSurgery>(OnFleshSurgery);
        // ADT: instant cast now, kept for stale do-afters after hotreload
        SubscribeLocalEvent<EventHereticFleshSurgeryDoAfter>(OnFleshSurgeryDoAfter);

        SubscribeLocalEvent<FleshPassiveComponent, ImmuneToPoisonDamageEvent>(OnPoisonImmune);

        // ADT: instant touch-spell, no DoAfter
        SubscribeLocalEvent<FleshSurgeryComponent, AfterInteractEvent>(OnAfterInteract);
    }

    private void OnPoisonImmune(Entity<FleshPassiveComponent> ent, ref ImmuneToPoisonDamageEvent args)
    {
        args.Immune = true;
    }

    private void OnAfterInteract(Entity<FleshSurgeryComponent> ent, ref AfterInteractEvent args)
    {
        // ADT: instant, no DoAfter; self-cast allowed (heals the heretic)
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        if (!HasComp<MobStateComponent>(target))
            return;

        args.Handled = true;

        // ally = self, any heretic, or ghoul
        if (target == args.User || Heretic.IsHereticOrGhoul(target))
        {
            // 50 physical damage total (Blunt+Slash+Piercing)
            var heal = new DamageSpecifier();
            heal.DamageDict["Blunt"] = FixedPoint2.New(-20);
            heal.DamageDict["Slash"] = FixedPoint2.New(-20);
            heal.DamageDict["Piercing"] = FixedPoint2.New(-10);
            IHateWoundMed(target, heal, null, null, null, null, null);
            HealOrgansAndBones(target, ent.Comp.OrganHeal);
            if (target != args.User)
                HealOrgansAndBones(args.User, ent.Comp.OrganHeal);
        }
        else
        {
            // enemy: 50 blunt + near-starving
            var dmg = new DamageSpecifier();
            dmg.DamageDict["Blunt"] = FixedPoint2.New(50);
            _dmg.TryChangeDamage(target, dmg, origin: args.User);

            // hunger/thirst dropped near-critical, not instant death
            if (TryComp(target, out SatiationComponent? satiation))
            {
                _satiation.SetValue((target, satiation), SatiationSystem.Hunger, StarvingThreshold);
                _satiation.SetValue((target, satiation), SatiationSystem.Thirst, ParchedThreshold);
            }
        }

        InvokeTouchSpell<FleshSurgeryComponent>((ent.Owner, ent.Comp), args.User);
    }

    private void HealOrgansAndBones(EntityUid target, float organHeal)
    {
        if (organHeal > 0f)
        {
            foreach (var organ in _body.EnumerateOrgans<OrganHealthComponent>(target))
            {
                _organHealth.ChangeDamage((organ.Owner, organ.Comp2), -organHeal);
            }
        }

        _bones.MendAll(target);
    }

    private void OnFleshSurgery(EventHereticFleshSurgery args)
    {
        var touch = GetTouchSpell<EventHereticFleshSurgery, FleshSurgeryComponent>(args.Performer, ref args);
        if (touch == null)
            return;

        EnsureComp<FleshSurgeryComponent>(touch.Value).Action = args.Action.Owner;
    }

    private void OnFleshSurgeryDoAfter(EventHereticFleshSurgeryDoAfter args)
    {
        // ADT: kept for old do-afters, new logic is instant
        if (args.Cancelled || args.Target == null)
            return;

        if (!TryComp(args.Used, out FleshSurgeryComponent? surgery))
            return;

        InvokeTouchSpell<FleshSurgeryComponent>((args.Used.Value, surgery), args.User);
        IHateWoundMed(args.Target.Value, null, null, null, null, null, null);
        args.Handled = true;
    }
}
