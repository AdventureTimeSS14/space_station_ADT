using Content.Shared.ADT.IPC;
using Content.Shared.Damage.Events;
using Content.Shared.Damage.Systems;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared.ADT.Training;

public sealed class TrainingProgressSystem : EntitySystem
{
    private static readonly EntProtoId TrainingBoostEffect = "ADTStatusEffectTrainingBoost";
    private const float TrainingBoostMultiplier = 3f;

    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStaminaSystem _stamina = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<TrainingProgressComponent, MeleeHitEvent>(OnMeleeHit);
        SubscribeLocalEvent<TrainingProgressComponent, RefreshStaminaCritThresholdEvent>(OnRefreshCritThreshold);
    }

    public void AddTrainingProgress(EntityUid performer, EntityUid equipment)
    {
        if (!performer.Valid || TerminatingOrDeleted(performer))
            return;

        if (HasComp<SiliconComponent>(performer))
            return;

        if (!TryComp<TrainingEquipmentComponent>(equipment, out var settings))
            return;

        var now = _timing.CurTime;
        var training = EnsureComp<TrainingProgressComponent>(performer);

        var credit = training.LastTraining == TimeSpan.Zero
            ? settings.FirstActionCredit
            : now - training.LastTraining;

        if (credit > settings.MaxCreditPerAction)
            credit = settings.MaxCreditPerAction;

        if (credit < TimeSpan.Zero)
            credit = TimeSpan.Zero;

        if (_statusEffects.HasStatusEffect(performer, TrainingBoostEffect))
            credit *= TrainingBoostMultiplier;

        training.LastTraining = now;
        training.TrainedTime += credit;

        ApplyTier(performer, training, GetAvailableTier(performer, training.TrainedTime));
        Dirty(performer, training);
    }

    public void RefreshTier(Entity<TrainingProgressComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return;

        if (ApplyTier(ent.Owner, ent.Comp, GetAvailableTier(ent.Owner, ent.Comp.TrainedTime)))
            Dirty(ent.Owner, ent.Comp);
    }

    public int GetAvailableTier(EntityUid uid, TimeSpan trainedTime)
    {
        var tier = 0;
        foreach (var t in TrainingTiers.All)
        {
            if (trainedTime < t.Time || t.Condition?.Invoke(EntityManager, uid) == false)
                break;

            tier++;
        }

        return tier;
    }

    public float GetPullDensityReduction(EntityUid uid)
    {
        return TryComp<TrainingProgressComponent>(uid, out var training) ? training.PullDensityReduction : 0f;
    }

    private bool ApplyTier(EntityUid uid, TrainingProgressComponent training, int tier)
    {
        if (tier == training.Tier)
            return false;

        var increased = tier > training.Tier;
        var reached = tier > 0 ? TrainingTiers.All[tier - 1] : null;

        training.Tier = tier;
        training.StaminaBonus = reached?.StaminaBonus ?? 0f;
        training.UnarmedDamageBonus = reached?.UnarmedDamageBonus ?? 0f;
        training.PullDensityReduction = reached?.PullDensityReduction ?? 0f;

        _stamina.RefreshStaminaCritThreshold(uid);

        if (increased)
            _popup.PopupEntity(Loc.GetString("barbell-bench-strength-increased"), uid, uid, PopupType.Medium);

        return true;
    }

    private void OnRefreshCritThreshold(Entity<TrainingProgressComponent> ent, ref RefreshStaminaCritThresholdEvent args)
    {
        args.ThresholdValue *= 1f + ent.Comp.StaminaBonus;
    }

    private void OnMeleeHit(Entity<TrainingProgressComponent> ent, ref MeleeHitEvent args)
    {
        if (!args.IsHit || args.Weapon != args.User || args.User != ent.Owner)
            return;

        if (ent.Comp.UnarmedDamageBonus <= 0f)
            return;

        args.BonusDamage += args.BaseDamage * ent.Comp.UnarmedDamageBonus;
    }
}
