// SPDX-FileCopyrightText: 2021-2026 Corvax
// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using Content.Shared.ADT.Vampire.Components;
using Content.Shared.Bible.Components;
using Content.Shared.Chat.Prototypes;
using Content.Shared.Coordinates;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Ensnaring;
using Content.Shared.Flash;
using Content.Shared.Flash.Components;
using Content.Shared.Humanoid;
using Content.Shared.Mobs;
using Content.Shared.Popups;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Stunnable;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Vampire;

public abstract partial class SharedVampireSystem
{
    [Dependency] private SharedEnsnareableSystem _ensnareable = default!;
    [Dependency] private SharedFlashSystem _flash = default!;
    [Dependency] private SharedStaminaSystem _stamina = default!;

    private void InitializeBasic()
    {
        SubscribeLocalEvent<VampireComponent, VampireSelectClassActionEvent>(OnSelectClassAction);
        SubscribeLocalEvent<VampireComponent, VampireRejuvenateActionEvent>(OnRejuvenate);
        SubscribeLocalEvent<VampireComponent, VampireGlareActionEvent>(OnGlare);
    }

    private void OnSelectClassAction(Entity<VampireComponent> ent, ref VampireSelectClassActionEvent args)
    {
        if (args.Handled || HasComp<VampireInferiorComponent>(ent) || ent.Comp.Class != null)
            return;

        if (ent.Comp.Vitae < ent.Comp.ClassSelectionVitae)
        {
            Popup.PopupEntity(Loc.GetString("vampire-select-class-not-enough-vitae",
                ("amount", ent.Comp.ClassSelectionVitae)), ent, ent, PopupType.SmallCaution);
            return;
        }

        Ui.TryToggleUi(ent.Owner, VampireUiKey.ClassSelection, args.Performer);
        args.Handled = true;
    }

    private void OnRejuvenate(Entity<VampireComponent> ent, ref VampireRejuvenateActionEvent args)
    {
        if (args.Handled)
            return;

        if (MobState.IsDead(args.Performer))
        {
            Popup.PopupEntity(Loc.GetString("vampire-heal-dead"), args.Performer, args.Performer, PopupType.MediumCaution);
            return;
        }

        Status.TryRemoveStatusEffect(args.Performer, SharedStunSystem.StunId);
        Stun.ForceStandUp(args.Performer);
        ResetStamina(args.Performer);
        _ensnareable.ForceFreeAll(args.Performer);

        if (!args.NoHeal && (args.Advanced || ent.Comp.Vitae >= args.HealRequiredVitae))
        {
            var heal = EnsureComp<VampireHealOverTimeComponent>(args.Performer);
            heal.Origin = ent;
            heal.Remaining = args.Repeats;
            heal.Interval = args.TimeInterval;
            heal.NextTick = Timing.CurTime;
            heal.Heal = args.Heal;
            heal.HealGroups = args.HealGroups;
            heal.ScaleWithDamage = args.Advanced;
            heal.Multiplier = 1f + (TryComp<BestiaComponent>(ent, out var bestia) ? Scale(ent, bestia.HealingBonus) / 100f : 0f);
            heal.Effect = args.HealEffect;
        }

        if (args.Effect is { } effect)
            PredictedSpawnAttachedTo(effect, args.Performer.ToCoordinates());

        Popup.PopupEntity(Loc.GetString("vampire-rejuvenate-used"), args.Performer, args.Performer, PopupType.Small);
        args.Handled = true;
    }

    protected void ResetStamina(EntityUid uid)
    {
        if (!TryComp<StaminaComponent>(uid, out var stamina))
            return;

        _stamina.ExitStamCrit(uid, stamina);
        _stamina.TakeStaminaDamage(uid, -stamina.StaminaDamage, stamina, visual: false, ignoreResist: true);
    }

