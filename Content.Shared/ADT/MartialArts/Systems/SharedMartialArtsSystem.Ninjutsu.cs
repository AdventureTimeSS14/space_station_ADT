// SPDX-FileCopyrightText: 2025 Aviu00 <93730715+Aviu00@users.noreply.github.com>
// SPDX-FileCopyrightText: 2025 Aviu00 <aviu00@protonmail.com>
// SPDX-FileCopyrightText: 2025 GoobBot <uristmchands@proton.me>
// SPDX-FileCopyrightText: 2025 gluesniffler <159397573+gluesniffler@users.noreply.github.com>
// SPDX-FileCopyrightText: 2025 gluesniffler <linebarrelerenthusiast@gmail.com>
// SPDX-FileCopyrightText: 2025 pheenty <fedorlukin2006@gmail.com>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using System.Diagnostics.CodeAnalysis;
using Content.Shared.ADT.MartialArts;
using Content.Shared.Alert;
using Content.Shared.Damage;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.Interaction.Events;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Speech.Muting;
using Content.Shared.StatusEffect;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.MartialArts;

public abstract partial class SharedMartialArtsSystem
{
    public static ProtoId<AlertCategoryPrototype> NinjutsuAlertCategory = "Ninjutsu";

    private void InitializeNinjutsu()
    {
        SubscribeLocalEvent<CanPerformComboComponent, BiteTheDustPerformedEvent>(OnBiteTheDust);
        SubscribeLocalEvent<CanPerformComboComponent, ThrowOverShoulderPerformedEvent>(OnThrowOverShoulder);
        SubscribeLocalEvent<CanPerformComboComponent, NinjutsuSleeperHoldPerformedEvent>(OnNinjutsuSleeperHold);
        SubscribeLocalEvent<CanPerformComboComponent, NinjutsuYinYangPerformedEvent>(OnNinjutsuYinYang);

        SubscribeLocalEvent<GrantNinjutsuComponent, UseInHandEvent>(OnGrantCQCUse);

        SubscribeLocalEvent<ThrownEvent>(OnThrow);
        SubscribeLocalEvent<MobStateChangedEvent>(OnMobStateChanged);

        SubscribeLocalEvent<NinjutsuSneakAttackComponent, SelfBeforeGunShotEvent>(OnBeforeGunShot);
        SubscribeLocalEvent<NinjutsuSneakAttackComponent, AfterComboCheckEvent>(OnNinjutsuAttackPerformed);

        SubscribeLocalEvent<NinjutsuSneakAttackComponent, ComponentInit>(OnSneakAttackInit);
        SubscribeLocalEvent<NinjutsuSneakAttackComponent, ComponentRemove>(OnSneakAttackRemove);
        SubscribeLocalEvent<NinjutsuSneakAttackComponent, StatusEffectEndedEvent>(OnAlertEffectEnded);
    }

    private void OnBeforeGunShot(Entity<NinjutsuSneakAttackComponent> ent, ref SelfBeforeGunShotEvent args)
    {
        ResetDebuff(ent);
    }

    private void OnAlertEffectEnded(Entity<NinjutsuSneakAttackComponent> ent, ref StatusEffectEndedEvent args)
    {
        if (args.Key == "LossOfSurprise")
            _alerts.ShowAlert(ent.Owner, ent.Comp.Alert);
    }

    private void OnSneakAttackRemove(Entity<NinjutsuSneakAttackComponent> ent, ref ComponentRemove args)
    {
        if (TerminatingOrDeleted(ent))
            return;

        _alerts.ClearAlertCategory(ent.Owner, NinjutsuAlertCategory);
    }

    private void OnSneakAttackInit(Entity<NinjutsuSneakAttackComponent> ent, ref ComponentInit args)
    {
        _alerts.ShowAlert(ent.Owner, ent.Comp.Alert);
    }

    private void OnMobStateChanged(MobStateChangedEvent ev)
    {
        if (!TryComp(ev.Origin, out MartialArtsKnowledgeComponent? knowledge) ||
            knowledge.MartialArtsForm != MartialArtsForms.Ninjutsu)
            return;

        if (ev.NewMobState != MobState.Dead)
            return;

        ApplyMultiplier(ev.Origin.Value, 1.2f, 0f, TimeSpan.FromSeconds(3), MartialArtModifierType.MoveSpeed);
        _modifier.RefreshMovementSpeedModifiers(ev.Origin.Value);
    }

    private void OnThrow(ref ThrownEvent ev)
    {
        if (HasComp<NinjutsuSneakAttackComponent>(ev.User))
            ResetDebuff(ev.User.Value);
    }

