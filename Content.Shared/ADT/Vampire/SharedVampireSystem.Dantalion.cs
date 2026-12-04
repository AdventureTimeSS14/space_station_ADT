// SPDX-FileCopyrightText: 2021-2026 Corvax
// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using Content.Shared.ADT.Chaplain.Components;
using Content.Shared.ADT.Vampire.Components;
using Content.Shared.Bible.Components;
using Content.Shared.Body;
using Content.Shared.CombatMode.Pacification;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.Humanoid;
using Content.Shared.IdentityManagement;
using Content.Shared.Mindshield.Components;
using Content.Shared.Popups;
using Content.Shared.Stealth.Components;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;
using Robust.Shared.Player;

namespace Content.Shared.ADT.Vampire;

public abstract partial class SharedVampireSystem
{
    private void InitializeDantalion()
    {
        SubscribeLocalEvent<VampireComponent, VampireEnthrallActionEvent>(OnEnthrall);
        SubscribeLocalEvent<VampireComponent, EnthrallDoAfterEvent>(OnEnthrallDoAfter);
        SubscribeLocalEvent<VampireComponent, VampireCommuneActionEvent>(OnCommune);
        SubscribeLocalEvent<VampireComponent, VampirePacifyActionEvent>(OnPacify);
        SubscribeLocalEvent<VampireComponent, VampireSubspaceSwapActionEvent>(OnSubspaceSwap);
        SubscribeLocalEvent<VampireComponent, VampireDeployDecoyActionEvent>(OnDeployDecoy);
        SubscribeLocalEvent<VampireComponent, VampireRallyThrallsActionEvent>(OnRallyThralls);
        SubscribeLocalEvent<VampireComponent, VampireBloodBondActionEvent>(OnBloodBond);
        SubscribeLocalEvent<VampireComponent, VampireMassHysteriaActionEvent>(OnMassHysteria);
        SubscribeLocalEvent<VampireComponent, VampireThrallHealActionEvent>(OnThrallHeal);
        SubscribeLocalEvent<VampireComponent, VampirePacifyNearbyActionEvent>(OnPacifyNearby);
        SubscribeLocalEvent<ThrallComponent, VampireThrallCommuneActionEvent>(OnThrallCommune);
        SubscribeLocalEvent<VampirePacifiedStatusEffectComponent, StatusEffectAppliedEvent>(OnPacifyApplied);
        SubscribeLocalEvent<VampirePacifiedStatusEffectComponent, StatusEffectRemovedEvent>(OnPacifyRemoved);
    }

    private bool CanBeEnthralled(EntityUid target)
    {
        return !HasComp<VampireComponent>(target)
            && !HasComp<MindShieldComponent>(target)
            && !HasComp<BibleUserComponent>(target)
            && !HasComp<ChaplainComponent>(target)
            && HasComp<HumanoidProfileComponent>(target);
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

        var doAfter = new DoAfterArgs(EntityManager, ent, TimeSpan.FromSeconds(15), new EnthrallDoAfterEvent(cost), ent, target)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            MovementThreshold = 0.05f,
            DistanceThreshold = 1.5f,
            NeedHand = true
        };

        if (!DoAfter.TryStartDoAfter(doAfter))
            return;

        Popup.PopupEntity(Loc.GetString("vampire-enthrall-target-warning"), target, target, PopupType.MediumCaution);
        args.Handled = true;
    }

    private void OnEnthrallDoAfter(Entity<VampireComponent> ent, ref EnthrallDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Args.Target is not { } target)
            return;

        args.Handled = true;

        if (Net.IsClient || !HasComp<ActorComponent>(target) || !TryComp<ThrallOwnerComponent>(ent, out var owner))
            return;

        if (!CanAddThrall(owner) || !CanBeEnthralled(target) || HasComp<ThrallComponent>(target))
            return;

        if (!TryUseBlood(ent, args.BloodCost))
            return;

        MakeUnholy(target);
        var thrall = EnsureComp<ThrallComponent>(target);
        thrall.VampireOwner = ent.Owner;
        foreach (var proto in thrall.Actions)
        {
            if (Actions.AddAction(target, proto) is { } action)
                thrall.ActionEntities.Add(action);
        }

        Dirty(target, thrall);

        if (TryAddThrall(owner, target))
            Dirty(ent, owner);

        Popup.PopupEntity(Loc.GetString("vampire-enthall-success", ("target", Identity.Name(target, EntityManager))), ent, ent);
        OnThrallEnslaved(ent, target);
    }

    protected virtual void OnThrallEnslaved(Entity<VampireComponent> vampire, EntityUid thrall)
    {
    }

    private void OnCommune(Entity<VampireComponent> ent, ref VampireCommuneActionEvent args)
    {
        if (args.Handled)
            return;

        if (!TryComp<ThrallOwnerComponent>(ent, out var owner) || owner.ThrallOwned.Count == 0)
        {
            Popup.PopupEntity(Loc.GetString("vampire-no-thrall"), ent, ent, PopupType.Medium);
            return;
        }

        args.Handled = true;
        OpenVampireCommune(ent, owner);
    }

    protected virtual void OpenVampireCommune(EntityUid vampire, ThrallOwnerComponent owner)
    {
    }

    private void OnThrallCommune(Entity<ThrallComponent> ent, ref VampireThrallCommuneActionEvent args)
    {
        if (args.Handled || ent.Comp.VampireOwner is not { } vampire || !TryComp<ThrallOwnerComponent>(vampire, out var owner))
            return;

        args.Handled = true;
        OpenThrallCommune(ent, vampire, owner);
    }

    protected virtual void OpenThrallCommune(EntityUid thrall, EntityUid vampire, ThrallOwnerComponent owner)
    {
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
        if (HasComp<PacifiedComponent>(args.Target))
            return;

        EnsureComp<PacifiedComponent>(args.Target);
        ent.Comp.AddedPacified = true;
    }

    private void OnPacifyRemoved(Entity<VampirePacifiedStatusEffectComponent> ent, ref StatusEffectRemovedEvent args)
    {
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

        if (Net.IsClient)
            return;

        if (!TrySpawnDecoy(ent, args, out var clone))
        {
            SkipCharge(args.Action);
            return;
        }

        EntityManager.AddComponents(clone.Value, args.EnsurableComponents);

        var stealth = EnsureComp<StealthComponent>(ent);
        _stealth.SetVisibility(ent, 0f, stealth);

        var decoy = EnsureComp<VampireDecoyComponent>(ent);
        decoy.Clone = clone;
        decoy.EndTime = Timing.CurTime + args.Time;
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

            if (TryComp<VampireCloakComponent>(uid, out var cloak) && TryComp<StealthComponent>(uid, out var stealth))
                _stealth.SetVisibility(uid, cloak.InDarkness ? 0.3f : 0.8f, stealth);
            else
                RemComp<StealthComponent>(uid);

            if (decoy.Clone is { } clone)
                QueueDel(clone);

            RemComp<VampireDecoyComponent>(uid);
        }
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