    private void OnGlare(Entity<VampireComponent> ent, ref VampireGlareActionEvent args)
    {
        if (args.Handled)
            return;

        var area = GetClass(ent.Comp) is { AreaGlare: true }
            || TryComp<VampireDiablerieComponent>(ent, out var diablerie) && diablerie.DiablerieLevel >= 4;

        if (area)
        {
            foreach (var victim in Lookup.GetEntitiesInRange<HumanoidProfileComponent>(Transform(ent).Coordinates, args.AreaRange))
            {
                if (victim.Owner == ent.Owner || HasComp<ThrallComponent>(victim.Owner))
                    continue;

                TryGlare(ent, victim.Owner, true, args.MutedStatusEffect, args.Effect);
            }

            args.Handled = true;
        }
        else if (TryGlare(ent, args.Target, false, args.MutedStatusEffect, args.Effect))
        {
            args.Handled = true;
        }
        else
        {
            Popup.PopupClient(Loc.GetString("vampire-glare-failed"), ent, ent, PopupType.SmallCaution);
        }

        if (args.Handled && args.CasterEffect is { } casterEffect)
            PredictedSpawnAttachedTo(casterEffect, args.Performer.ToCoordinates());
    }

    private bool TryGlare(Entity<VampireComponent> ent, EntityUid target, bool area, EntProtoId mutedEffect, EntProtoId? effect)
    {
        if (HasComp<VampireComponent>(target)
            || HasComp<FlashImmunityComponent>(target) && !HasComp<BorgChassisComponent>(target))
            return false;

        if (HasComp<BibleUserComponent>(target) && !HasTruePower(ent))
        {
            if (!area && TryComp<VampireWeaknessComponent>(ent, out var weakness))
            {
                Stun.TryUpdateParalyzeDuration(ent.Owner, TimeSpan.FromSeconds(5));
                Chat.TryEmoteWithoutChat(ent.Owner, ProtoMan.Index(weakness.HolyScreamEmote), true);
                Damage.TryChangeDamage(ent.Owner, weakness.HolyDamage);
            }

            return false;
        }

        var ev = new FlashAttemptEvent(target, ent.Owner, null);
        RaiseLocalEvent(target, ref ev, true);
        if (ev.Cancelled && (!TryComp<VampireDiablerieComponent>(ent, out var diablerie) || diablerie.DiablerieLevel < 2))
            return false;

        Stun.TryUpdateParalyzeDuration(target, TimeSpan.FromSeconds(4));
        _flash.Flash(target, ent.Owner, null, TimeSpan.FromSeconds(3), 0.8f, displayPopup: false);
        Status.TryAddStatusEffectDuration(target, mutedEffect, TimeSpan.FromSeconds(8));
        if (effect is { } effectPrototype)
            PredictedSpawnAttachedTo(effectPrototype, target.ToCoordinates());

        return true;
    }

    private void UpdateHealOverTime()
    {
        var now = Timing.CurTime;
        var query = EntityQueryEnumerator<VampireHealOverTimeComponent>();
        while (query.MoveNext(out var uid, out var heal))
        {
            if (now < heal.NextTick)
                continue;

            if (heal.Remaining <= 0 || MobState.IsDead(uid))
            {
                RemCompDeferred<VampireHealOverTimeComponent>(uid);
                continue;
            }

            heal.Remaining--;
            heal.NextTick = now + heal.Interval;

            var multiplier = heal.Multiplier;
            if (heal.ScaleWithDamage)
                multiplier *= GetScaledHealModifier(uid);

            GroupHeal.Heal(uid, heal.Heal, heal.HealGroups, multiplier, origin: heal.Origin);
            if (heal.Effect is { } effect)
                PredictedSpawnAttachedTo(effect, uid.ToCoordinates());
        }
    }

    protected float GetScaledHealModifier(EntityUid uid)
    {
        if (!MobThreshold.TryGetThresholdForState(uid, Content.Shared.Mobs.MobState.Dead, out var threshold) || threshold is not { } deadThreshold)
            return 1f;

        if (!TryComp<DamageableComponent>(uid, out var damageable))
            return 1f;

        var damage = damageable.Damage;
        var total = damage.GetTotal().Float();
        var max = deadThreshold.Float();
        var percent = max > 0 ? total / max * 100 : 0;
        return Math.Clamp(percent / 20f, 1f, 5f);
    }
}
