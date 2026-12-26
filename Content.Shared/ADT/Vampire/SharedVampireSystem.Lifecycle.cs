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
using Content.Shared.ADT.NightVision;
using Content.Shared.ADT.Vampire.Components;
using Content.Shared.ADT.Vampire.Prototypes;
using Content.Shared.ADT.Virology.Components;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Rotting;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Reaction;
using Content.Shared.CombatMode.Pacification;
using Content.Shared.Damage.Components;
using Content.Shared.FixedPoint;
using Content.Shared.Metabolism;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.Temperature.Components;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Vampire;

public abstract partial class SharedVampireSystem
{
    private void InitializeLifecycle()
    {
        SubscribeLocalEvent<VampireComponent, MapInitEvent>(OnVampireMapInit);
        SubscribeLocalEvent<VampireComponent, ComponentShutdown>(OnVampireShutdown);
    }

    private void OnVampireMapInit(Entity<VampireComponent> vampire, ref MapInitEvent args)
    {
        if (Net.IsClient)
            return;

        if (IsPolymorphedForm(vampire))
            return;

        MakeVampire(vampire, HasComp<VampireInferiorComponent>(vampire));
        Eye.RefreshVisibilityMask(vampire.Owner);
    }

    private void EnsureVampireParts(EntityUid uid)
    {
        EnsureComp<VampireBodyComponent>(uid);
        EnsureComp<VampireBiteComponent>(uid);
        EnsureComp<VampireWeaknessComponent>(uid);
        EnsureComp<VampireNightVisionComponent>(uid);
    }

    private void RemoveVampireParts(EntityUid uid)
    {
        RemCompDeferred<VampireBodyComponent>(uid);
        RemCompDeferred<VampireBiteComponent>(uid);
        RemCompDeferred<VampireWeaknessComponent>(uid);
        RemCompDeferred<VampireNightVisionComponent>(uid);
    }

    protected bool IsPolymorphedForm(EntityUid uid)
    {
        return HasComp<VampirePolymorphComponent>(uid);
    }

    private void OnVampireShutdown(Entity<VampireComponent> vampire, ref ComponentShutdown args)
    {
        if (Net.IsClient || TerminatingOrDeleted(vampire.Owner))
            return;

        if (IsPolymorphedForm(vampire))
            return;

        CleanupVampire(vampire);
        RemoveVampireParts(vampire);
        Eye.RefreshVisibilityMask(vampire.Owner);
    }

    private IEnumerable<Type> GetRemovedComponentTypes(VampireBodyComponent body)
    {
        foreach (var name in body.RemovedComponents)
        {
            if (EntityManager.ComponentFactory.TryGetRegistration(name, out var registration))
                yield return registration.Type;
        }
    }