    private void OnNinjutsuHug(EntityUid ent, EntityUid target)
    {
        if (!TryComp(ent, out NinjutsuSneakAttackComponent? sneakAttack))
            return;

        if (HasComp<NinjutsuLossOfSurpriseComponent>(ent))
        {
            _popupSystem.PopupEntity(Loc.GetString("ninjutsu-fail-loss-of-surprise"), ent, ent);
            ResetDebuff(ent);
            return;
        }

        ResetDebuff(ent);

        if (_standingState.IsDown(target))
        {
            _popupSystem.PopupEntity(Loc.GetString("martial-arts-fail-target-down"), ent, ent);
            return;
        }

        var (slowdownTime, muteTime) = (sneakAttack.TakedownSlowdownTime, sneakAttack.TakedownMuteTime);
        if (_backstab.TryBackstab(target, ent, Angle.FromDegrees(45d), true, false, false))
        {
            slowdownTime *= sneakAttack.TakedownBackstabMultiplier;
            muteTime *= sneakAttack.TakedownBackstabMultiplier;
        }

        var modifier = sneakAttack.TakedownSpeedModifier;
        _movementMod.TryUpdateMovementSpeedModDuration(target, MartsGenericSlow, TimeSpan.FromSeconds(slowdownTime), modifier, modifier);
        _newStatus.TryUpdateStatusEffectDuration(target, "StatusEffectMuted", TimeSpan.FromSeconds(muteTime));

        _audio.PlayPvs(sneakAttack.AssassinateSoundUnarmed, target);
        ComboPopup(ent, target, sneakAttack.TakedownComboName);
    }

    private void OnNinjutsuMeleeHit(EntityUid uid, ref MeleeHitEvent ev)
    {
        if (!ev.IsHit
            || !TryComp(uid, out NinjutsuSneakAttackComponent? sneakAttack))
            return;

        if (HasComp<NinjutsuLossOfSurpriseComponent>(uid))
        {
            ResetDebuff(uid);
            return;
        }

        ResetDebuff(uid);

        if (ev.HitEntities.Count == 0)
            return;

        var target = ev.HitEntities.First();
        if (target == uid
            || !HasComp<MobStateComponent>(target)
            || !IsWeaponValid(uid, ev.Weapon, out _))
            return;

        if (sneakAttack.Multiplier > 1f)
            ev.BonusDamage = ev.BaseDamage * (sneakAttack.Multiplier - 1f);

        // Heavy attack
        if (ev.Direction != null)
            return;

        var total = ev.BaseDamage.GetTotal();
        if (total <= 0f)
            return;

        // Assassinate

        var isUnarmed = uid == ev.Weapon;
        var damageType = isUnarmed ? "Blunt" : "Slash";
        var modifier = isUnarmed ? sneakAttack.AssassinateUnarmedModifier : sneakAttack.AssassinateModifier;
        var bonusDamage = new DamageSpecifier
        {
            DamageDict =
            {
                { damageType, modifier },
            },
        };
        _damageable.TryChangeDamage(target, bonusDamage, origin: uid);

        if (_netManager.IsClient)
            return;

        _audio.PlayPvs(isUnarmed ? sneakAttack.AssassinateSoundUnarmed : sneakAttack.AssassinateSoundArmed,
            target);
        ComboPopup(uid, target, sneakAttack.AssassinateComboName);
    }

    private void OnNinjutsuAttackPerformed(Entity<NinjutsuSneakAttackComponent> ent, ref AfterComboCheckEvent args)
    {
        if (!HasComp<NinjutsuLossOfSurpriseComponent>(ent))
        {
            ResetDebuff(ent);
            return;
        }

        ResetDebuff(ent);

        if (args.Type != ComboAttackType.Harm || args.Target == args.Performer ||
            !IsWeaponValid(args.Performer, args.Weapon, out var melee) ||
            !_standingState.IsDown(args.Target))
            return;

        // Swift Strike
        if (args.Performer == args.Weapon)
            _stamina.TakeStaminaDamage(args.Target, 30f);
        var fireRate = TimeSpan.FromSeconds(1f / _melee.GetAttackRate(args.Weapon, args.Performer, melee));
        var minFireRate = TimeSpan.FromSeconds(1f / 8f); // This is basically the attack speed of a HF Blade.

        if (fireRate.TotalSeconds - fireRate.TotalSeconds / 2f <= minFireRate.TotalSeconds)
            return;

        melee.NextAttack -= fireRate / 2f;
        Dirty(args.Weapon, melee);
    }

