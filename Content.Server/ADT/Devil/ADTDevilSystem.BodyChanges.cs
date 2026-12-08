using System.Linq;
using Content.Server.Body.Components;
using Content.Server.Atmos.Components;
using Content.Shared.Damage.Components;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.ADT.Devil;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.StatusEffectNew;
using Content.Shared.Temperature;
using Content.Shared.Temperature.Components;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Devil;

public sealed partial class ADTDevilSystem
{
    [Dependency] private MovementSpeedModifierSystem _bodyMovement = default!;
    [Dependency] private SatiationSystem _bodySatiation = default!;
    [Dependency] private BodySystem _contractBody = default!;
    [Dependency] private MovementModStatusSystem _contractSpeed = default!;
    [Dependency] private StatusEffectsSystem _contractBodyStatuses = default!;

    private static readonly EntProtoId ContractWalk = "ADTDevilContractWalk";
    private static readonly EntProtoId ContractSprint = "ADTDevilContractSprint";

    private bool CanChangeBody(EntityUid target, DevilBodyChange change)
    {
        if (!HasComp<MobStateComponent>(target) || _mobState.IsDead(target))
            return false;

        return change.Kind switch
        {
            DevilBodyChangeKind.Walk or DevilBodyChangeKind.Sprint or DevilBodyChangeKind.Acceleration or
                DevilBodyChangeKind.Braking or DevilBodyChangeKind.WeightlessAcceleration => HasComp<MovementSpeedModifierComponent>(target),
            DevilBodyChangeKind.StaminaRecovery or DevilBodyChangeKind.StaminaDelay => HasComp<StaminaComponent>(target),
            DevilBodyChangeKind.Hunger => TryComp<SatiationComponent>(target, out var hungry) &&
                _bodySatiation.GetValueOrNull((target, hungry), SatiationSystem.Hunger) != null,
            DevilBodyChangeKind.Thirst => TryComp<SatiationComponent>(target, out var thirsty) &&
                _bodySatiation.GetValueOrNull((target, thirsty), SatiationSystem.Thirst) != null,
            DevilBodyChangeKind.Bleeding or DevilBodyChangeKind.Clotting or DevilBodyChangeKind.BloodRecovery => HasComp<BloodstreamComponent>(target),
            DevilBodyChangeKind.AirReserve or DevilBodyChangeKind.AirUse => HasComp<RespiratorComponent>(target),
            DevilBodyChangeKind.LowPressure or DevilBodyChangeKind.HighPressure => HasComp<BarotraumaComponent>(target),
            DevilBodyChangeKind.HeatExchange => HasComp<TemperatureComponent>(target),
            DevilBodyChangeKind.NightVision or DevilBodyChangeKind.ThermalVision or DevilBodyChangeKind.XrayVision =>
                CanApplyContractVision(target, change.Kind),
            DevilBodyChangeKind.FlashDuration => HasComp<BlindableComponent>(target),
            DevilBodyChangeKind.BluntDamage or DevilBodyChangeKind.SlashDamage or DevilBodyChangeKind.PiercingDamage or
                DevilBodyChangeKind.HeatDamage or DevilBodyChangeKind.ShockDamage or DevilBodyChangeKind.RadiationDamage or
                DevilBodyChangeKind.PoisonDamage => HasComp<DamageableComponent>(target),
            DevilBodyChangeKind.Cold or DevilBodyChangeKind.Heat => HasComp<TemperatureDamageComponent>(target),
            DevilBodyChangeKind.RestoreOrgan => _initialBody.HasInitialOrgan(target, new ProtoId<OrganCategoryPrototype>(change.Organ!)),
            _ => HasComp<RespiratorComponent>(target) && HasComp<BodyComponent>(target) &&
                _contractBody.EnumerateOrgans<LungComponent>(target).Any(),
        };
    }