    public void MakeVampire(Entity<VampireComponent> vampire, bool inferior)
    {
        EnsureVampireParts(vampire);
        var vampireBody = Comp<VampireBodyComponent>(vampire);

        foreach (var type in GetRemovedComponentTypes(vampireBody))
        {
            if (HasComp(vampire, type))
                RemComp(vampire, type);
        }

        foreach (var effect in vampireBody.RemovedStatusEffects)
            Status.TryRemoveStatusEffect(vampire.Owner, effect);

        if (HasComp<SatiationComponent>(vampire))
            Satiation.RemoveSatiationType(vampire.Owner, SatiationSystem.Thirst);

        if (TryComp<BodyComponent>(vampire, out var body) && body.Organs != null)
        {
            foreach (var organ in body.Organs.ContainedEntities)
            {
                if (!TryComp<MetabolizerComponent>(organ, out var meta) || HasComp<LungComponent>(organ))
                    continue;

                meta.MetabolizerTypes?.Clear();
                Metabolizer.TryAddMetabolizerType(organ, vampireBody.MetabolizerType);
            }
        }

        if (TryComp<TemperatureDamageComponent>(vampire, out var temp))
            temp.ColdDamageThreshold = Atmospherics.TCMB;

        MakeUnholy(vampire);
        Damage.SetDamageModifierSetId(vampire.Owner, vampireBody.DamageModifierSet);

        if (TryComp<ReactiveComponent>(vampire, out var reactive))
        {
            reactive.ReactiveGroups ??= new();
            if (!reactive.ReactiveGroups.ContainsKey(vampireBody.UnholyReactiveGroup))
            {
                var methods = new HashSet<ReactionMethod>
                {
                    ReactionMethod.Touch,
                };
                reactive.ReactiveGroups.Add(vampireBody.UnholyReactiveGroup, methods);
            }
        }

        SetEyeColor(vampire.Owner, vampireBody.EyeColor);

        foreach (var proto in vampire.Comp.BaseActions)
            GrantVampireAction(vampire, proto);

        if (!inferior && vampire.Comp.Class == null)
        {
            foreach (var proto in vampire.Comp.ClasslessActions)
                GrantVampireAction(vampire, proto);
        }

        var ui = EnsureComp<UserInterfaceComponent>(vampire);
        foreach (var (key, type) in vampire.Comp.Interfaces)
            Ui.SetUi((vampire, ui), key, new InterfaceData(type));

        vampire.Comp.RequiredVictims = Math.Clamp(
            PlayerManager.PlayerCount / Math.Max(1, vampire.Comp.PlayersPerFullPowerVictim),
            vampire.Comp.MinFullPowerVictims,
            vampire.Comp.MaxFullPowerVictims);

        vampire.Comp.Blood = FixedPoint2.Min(vampire.Comp.Blood, GetMaxBlood(vampire.Comp));
        Alerts.ShowAlert(vampire.Owner, vampire.Comp.BloodAlert);
        Alerts.ShowAlert(vampire.Owner, vampire.Comp.VitaeAlert);
        UpdateVictimsAlert(vampire);

        if (vampire.Comp.Class is { } preset)
        {
            vampire.Comp.Class = null;
            TrySelectClass(vampire, preset, true);
        }

        Dirty(vampire);
        var ev = new VampireCreatedEvent(inferior);
        RaiseLocalEvent(vampire, ref ev);
    }

    private void CleanupVampire(Entity<VampireComponent> vampire)
    {
        PredictedQueueDel(vampire.Comp.ForceEffectUid);
        vampire.Comp.ForceEffectUid = null;

        if (GetClass(vampire.Comp) is { } vampireClass)
            EntityManager.RemoveComponents(vampire, vampireClass.Components);

        RemComp<SupremeVampireComponent>(vampire);
        RemComp<ThrallOwnerComponent>(vampire);
        RemComp<BestiaComponent>(vampire);
        RemComp<ADTVirusImmuneComponent>(vampire);

        if (HasComp<VampireCloakComponent>(vampire))
            DisableCloak(vampire);

        RemComp<HolyAffectedComponent>(vampire);
        RemComp<HolySuppressionComponent>(vampire);
        RemComp<VampireInferiorComponent>(vampire);

        if (TryComp<ReactiveComponent>(vampire, out var reactive) && TryComp<VampireBodyComponent>(vampire, out var vampireBody))
            reactive.ReactiveGroups?.Remove(vampireBody.UnholyReactiveGroup);

        RevokeAllVampireActions(vampire);

        if (TryComp<VampireDiablerieComponent>(vampire, out var diablerie))
        {
            foreach (var action in diablerie.ActionEntities)
                Actions.RemoveAction(vampire.Owner, action);

            diablerie.ActionEntities.Clear();
        }

        Alerts.ClearAlert(vampire.Owner, vampire.Comp.BloodAlert);
        Alerts.ClearAlert(vampire.Owner, vampire.Comp.VitaeAlert);
        Alerts.ClearAlert(vampire.Owner, vampire.Comp.VictimsAlert);
    }

