using Content.Shared.ADT.Heretic.Common;
using Content.Shared.Body.Components;
using Content.Shared.Heretic;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Systems;

namespace Content.Server.Heretic.Abilities;

public sealed partial class HereticAbilitySystem
{
    [Dependency] private readonly MovementModStatusSystem _movementMod = default!;

    protected override void SubscribeSide()
    {
        base.SubscribeSide();

        SubscribeLocalEvent<EventHereticCleave>(OnCleave);
    }

    private void OnCleave(EventHereticCleave args)
    {
        if (!TryUseAbility(args))
            return;

        args.Handled = true;

        if (!args.Target.IsValid(EntityManager))
            return;

        Spawn(args.Effect, args.Target);

        var bloodQuery = GetEntityQuery<BloodstreamComponent>();

        var hasTargets = false;
        var hasLivingTarget = false;

        var targets = Lookup.GetEntitiesInRange<MobStateComponent>(args.Target, args.Range, LookupFlags.Dynamic);
        foreach (var (target, mobState) in targets)
        {
            if (target == args.Performer)
                continue;

            var denial = new BeforeCastTouchSpellEvent(target, false);
            RaiseLocalEvent(target, denial, true);

            if (denial.Cancelled)
                continue;

            hasTargets = true;
            if (!_mobstate.IsDead(target, mobState))
            {
                hasLivingTarget = true;
                _movementMod.TryUpdateMovementSpeedModDuration(
                    target,
                    args.SlowdownEffect,
                    args.SlowdownDuration,
                    args.SlowdownModifier);
            }

            _dmg.TryChangeDamage(target, args.Damage, true, origin: args.Performer);

            if (!bloodQuery.TryComp(target, out var blood))
                continue;

            _blood.TryModifyBloodLevel((target, blood), args.BloodModifyAmount);
            _blood.TryModifyBleedAmount((target, blood), blood.MaxBleedAmount);
        }

        if (hasLivingTarget && args.SelfHealAmount > 0f)
            IHateWoundMed(args.Performer, AllDamage * -args.SelfHealAmount, null, null, null, null, null);

        if (hasTargets)
            _aud.PlayPvs(args.Sound, args.Target);
    }
}