    private bool ApplyBodyChange(EntityUid target, DevilBodyChange change)
    {
        if (change.Kind == DevilBodyChangeKind.RestoreOrgan)
            return RestoreContractOrgan(target, new ProtoId<OrganCategoryPrototype>(change.Organ!));

        TimeSpan? duration = change.Minutes == 0 ? null : TimeSpan.FromMinutes(change.Minutes);
        if (change.Kind is DevilBodyChangeKind.NightVision or DevilBodyChangeKind.ThermalVision or DevilBodyChangeKind.XrayVision)
            return ApplyContractVision(target, change.Kind, duration);

        if (change.Kind is DevilBodyChangeKind.Walk or DevilBodyChangeKind.Sprint)
        {
            var walk = change.Kind == DevilBodyChangeKind.Walk;
            var multiplier = 1f + change.Amount / 100f;
            return _contractBodyStatuses.TrySetStatusEffectDuration(target, walk ? ContractWalk : ContractSprint, out var status, duration) &&
                _contractSpeed.TryUpdateMovementStatus(target, status!.Value, walk ? multiplier : 1f, walk ? 1f : multiplier);
        }

        var adaptation = EnsureComp<ADTDevilBodyAdaptationComponent>(target);
        var until = _timing.CurTime + duration;
        if (DevilBodyChanges.IsModifier(change.Kind))
        {
            adaptation.Multipliers[change.Kind] = 1f + change.Amount / 100f;
            if (until is { } expires)
                adaptation.ModifierExpiry[change.Kind] = expires;
            else
                adaptation.ModifierExpiry.Remove(change.Kind);

            Dirty(target, adaptation);
            RefreshBodyModifier(target, change.Kind);
            return true;
        }

        switch (change.Kind)
        {
            case DevilBodyChangeKind.Cold:
                adaptation.Cold = change.Amount;
                adaptation.ColdUntil = until;
                break;
            case DevilBodyChangeKind.Heat:
                adaptation.Heat = change.Amount;
                adaptation.HeatUntil = until;
                break;
            default:
                adaptation.Breathing = change.Kind;
                adaptation.BreathingUntil = until;
                break;
        }
        return true;
    }

    private TimeSpan _nextBodyModifierCheck;

    private void UpdateBodyModifiers(TimeSpan now)
    {
        if (now < _nextBodyModifierCheck)
            return;

        _nextBodyModifierCheck = now + TimeSpan.FromSeconds(1);
        UpdateContractVision(now);
        var query = EntityQueryEnumerator<ADTDevilBodyAdaptationComponent>();
        while (query.MoveNext(out var uid, out var body))
        {
            if (body.ModifierExpiry.Count == 0)
                continue;

            foreach (var (kind, expiry) in body.ModifierExpiry)
            {
                if (expiry > now)
                    continue;

                body.ModifierExpiry.Remove(kind);
                body.Multipliers.Remove(kind);
                RefreshBodyModifier(uid, kind);
                Dirty(uid, body);
            }
        }
    }

    private void RefreshBodyModifier(EntityUid uid, DevilBodyChangeKind kind)
    {
        switch (kind)
        {
            case DevilBodyChangeKind.Acceleration:
            case DevilBodyChangeKind.Braking:
                _bodyMovement.RefreshFrictionModifiers(uid);
                break;
            case DevilBodyChangeKind.WeightlessAcceleration:
                _bodyMovement.RefreshWeightlessModifiers(uid);
                break;
            case DevilBodyChangeKind.Hunger:
                if (TryComp<SatiationComponent>(uid, out var hungry))
                    _bodySatiation.ModifyValue((uid, hungry), SatiationSystem.Hunger, 0);
                break;
            case DevilBodyChangeKind.Thirst:
                if (TryComp<SatiationComponent>(uid, out var thirsty))
                    _bodySatiation.ModifyValue((uid, thirsty), SatiationSystem.Thirst, 0);
                break;
        }
    }

    private void OnContractTemperature(Entity<ADTDevilBodyAdaptationComponent> ent, ref TemperatureThresholdsEvent args)
    {
        var coldDelta = ent.Comp.ColdUntil is not { } cold || cold > _timing.CurTime ? ent.Comp.Cold : 0;
        var heatDelta = ent.Comp.HeatUntil is not { } heat || heat > _timing.CurTime ? ent.Comp.Heat : 0;
        if (coldDelta == 0 && heatDelta == 0)
            return;

        var coldThreshold = Math.Max(1f, args.Cold + coldDelta);
        var heatThreshold = Math.Max(2f, args.Heat + heatDelta);
        if (coldThreshold >= heatThreshold)
        {
            if (heatDelta == 0)
                coldThreshold = heatThreshold - 1f;
            else if (coldDelta == 0)
                heatThreshold = coldThreshold + 1f;
            else
            {
                var midpoint = (coldThreshold + heatThreshold) / 2f;
                coldThreshold = midpoint - 0.5f;
                heatThreshold = midpoint + 0.5f;
            }
        }

        args.Cold = coldThreshold;
        args.Heat = heatThreshold;
    }
}