    protected void UpdateVictimsAlert(Entity<VampireComponent> vampire)
    {
        if (GetClass(vampire.Comp) is { RequireVictimsForFullPower: false })
        {
            Alerts.ClearAlert(vampire.Owner, vampire.Comp.VictimsAlert);
            return;
        }

        Alerts.ShowAlert(vampire.Owner, vampire.Comp.VictimsAlert);
    }

    protected void MakeUnholy(EntityUid uid)
    {
        RemComp<ADTCursedComponent>(uid);

        if (!TryComp<VampireComponent>(uid, out var vampire))
        {
            Chaplain.SetHolyAffected(uid, false, true, true);
            return;
        }

        if (GetClass(vampire) is { StrongHolyResistance: true })
            Chaplain.SetHolyAffected(uid, false, true, true, 5, 2, 1);
        else
            Chaplain.SetHolyAffected(uid, false, true, true);

        Chaplain.SetHolyPower(uid, vampire.Vitae.Float());
    }

    protected void GrantTruePower(Entity<VampireComponent> vampire, VampireClassPrototype vampireClass)
    {
        if (HasComp<VampireInferiorComponent>(vampire))
            return;

        if (TryComp<ReactiveComponent>(vampire, out var reactive) && TryComp<VampireBodyComponent>(vampire, out var vampireBody))
            reactive.ReactiveGroups?.Remove(vampireBody.UnholyReactiveGroup);

        EnsureComp<SupremeVampireComponent>(vampire);
        RemComp<HolySuppressionComponent>(vampire);
        RemComp<HolyAffectedComponent>(vampire);

        EnsureComp<ADTVirusImmuneComponent>(vampire).Absolute = true;

        GrantNightVision(vampire, true);

        foreach (var action in vampireClass.FullPowerActions)
            AddVampireAction(vampire, vampireClass, action);

        Popup.PopupEntity(Loc.GetString("vampire-true-power"), vampire, vampire, PopupType.Medium);
    }

    protected bool HasVampireNightVision(EntityUid uid)
    {
        return TryComp<NightVisionComponent>(uid, out var nightVision)
            && TryComp<VampireNightVisionComponent>(uid, out var vampireVision)
            && nightVision.Shader == vampireVision.Shader;
    }

    protected void GrantNightVision(Entity<VampireComponent> vampire, bool supreme = false)
    {
        if (!TryComp<VampireNightVisionComponent>(vampire, out var vampireVision))
            return;

        var granted = !HasComp<NightVisionComponent>(vampire);
        var nightVision = EnsureComp<NightVisionComponent>(vampire);
        var vampireClass = GetClass(vampire.Comp);

        var effect = supreme
            ? vampireVision.SupremeEffect
            : vampireClass?.NightVisionEffect ?? vampireVision.Effect;
        var color = vampireClass?.NightVisionColor ?? vampireVision.Color;

        NightVision.SetVision((vampire, nightVision), vampireVision.Shader, effect, color, true, true);
        NightVision.SetToggleAction((vampire, nightVision), vampireVision.ToggleAction);

        if (granted)
            NightVision.SetActive((vampire, nightVision), false);
    }

    protected void UpdateXrayVision(Entity<VampireComponent> vampire)
    {
        if (!TryComp<VampireNightVisionComponent>(vampire, out var vision))
            return;

        var vampireClass = GetClass(vampire.Comp);
        var shouldXray = vampireClass?.XrayVitae is { } xray && vampire.Comp.Vitae >= xray
            || HasBestiaXray(vampire);

        if (shouldXray && vision.OriginalDrawFov == null)
        {
            if (!TryComp<EyeComponent>(vampire, out var eye))
                return;

            vision.OriginalDrawFov = eye.DrawFov;
            Eye.SetDrawFov(vampire.Owner, false, eye);
        }
        else if (!shouldXray && vision.OriginalDrawFov is { } drawFov)
        {
            Eye.SetDrawFov(vampire.Owner, drawFov);
            vision.OriginalDrawFov = null;
        }
    }
}