    private void OnThrowOverShoulder(Entity<CanPerformComboComponent> ent, ref ThrowOverShoulderPerformedEvent args)
    {
        if (!_proto.TryIndex(ent.Comp.BeingPerformed, out var proto)
            || !TryUseMartialArt(ent, proto, out var target, out var downed))
            return;

        if (downed)
        {
            _popupSystem.PopupEntity(Loc.GetString("martial-arts-fail-target-down"), ent, ent);
            return;
        }

        if (TryComp<PullableComponent>(target, out var pullable))
            _pulling.TryStopPull(target, pullable, ent, true);

        _stun.TryUpdateStunDuration(target, TimeSpan.FromSeconds(proto.StunTime));
        _stun.TryKnockdown(target, TimeSpan.FromSeconds(proto.ParalyzeTime), true, true, proto.DropItems);
        DoDamage(ent, target, proto.DamageType, proto.ExtraDamage * GetDamageMultiplier(ent), out _);

        foreach (var item in _hands.EnumerateHeld(target).ToList())
            _hands.TryDrop(target, item);

        var ninjaPos = _transform.GetMapCoordinates(ent).Position;
        var targetPos = _transform.GetMapCoordinates(target).Position;
        var dir = ninjaPos - targetPos;
        if (dir.LengthSquared() > 0)
            dir /= dir.Length();

        _grabThrown.Throw(target, ent, dir, proto.ThrownSpeed, behavior: proto.DropItems);
        _audio.PlayPvs(args.Sound, target);
        ComboPopup(ent, target, proto.Name);
        ent.Comp.LastAttacks.Clear();
    }

    private void OnBiteTheDust(Entity<CanPerformComboComponent> ent, ref BiteTheDustPerformedEvent args)
    {
        if (!_proto.TryIndex(ent.Comp.BeingPerformed, out var proto)
            || !TryUseMartialArt(ent, proto, out var target, out var downed))
            return;

        if (downed)
        {
            _popupSystem.PopupEntity(Loc.GetString("martial-arts-fail-target-down"), ent, ent);
            return;
        }

        if (TryComp<PullableComponent>(target, out var pullable))
            _pulling.TryStopPull(target, pullable, ent, true);

        _stun.TryKnockdown(target, TimeSpan.FromSeconds(proto.ParalyzeTime), true, true, proto.DropItems);
        DoDamage(ent, target, proto.DamageType, proto.ExtraDamage * GetDamageMultiplier(ent), out _);
        _audio.PlayPvs(args.Sound, target);
        ComboPopup(ent, target, proto.Name);
        ent.Comp.LastAttacks.Clear();
    }

    private void OnNinjutsuSleeperHold(
        Entity<CanPerformComboComponent> ent,
        ref NinjutsuSleeperHoldPerformedEvent args)
    {
        if (!_proto.TryIndex(ent.Comp.BeingPerformed, out var proto)
            || !TryUseMartialArt(ent, proto, out var target, out var downed))
            return;

        if (downed)
        {
            _newStatus.TryUpdateStatusEffectDuration(
                target,
                "StatusEffectForcedSleeping",
                TimeSpan.FromSeconds(7));
        }
        else
        {
            DoDamage(ent, target, proto.DamageType, proto.ExtraDamage, out _);
            _newStatus.TrySetStatusEffectDuration(
                target,
                BlindnessSystem.BlindingStatusEffect,
                TimeSpan.FromSeconds(3));
        }

        _audio.PlayPvs(args.Sound, target);
        ComboPopup(ent, target, proto.Name);
        ent.Comp.LastAttacks.Clear();
    }

    private void OnNinjutsuYinYang(Entity<CanPerformComboComponent> ent, ref NinjutsuYinYangPerformedEvent args)
    {
        if (!_proto.TryIndex(ent.Comp.BeingPerformed, out var proto)
            || !TryUseMartialArt(ent, proto, out var target, out var downed))
            return;

        if (downed)
        {
            _stamina.TakeStaminaDamage(target, proto.StaminaDamage);
        }
        else
        {
            _newStatus.TryUpdateStatusEffectDuration(target, "StatusEffectMuted", args.EffectTime);

            var blockedBreathingComponent = EnsureComp<KravMagaBlockedBreathingComponent>(target);
            blockedBreathingComponent.BlockedTime = _timing.CurTime + args.EffectTime;
        }

        _audio.PlayPvs(args.Sound, target);
        ComboPopup(ent, target, proto.Name);
        ent.Comp.LastAttacks.Clear();
    }

    private float GetDamageMultiplier(EntityUid uid)
    {
        if (HasComp<NinjutsuLossOfSurpriseComponent>(uid) ||
            !TryComp(uid, out NinjutsuSneakAttackComponent? sneakAttack))
            return 1f;

        return sneakAttack.Multiplier;
    }

    private bool IsWeaponValid(EntityUid user, EntityUid weapon, [NotNullWhen(true)] out MeleeWeaponComponent? melee)
    {
        if (!TryComp(weapon, out melee))
            return false;

        return user == weapon || melee.Damage.DamageDict.ContainsKey("Slash");
    }

    private void ResetDebuff(EntityUid uid)
    {
        _status.TryAddStatusEffect<NinjutsuLossOfSurpriseComponent>(uid,
            "LossOfSurprise",
            TimeSpan.FromSeconds(5),
            true);
    }
}
