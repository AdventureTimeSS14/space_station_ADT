using Content.Shared.ADT.Heretic.Components;
using Content.Shared.ADT.Heretic.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Humanoid;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Weapons.Melee.Events;

namespace Content.Server.ADT.Heretic.EntitySystems;

public sealed class EnvyKnifeSystem : EntitySystem
{
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly MobThresholdSystem _thresholds = default!;
    [Dependency] private readonly SharedHereticSystem _heretic = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<EnvyKnifeComponent, MeleeHitEvent>(OnMeleeHit);
    }

    private void OnMeleeHit(Entity<EnvyKnifeComponent> ent, ref MeleeHitEvent args)
    {
        if (!args.IsHit || args.HitEntities.Count == 0)
            return;

        if (!_heretic.TryGetHereticComponent(args.User, out _, out _))
            return;

        if (!TryComp<MobThresholdsComponent>(args.User, out var userThresholds)
            || !_thresholds.TryGetThresholdForState(args.User, MobState.Critical, out var userCrit, userThresholds))
        {
            return;
        }

        var drain = ent.Comp.DrainAmount;
        if (drain <= FixedPoint2.Zero)
            return;

        foreach (var hit in args.HitEntities)
        {
            if (hit == args.User)
                continue;

            if (!HasComp<HumanoidProfileComponent>(hit))
                continue;

            if (!TryComp<MobStateComponent>(hit, out var victimState) || _mobState.IsDead(hit, victimState))
                continue;

            if (!TryComp<MobThresholdsComponent>(hit, out var victimThresholds)
                || !_thresholds.TryGetThresholdForState(hit, MobState.Critical, out var victimCrit, victimThresholds))
            {
                continue;
            }

            var minVictimCrit = _thresholds.TryGetThresholdForState(hit, MobState.SoftCritical, out var victimSoftCrit, victimThresholds)
                ? victimSoftCrit.Value + FixedPoint2.New(1)
                : FixedPoint2.New(1);

            if (victimCrit.Value - drain < minVictimCrit)
                continue;

            if (_thresholds.TryGetThresholdForState(args.User, MobState.Dead, out var userDead, userThresholds)
                && userCrit.Value + drain >= userDead.Value)
            {
                continue;
            }

            _thresholds.SetMobStateThreshold(hit, victimCrit.Value - drain, MobState.Critical, victimThresholds);
            _thresholds.SetMobStateThreshold(args.User, userCrit.Value + drain, MobState.Critical, userThresholds);
            break;
        }
    }
}
