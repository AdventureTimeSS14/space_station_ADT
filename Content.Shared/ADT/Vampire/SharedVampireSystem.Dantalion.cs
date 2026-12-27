// SPDX-FileCopyrightText: 2021-2026 Corvax
// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using Content.Shared.ADT.Chaplain.Components;
using Content.Shared.ADT.HolyDamage;
using Content.Shared.ADT.Vampire.Components;
using Content.Shared.Bible.Components;
using Content.Shared.Body;
using Content.Shared.CombatMode.Pacification;
using Content.Shared.Coordinates;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.Humanoid;
using Content.Shared.IdentityManagement;
using Content.Shared.Popups;
using Content.Shared.Stealth;
using Content.Shared.Stealth.Components;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;
using Robust.Shared.Player;
using Robust.Shared.Spawners;

namespace Content.Shared.ADT.Vampire;

public abstract partial class SharedVampireSystem
{
    [Dependency] private SharedStealthSystem _stealth = default!;

    private void InitializeDantalion()
    {
        SubscribeLocalEvent<VampireComponent, VampireEnthrallActionEvent>(OnEnthrall);
        SubscribeLocalEvent<VampireComponent, EnthrallDoAfterEvent>(OnEnthrallDoAfter);
        SubscribeLocalEvent<VampireComponent, VampirePacifyActionEvent>(OnPacify);
        SubscribeLocalEvent<VampireComponent, VampireSubspaceSwapActionEvent>(OnSubspaceSwap);
        SubscribeLocalEvent<VampireComponent, VampireDeployDecoyActionEvent>(OnDeployDecoy);
        SubscribeLocalEvent<VampireDecoyComponent, ComponentShutdown>(OnDecoyShutdown);
        SubscribeLocalEvent<VampireComponent, VampireRallyThrallsActionEvent>(OnRallyThralls);
        SubscribeLocalEvent<VampireComponent, VampireBloodBondActionEvent>(OnBloodBond);
        SubscribeLocalEvent<VampireComponent, VampireMassHysteriaActionEvent>(OnMassHysteria);
        SubscribeLocalEvent<VampireComponent, VampireThrallHealActionEvent>(OnThrallHeal);
        SubscribeLocalEvent<VampireComponent, VampirePacifyNearbyActionEvent>(OnPacifyNearby);
        SubscribeLocalEvent<VampirePacifiedStatusEffectComponent, StatusEffectAppliedEvent>(OnPacifyApplied);
        SubscribeLocalEvent<VampirePacifiedStatusEffectComponent, StatusEffectRemovedEvent>(OnPacifyRemoved);
    }

    private bool CanBeEnthralled(EntityUid target)
    {
        return !HasComp<VampireComponent>(target)
            && !IsMindShielded(target)
            && !HasComp<BibleUserComponent>(target)
            && !HasComp<ChaplainComponent>(target)
            && HasComp<HumanoidProfileComponent>(target);
    }

    private bool IsMindShielded(EntityUid target)
    {
        MindShield.GetMindshieldStatus(target, out var isMindshielded, out _);
        return isMindshielded;
    }

    private void OnEnthrall(Entity<VampireComponent> ent, ref VampireEnthrallActionEvent args)
    {
        if (args.Handled || !TryComp<ThrallOwnerComponent>(ent, out var owner))
            return;

        var target = args.Target;
        var targetName = Identity.Name(target, EntityManager);

        if (!CanAddThrall(owner))
        {
            Popup.PopupEntity(Loc.GetString("vampire-max-trall-reached"), ent, ent, PopupType.Medium);
            return;
        }

        if (TryComp<ThrallComponent>(target, out var thrall))
        {
            var key = thrall.VampireOwner == ent.Owner ? "vampire-enthall-already" : "vampire-enthall-failed";
            Popup.PopupEntity(Loc.GetString(key, ("target", targetName)), ent, ent);
            return;
        }

        if (!CanBeEnthralled(target))
        {
            Popup.PopupEntity(Loc.GetString("vampire-enthall-failed", ("target", targetName)), ent, ent);
            return;
        }

        var cost = GetBaseCost(args.Action);
        SkipCharge(args.Action);

        var completion = new EnthrallDoAfterEvent(cost);
        var doAfter = new DoAfterArgs(EntityManager, ent, TimeSpan.FromSeconds(15), completion, ent, target)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            MovementThreshold = 0.05f,
            DistanceThreshold = 1.5f,
            NeedHand = true
        };

