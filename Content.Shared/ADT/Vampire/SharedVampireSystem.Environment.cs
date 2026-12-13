// SPDX-FileCopyrightText: 2021-2026 Corvax
// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using Content.Shared.Actions;
using Content.Shared.ADT.Vampire.Components;
using Content.Shared.Coordinates;
using Content.Shared.Alert;
using Content.Shared.Popups;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Vampire;

public abstract partial class SharedVampireSystem
{
    private void InitializeEnvironment()
    {
        SubscribeLocalEvent<SupremeVampireComponent, ComponentShutdown>(OnSupremeShutdown);
    }

    private void UpdateEnvironment()
    {
        var now = Timing.CurTime;
        var query = EntityQueryEnumerator<VampireWeaknessComponent, VampireComponent>();
        while (query.MoveNext(out var uid, out var weakness, out var vampire))
        {
            if (now < weakness.NextCheck)
                continue;

            weakness.NextCheck = now + weakness.CheckInterval;

            if (!HasTruePower(uid) && !IsPolymorphedForm(uid) && IsInSpace(uid))
                DoStarlightDamage((uid, vampire), weakness);
        }
    }

    private void DoStarlightDamage(Entity<VampireComponent> vampire, VampireWeaknessComponent weakness)
    {
        if (vampire.Comp.Blood >= weakness.StarlightBloodCost)
        {
            SetBlood(vampire, vampire.Comp.Blood - weakness.StarlightBloodCost);
            Damage.TryChangeDamage(vampire.Owner, weakness.StarlightBloodDamage, true);
            Popup.PopupEntity(Loc.GetString("vampire-startlight-burning-blood"), vampire, vampire, PopupType.LargeCaution);
            return;
        }

        Damage.TryChangeDamage(vampire.Owner, weakness.SpaceDamage, true);
        Popup.PopupEntity(Loc.GetString("vampire-startlight-burning"), vampire, vampire, PopupType.LargeCaution);
    }

    private void UpdateTimedEffects()
    {
        UpdateHealOverTime();
        UpdateBiteMarks();
        UpdateBloodSwell();
        UpdateBloodRush();
        UpdateShadowClones();
        UpdateExtinguishWaves();
        UpdateMarkedPrey();
        UpdateLunges();
        UpdateDecoys();
        UpdateCharging();
    }

    private void UpdateBiteMarks()
    {
        var now = Timing.CurTime;
        var query = EntityQueryEnumerator<VampireBiteMarkComponent>();
        while (query.MoveNext(out var uid, out var mark))
        {
            if (now >= mark.EndTime)
                RemCompDeferred<VampireBiteMarkComponent>(uid);
        }
    }

    private void UpdateUltimates()
    {
        var now = Timing.CurTime;
        var query = EntityQueryEnumerator<SupremeVampireComponent, VampireComponent>();
        while (query.MoveNext(out var uid, out var supreme, out var vampire))
        {
            if (!supreme.Active || supreme.ActiveAction is not { } action || now < supreme.NextTick)
                continue;

            var ev = Actions.GetEvent(action);
            if (!Exists(action) || ev == null)
            {
                StopUltimate((uid, supreme, vampire));
                continue;
            }

            var cost = GetBaseCost(action);
            if (!TryUseBlood((uid, vampire), cost, false))
            {
                SendNotEnoughBloodPopup(uid);
                StopUltimate((uid, supreme, vampire));
                continue;
            }

            var interval = TimeSpan.FromSeconds(1);
            switch (ev)
            {
                case VampireBloodBringersRiteActionEvent rite:
                    interval = rite.TimeInterval;
                    BloodBringersRiteTick((uid, vampire), rite, cost);
                    break;
                case VampireEternalDarknessActionEvent darkness:
                    interval = darkness.TimeInterval;
                    EternalDarknessTick((uid, vampire), darkness);
                    break;
                case VampireBloodBondActionEvent bond:
                    interval = bond.TimeInterval;
                    break;
            }

            supreme.NextTick = now + interval;
        }
    }

    protected bool StartUltimate(Entity<VampireComponent> vampire, EntityUid? action, ProtoId<AlertPrototype>? alert, short severity = 1)
    {
        if (action == null || GetTruePower(vampire) is not { } supreme)
            return false;

        if (supreme.Active)
        {
            StopUltimate((vampire, supreme, vampire.Comp));
            return true;
        }

        supreme.Active = true;
        supreme.ActiveAction = action;
        supreme.NextTick = Timing.CurTime + TimeSpan.FromSeconds(1);
        Dirty(vampire, supreme);

        EntProtoId? effect = Actions.GetEvent(action.Value) switch
        {
            VampireBloodBringersRiteActionEvent rite => rite.Effect,
            VampireEternalDarknessActionEvent darkness => darkness.Effect,
            VampireBloodBondActionEvent bond => bond.Effect,
            _ => (EntProtoId?) null,
        };
        if (effect is { } prototype)
            supreme.EffectUid = PredictedSpawnAttachedTo(prototype, vampire.Owner.ToCoordinates());

        if (alert is { } alertId)
            Alerts.ShowAlert(vampire.Owner, alertId, severity);

        Popup.PopupEntity(Loc.GetString("vampire-blood-true-power-started"), vampire, vampire, PopupType.SmallCaution);
        OnUltimateToggled(vampire, true);
        return true;
    }

    protected void StopUltimate(Entity<SupremeVampireComponent, VampireComponent> vampire)
    {
        if (!vampire.Comp1.Active)
            return;

        PredictedQueueDel(vampire.Comp1.EffectUid);
        vampire.Comp1.EffectUid = null;

        if (vampire.Comp1.ActiveAction is { } action)
        {
            Actions.SetToggled(action, false);

            switch (Actions.GetEvent(action))
            {
                case VampireBloodBringersRiteActionEvent rite:
                    Alerts.ShowAlert(vampire.Owner, rite.Alert, 0);
                    break;
                case VampireEternalDarknessActionEvent darkness:
                    Alerts.ClearAlert(vampire.Owner, darkness.Alert);
                    break;
            }
        }

        vampire.Comp1.Active = false;
        vampire.Comp1.ActiveAction = null;
        Dirty(vampire.Owner, vampire.Comp1);
        OnUltimateToggled((vampire.Owner, vampire.Comp2), false);
    }

    private void OnUltimateToggled(Entity<VampireComponent> vampire, bool active)
    {
        if (TryComp<ThrallOwnerComponent>(vampire, out var owner))
            owner.DamageSharing = active && GetTruePower(vampire)?.ActiveAction is { } action
                && Actions.GetEvent(action) is VampireBloodBondActionEvent;
    }

    private void OnSupremeShutdown(Entity<SupremeVampireComponent> ent, ref ComponentShutdown args)
    {
        PredictedQueueDel(ent.Comp.EffectUid);
    }
}
