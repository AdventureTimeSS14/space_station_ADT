// SPDX-FileCopyrightText: 2021-2026 Corvax
// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using System.Diagnostics.CodeAnalysis;
using Content.Server.ADT.Hallucinations.Systems;
using Content.Server.ADT.Stunnable.Components;
using Content.Server.ADT.Virology;
using Content.Server.Antag;
using Content.Server.Atmos.Components;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Cloning;
using Content.Server.GameTicking.Rules;
using Content.Server.Polymorph.Systems;
using Content.Shared.ADT.NightVision;
using Content.Shared.ADT.Vampire;
using Content.Shared.ADT.Vampire.Components;
using Content.Shared.ADT.Vampire.Prototypes;
using Content.Shared.EntityEffects.Effects.StatusEffects;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs.Components;
using Content.Shared.Polymorph;
using Content.Shared.Popups;
using Content.Shared.Throwing;
using Robust.Server.GameObjects;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Vampire;

public sealed partial class VampireSystem : SharedVampireSystem
{
    [Dependency] private AntagSelectionSystem _antag = default!;
    [Dependency] private AtmosphereSystem _atmosphere = default!;
    [Dependency] private CloningSystem _cloning = default!;
    [Dependency] private ADTDiseaseSystem _disease = default!;
    [Dependency] private SchizophreniaSystem _hallucinations = default!;
    [Dependency] private PolymorphSystem _polymorph = default!;
    [Dependency] private VampireRuleSystem _vampireRule = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<VampireComponent, PolymorphedEvent>(OnVampirePolymorphed);
        SubscribeLocalEvent<VampirePolymorphComponent, PolymorphedEvent>(OnFormReverted);
        SubscribeLocalEvent<StunOtherOnHitComponent, ThrowDoHitEvent>(OnStunOtherOnHit);
        SubscribeLocalEvent<VampireComponent, VampireCreatedEvent>(OnVampireCreated);
        SubscribeLocalEvent<VampireComponent, VampireVitaeGainedEvent>(OnVitaeGained);
        SubscribeLocalEvent<VampireComponent, VampireClassSelectedEvent>(OnClassSelected);
        SubscribeLocalEvent<VampireComponent, VampireThrallEnslavedEvent>(OnThrallEnslaved);
        SubscribeLocalEvent<VampireComponent, VampireGoonDiseaseActionEvent>(OnGoonDisease);
    }

    private void OnVampireCreated(Entity<VampireComponent> vampire, ref VampireCreatedEvent args)
    {
        _vampireRule.InitVampireRecord(vampire);

        if (args.Inferior)
            _antag.SendBriefing(vampire, Loc.GetString("free-vampire-greeting"), Color.Purple, vampire.Comp.ConversionSound);
    }

    private void OnVitaeGained(Entity<VampireComponent> vampire, ref VampireVitaeGainedEvent args)
    {
        _vampireRule.RecordBloodDrank(vampire, args.Amount);
    }

    private void OnClassSelected(Entity<VampireComponent> vampire, ref VampireClassSelectedEvent args)
    {
        _vampireRule.RecordClassSelected(vampire, args.Class);
    }

    private void OnThrallEnslaved(Entity<VampireComponent> vampire, ref VampireThrallEnslavedEvent args)
    {
        _antag.SendBriefing(args.Thrall, Loc.GetString("thrall-greeting"), Color.Red, vampire.Comp.ConversionSound);
    }

    private void OnGoonDisease(Entity<VampireComponent> ent, ref VampireGoonDiseaseActionEvent args)
    {
        if (args.Handled)
            return;

        if (!IsValidVariantTarget(args.Target) || _disease.Contract(args.Target, args.Disease) == null)
        {
            Popup.PopupEntity(Loc.GetString("vampire-disease-failed"), ent, ent, PopupType.SmallCaution);
            return;
        }

        args.Handled = true;
        Popup.PopupEntity(Loc.GetString("vampire-disease-success"), ent, ent, PopupType.Small);
    }

    protected override bool TryPolymorphVampire(EntityUid uid, ProtoId<PolymorphPrototype> proto, out EntityUid? polymorphed)
    {
        polymorphed = _polymorph.PolymorphEntity(uid, proto);
        if (polymorphed == null)
            return false;

        if (TryComp<VampireComponent>(uid, out var vampire))
        {
            EnsureComp<VampirePolymorphComponent>(polymorphed.Value).Body = uid;
            AddActionsToForm((uid, vampire), polymorphed.Value);
        }

        return true;
    }

    protected override void RevertPolymorph(EntityUid polymorphed)
    {
        _polymorph.Revert(polymorphed);
    }

    private void AddActionsToForm(Entity<VampireComponent> vampire, EntityUid form)
    {
        foreach (var action in vampire.Comp.ActionEntities)
        {
            if (Prototype(action) is { } proto && vampire.Comp.FormExcludedActions.Contains(proto.ID))
                continue;

            Actions.AddActionDirect(form, action);
        }
    }

    private void OnVampirePolymorphed(Entity<VampireComponent> ent, ref PolymorphedEvent args)
    {
        if (args.IsRevert)
            return;

        if (TryComp<EyeComponent>(ent, out var fromEye) && TryComp<EyeComponent>(args.NewEntity, out var toEye))
            Eye.SetDrawFov(args.NewEntity, fromEye.DrawFov, toEye);

        if (!TryComp<NightVisionComponent>(ent, out var vision))
            return;

        var formVision = EnsureComp<NightVisionComponent>(args.NewEntity);
        NightVision.SetVision((args.NewEntity, formVision), vision.Shader, vision.EffectPrototype, vision.Tint, vision.Overlay, vision.Innate);
        NightVision.SetActive((args.NewEntity, formVision), vision.State == NightVisionState.Full, vision.Overlay);
        NightVision.SetToggleAction((args.NewEntity, formVision), vision.ToggleAction);
    }

    private void OnFormReverted(Entity<VampirePolymorphComponent> ent, ref PolymorphedEvent args)
    {
        if (!args.IsRevert)
            return;

        if (TryComp<VampireComponent>(args.NewEntity, out var vampire))
        {
            foreach (var action in vampire.ActionEntities)
            {
                SetFormActionActive(action, false);
                Actions.AddActionDirect(args.NewEntity, action);
            }
        }

        if (TryComp<NightVisionComponent>(ent, out var formVision) && TryComp<NightVisionComponent>(args.NewEntity, out var bodyVision))
            NightVision.SetActive((args.NewEntity, bodyVision), formVision.State == NightVisionState.Full, bodyVision.Overlay);
    }

    protected override void CoolSurroundingAtmosphere(EntityUid uid, float targetTemperature, float coolingRate)
    {
        if (_atmosphere.GetContainingMixture(uid, excite: true) is not { } mixture)
            return;

        var delta = targetTemperature - mixture.Temperature;
        if (delta >= 0)
            return;

        var heatCapacity = _atmosphere.GetHeatCapacity(mixture, true);
        _atmosphere.AddHeat(mixture, -Math.Min(Math.Abs(delta) * heatCapacity, coolingRate));
    }

    private void OnStunOtherOnHit(Entity<StunOtherOnHitComponent> ent, ref ThrowDoHitEvent args)
    {
        if (HasComp<MobStateComponent>(args.Target))
            Stun.TryAddStunDuration(args.Target, ent.Comp.Duration, visualized: true);
    }

    protected override void AddVampireHallucinations(EntityUid target, string key, float time)
    {
        _hallucinations.AddOrAdjustHallucinations(target, key, time, StatusEffectMetabolismType.Set);
    }

    protected override bool TrySpawnDecoy(EntityUid vampire, VampireDeployDecoyActionEvent args, [NotNullWhen(true)] out EntityUid? clone)
    {
        return _cloning.TryCloning(vampire, TransformSys.GetMapCoordinates(vampire), args.Settings, out clone);
    }

    public bool SetClass(EntityUid uid, ProtoId<VampireClassPrototype> classId)
    {
        if (!TryComp<VampireComponent>(uid, out var vampire))
            return false;

        return TrySelectClass((uid, vampire), classId, true);
    }
}