        if (!DoAfter.TryStartDoAfter(doAfter, out var id))
            return;

        if (DoAfter.IsRunning(id) && args.Effect is { } effectPrototype)
        {
            var effect = PredictedSpawnAttachedTo(effectPrototype, target.ToCoordinates());
            Comp<TimedDespawnComponent>(effect).Lifetime = (float) doAfter.Delay.TotalSeconds;
            completion.Effect = GetNetEntity(effect);
        }

        Popup.PopupEntity(Loc.GetString("vampire-enthrall-target-warning"), target, target, PopupType.MediumCaution);
        args.Handled = true;
    }

    private void OnEnthrallDoAfter(Entity<VampireComponent> ent, ref EnthrallDoAfterEvent args)
    {
        if (TryGetEntity(args.Effect, out var effect))
            PredictedQueueDel(effect);

        if (args.Cancelled || args.Handled || args.Args.Target is not { } target)
            return;

        args.Handled = true;

        if (Net.IsClient || !HasComp<ActorComponent>(target) || !TryComp<ThrallOwnerComponent>(ent, out var owner))
            return;

        if (!CanAddThrall(owner) || !CanBeEnthralled(target) || HasComp<ThrallComponent>(target))
            return;

        if (!TryUseBlood(ent, args.BloodCost))
            return;

        var cursed = RemComp<ADTCursedComponent>(target);
        if (cursed)
            RemComp<HolyAffectedComponent>(target);

        MakeUnholy(target);
        var thrall = EnsureComp<ThrallComponent>(target);
        thrall.Cursed = cursed;
        thrall.VampireOwner = ent.Owner;
        thrall.CollectiveMind = owner.CollectiveMind;
        Language.AddSpokenLanguage(target, owner.CollectiveMind);
        Dirty(target, thrall);
        Eye.RefreshVisibilityMask(target);

        if (TryAddThrall(owner, target))
            Dirty(ent, owner);

        Popup.PopupEntity(Loc.GetString("vampire-enthall-success", ("target", Identity.Name(target, EntityManager))), ent, ent);
        var enslaved = new VampireThrallEnslavedEvent(target);
        RaiseLocalEvent(ent, ref enslaved);
    }

    private void OnPacify(Entity<VampireComponent> ent, ref VampirePacifyActionEvent args)
    {
        if (args.Handled)
            return;

        var target = args.Target;
        if (!HasComp<HumanoidProfileComponent>(target))
            return;

        if (IsProtectedByFaith(target, ent) || HasComp<ThrallComponent>(target) || MobState.IsDead(target))
        {
            Popup.PopupEntity(Loc.GetString("vampire-pacify-failed", ("target", Identity.Name(target, EntityManager))), ent, ent);
            return;
        }

        Status.TryUpdateStatusEffectDuration(target, args.PacifiedStatusEffect, args.Time);
        args.Handled = true;
    }

    private void OnPacifyApplied(Entity<VampirePacifiedStatusEffectComponent> ent, ref StatusEffectAppliedEvent args)
    {
        if (!Exists(ent.Comp.EffectUid) && ent.Comp.Effect is { } effectPrototype)
            ent.Comp.EffectUid = PredictedSpawnAttachedTo(effectPrototype, args.Target.ToCoordinates());

        if (HasComp<PacifiedComponent>(args.Target))
            return;

        EnsureComp<PacifiedComponent>(args.Target);
        ent.Comp.AddedPacified = true;
    }

    private void OnPacifyRemoved(Entity<VampirePacifiedStatusEffectComponent> ent, ref StatusEffectRemovedEvent args)
    {
        PredictedQueueDel(ent.Comp.EffectUid);
        ent.Comp.EffectUid = null;

        if (ent.Comp.AddedPacified)
            RemComp<PacifiedComponent>(args.Target);
    }

    private void OnSubspaceSwap(Entity<VampireComponent> ent, ref VampireSubspaceSwapActionEvent args)
    {
        if (args.Handled)
            return;

        var target = args.Target;
        if (!HasComp<HumanoidProfileComponent>(target))
        {
            Popup.PopupEntity(Loc.GetString("vampire-teleport-failed"), ent, ent, PopupType.SmallCaution);
            return;
        }

        if (IsProtectedByFaith(target, ent))
            return;

        var vampireCoords = Transform(ent).Coordinates;
        var targetCoords = Transform(target).Coordinates;
        TransformSys.SetCoordinates(ent, targetCoords);
        TransformSys.SetCoordinates(target, vampireCoords);

        if (args.DepartureEffect is { } departureEffect)
            PredictedSpawnAttachedTo(departureEffect, target.ToCoordinates());

        if (args.ArrivalEffect is { } arrivalEffect)
            PredictedSpawnAttachedTo(arrivalEffect, ent.Owner.ToCoordinates());

        MovementMod.TryUpdateMovementSpeedModDuration(target, args.SlowdownStatusEffect, TimeSpan.FromSeconds(4), 0.5f);
        AddVampireHallucinations(target, args.Hallucination, 15f);
        args.Handled = true;
    }

    protected virtual void AddVampireHallucinations(EntityUid target, string key, float time)
    {
    }

    private void OnDeployDecoy(Entity<VampireComponent> ent, ref VampireDeployDecoyActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        var stealth = EnsureComp<StealthComponent>(ent);
        _stealth.SetEnabled(ent, true, stealth);
        _stealth.SetVisibility(ent, stealth.MinVisibility, stealth);

        var decoy = EnsureComp<VampireDecoyComponent>(ent);
        decoy.EndTime = Timing.CurTime + args.Time;

        if (Net.IsClient || !TrySpawnDecoy(ent, args, out var clone))
            return;

        EntityManager.AddComponents(clone.Value, args.EnsurableComponents);
        decoy.Clone = clone;
        if (args.Effect is { } effectPrototype)
            PredictedSpawnAttachedTo(effectPrototype, clone.Value.ToCoordinates());
    }

    protected virtual bool TrySpawnDecoy(EntityUid vampire, VampireDeployDecoyActionEvent args, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out EntityUid? clone)
    {
        clone = null;
        return false;
    }

    private void UpdateDecoys()
    {
        var now = Timing.CurTime;
        var query = EntityQueryEnumerator<VampireDecoyComponent, VampireComponent>();
        while (query.MoveNext(out var uid, out var decoy, out var vampire))
        {
            if (now < decoy.EndTime)
                continue;

            RemComp<StealthComponent>(uid);
            RemComp<VampireDecoyComponent>(uid);
        }
    }

    private void OnDecoyShutdown(Entity<VampireDecoyComponent> ent, ref ComponentShutdown args)
    {
        if (Net.IsClient)
            return;

        if (ent.Comp.Clone is { } clone)
            QueueDel(clone);
    }

    private void OnRallyThralls(Entity<VampireComponent> ent, ref VampireRallyThrallsActionEvent args)
    {
        if (args.Handled)
            return;

        foreach (var thrall in Lookup.GetEntitiesInRange<ThrallComponent>(Transform(ent).Coordinates, 7f))
        {
            if (MobState.IsDead(thrall))
                continue;

            Status.TryRemoveStatusEffect(thrall, SharedStunSystem.StunId);
            Stun.ForceStandUp(thrall.Owner);
            ResetStamina(thrall);
            if (args.Effect is { } effectPrototype)
                PredictedSpawnAttachedTo(effectPrototype, thrall.Owner.ToCoordinates());
            foreach (var effect in args.RemovedStatusEffects)
            {
                Status.TryRemoveStatusEffect(thrall, effect);
            }
        }

        args.Handled = true;
    }

    private void OnBloodBond(Entity<VampireComponent> ent, ref VampireBloodBondActionEvent args)
    {
        if (args.Handled)
            return;

        if (!TryComp<ThrallOwnerComponent>(ent, out var owner) || owner.ThrallOwned.Count == 0)
        {
            Popup.PopupEntity(Loc.GetString("vampire-no-thrall"), ent, ent, PopupType.Medium);
            return;
        }

        if (!StartUltimate(ent, args.Action, null))
            return;

        args.Toggle = true;
        args.Handled = true;
    }

    private void OnThrallHeal(Entity<VampireComponent> ent, ref VampireThrallHealActionEvent args)
    {
        if (args.Handled)
            return;

        var thralls = Lookup.GetEntitiesInRange<ThrallComponent>(Transform(ent).Coordinates, 5f);
        if (thralls.Count == 0)
        {
            Popup.PopupEntity(Loc.GetString("vampire-no-thrall"), ent, ent, PopupType.Medium);
            return;
        }

        var cost = GetBaseCost(args.Action) * thralls.Count;
        if (!CanAfford(ent, cost))
        {
            SendNotEnoughBloodPopup(ent);
            return;
        }

        OverrideCharge(args.Action, cost);

        foreach (var thrall in thralls)
        {
            var heal = EnsureComp<VampireHealOverTimeComponent>(thrall);
            heal.Origin = ent;
            heal.Remaining = args.Repeats;
            heal.Interval = args.TimeInterval;
            heal.NextTick = Timing.CurTime;
            heal.Heal = args.Heal;
            heal.HealGroups = args.HealGroups;
            heal.ScaleWithDamage = true;
            heal.Multiplier = 1f;
            heal.Effect = args.Effect;
        }

        args.Handled = true;
    }

    private void OnPacifyNearby(Entity<VampireComponent> ent, ref VampirePacifyNearbyActionEvent args)
    {
        if (args.Handled)
            return;

        foreach (var person in Lookup.GetEntitiesInRange<HumanoidProfileComponent>(Transform(ent).Coordinates, 6f))
        {
            if (person.Owner == ent.Owner
                || HasComp<ThrallComponent>(person)
                || HasComp<VampireComponent>(person)
                || IsProtectedByFaith(person, ent)
                || MobState.IsDead(person))
                continue;

            Status.TryUpdateStatusEffectDuration(person, args.PacifiedStatusEffect, args.Time);
        }

        args.Handled = true;
    }

    private void OnMassHysteria(Entity<VampireComponent> ent, ref VampireMassHysteriaActionEvent args)
    {
        if (args.Handled)
            return;

        var hallucination = args.Hallucination;
        foreach (var body in Lookup.GetEntitiesInRange<BodyComponent>(Transform(ent).Coordinates, 8f))
        {
            if (body.Owner == ent.Owner || IsProtectedByFaith(body, ent))
                continue;

            _flash.Flash(body, ent, null, TimeSpan.FromSeconds(4), 0.5f);
            AddVampireHallucinations(body, hallucination, 30f);
            if (args.Effect is { } effectPrototype)
                PredictedSpawnAttachedTo(effectPrototype, body.Owner.ToCoordinates());
        }

        args.Handled = true;
    }

    public bool CanAddThrall(ThrallOwnerComponent owner)
    {
        return owner.ThrallOwned.Count < owner.MaxThrallCount;
    }

    public bool TryAddThrall(ThrallOwnerComponent owner, EntityUid thrall)
    {
        if (!CanAddThrall(owner) || owner.ThrallOwned.Contains(thrall))
            return false;

        owner.ThrallOwned.Add(thrall);
        return true;
    }

    public bool TryRemoveThrall(ThrallOwnerComponent owner, EntityUid thrall)
    {
        return owner.ThrallOwned.Remove(thrall);
    }

    public List<EntityUid> GetAliveThralls(ThrallOwnerComponent owner)
    {
        var result = new List<EntityUid>();
        foreach (var thrall in owner.ThrallOwned)
        {
            if (Exists(thrall) && !MobState.IsDead(thrall))
                result.Add(thrall);
        }

        return result;
    }

    private void UpdateThrallCount(Entity<VampireComponent> vampire)
    {
        if (!TryComp<ThrallOwnerComponent>(vampire, out var owner) || owner.ThrallCountThresholds.Count == 0)
            return;

        foreach (var threshold in owner.ThrallCountThresholds.Keys)
        {
            if (vampire.Comp.Vitae >= threshold)
                owner.UnlockedThresholds.Add(threshold);
        }

        var max = 1;
        foreach (var threshold in owner.UnlockedThresholds)
            max += owner.ThrallCountThresholds.GetValueOrDefault(threshold);

        if (owner.MaxThrallCount == max)
            return;

        owner.MaxThrallCount = max;
        Dirty(vampire, owner);
        Popup.PopupEntity(Loc.GetString("vampire-trall-count-update", ("count", max)), vampire, vampire, PopupType.Medium);
    }
}
