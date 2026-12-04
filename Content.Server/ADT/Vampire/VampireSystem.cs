// SPDX-FileCopyrightText: 2021-2026 Corvax
// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Server.ADT.Hallucinations.Systems;
using Content.Server.ADT.Stunnable.Components;
using Content.Server.ADT.Virology;
using Content.Server.Administration;
using Content.Server.Antag;
using Content.Server.Atmos.Components;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Chat.Managers;
using Content.Server.Cloning;
using Content.Server.GameTicking.Rules;
using Content.Server.Humanoid.Components;
using Content.Server.NPC.HTN;
using Content.Server.Polymorph.Components;
using Content.Server.Polymorph.Systems;
using Content.Server.Prayer;
using Content.Shared.ADT.NightVision;
using Content.Shared.ADT.Vampire;
using Content.Shared.ADT.Vampire.Components;
using Content.Shared.ADT.Vampire.Prototypes;
using Content.Shared.ADT.Virology.Prototypes;
using Content.Shared.Chat;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.EntityEffects.Effects.StatusEffects;
using Content.Shared.FixedPoint;
using Content.Shared.IdentityManagement;
using Content.Shared.Mobs.Components;
using Content.Shared.Polymorph;
using Content.Shared.Throwing;
using Robust.Server.GameObjects;
using Robust.Shared.Audio;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server.ADT.Vampire;

public sealed partial class VampireSystem : SharedVampireSystem
{
    [Dependency] private AntagSelectionSystem _antag = default!;
    [Dependency] private AtmosphereSystem _atmosphere = default!;
    [Dependency] private IChatManager _chatManager = default!;
    [Dependency] private CloningSystem _cloning = default!;
    [Dependency] private ADTDiseaseSystem _disease = default!;
    [Dependency] private SchizophreniaSystem _hallucinations = default!;
    [Dependency] private PolymorphSystem _polymorph = default!;
    [Dependency] private PrayerSystem _prayer = default!;
    [Dependency] private QuickDialogSystem _quickDialog = default!;
    [Dependency] private VampireRuleSystem _vampireRule = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<VampireComponent, PolymorphedEvent>(OnVampirePolymorphed);
        SubscribeLocalEvent<VampirePolymorphComponent, PolymorphedEvent>(OnFormReverted);
        SubscribeLocalEvent<StunOtherOnHitComponent, ThrowDoHitEvent>(OnStunOtherOnHit);
    }

    protected override bool IsPolymorphedForm(EntityUid uid)
    {
        return HasComp<PolymorphedEntityComponent>(uid);
    }

    protected override void OnVampireCreated(Entity<VampireComponent> vampire)
    {
        _vampireRule.InitVampireRecord(vampire);
    }

    protected override void OnVitaeGained(Entity<VampireComponent> vampire, FixedPoint2 amount)
    {
        _vampireRule.RecordBloodDrank(vampire, amount);
    }

    protected override void OnClassSelected(Entity<VampireComponent> vampire, VampireClassPrototype vampireClass)
    {
        _vampireRule.RecordClassSelected(vampire, vampireClass.ID);
    }

    protected override bool IsNonPlayerHumanoid(EntityUid target)
    {
        return HasComp<HTNComponent>(target) || HasComp<RandomHumanoidAppearanceComponent>(target); // TODO FIX SHITASS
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
                Actions.AddActionDirect(args.NewEntity, action);
        }

        if (TryComp<NightVisionComponent>(ent, out var formVision) && TryComp<NightVisionComponent>(args.NewEntity, out var bodyVision))
            NightVision.SetActive((args.NewEntity, bodyVision), formVision.State == NightVisionState.Full, bodyVision.Overlay);
    }

    protected override bool IsLit(EntityUid uid, float range) // SKULL 
    {
        foreach (var light in Lookup.GetEntitiesInRange<PointLightComponent>(Transform(uid).Coordinates, range))
        {
            if (light.Owner != uid && light.Comp.Enabled && light.Comp.Energy > 0f)
                return true;
        }

        return false;
    }

    protected override bool IsLightSource(EntityUid uid)
    {
        return HasComp<PointLightComponent>(uid); // What aa fuuuckkk shiiiiiiiiiiiiiiiiiiiiiiit
    }

    protected override void DamageLightsInRange(EntityUid uid, float radius, DamageSpecifier damage)
    {
        foreach (var light in Lookup.GetEntitiesInRange<PointLightComponent>(Transform(uid).Coordinates, radius))
        {
            if (!HasComp<DamageableComponent>(light) || HasComp<MobStateComponent>(light))
                continue;

            Damage.TryChangeDamage(light.Owner, damage, true, origin: uid);
        }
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

    protected override void OnThrallEnslaved(Entity<VampireComponent> vampire, EntityUid thrall)
    {
        _antag.SendBriefing(thrall, Loc.GetString("thrall-greeting"), Color.Red, vampire.Comp.ConversionSound);
    }

    protected override void OnInferiorVampireCreated(Entity<VampireComponent> target)
    {
        _antag.SendBriefing(target, Loc.GetString("free-vampire-greeting"), Color.Purple, target.Comp.ConversionSound);
    }

    protected override void AddVampireHallucinations(EntityUid target, string key, float time)
    {
        _hallucinations.AddOrAdjustHallucinations(target, key, time, StatusEffectMetabolismType.Set);
    }

    protected override bool TrySpawnDecoy(EntityUid vampire, VampireDeployDecoyActionEvent args, [NotNullWhen(true)] out EntityUid? clone)
    {
        return _cloning.TryCloning(vampire, TransformSys.GetMapCoordinates(vampire), args.Settings, out clone);
    }

    protected override void OpenVampireCommune(EntityUid vampire, ThrallOwnerComponent owner)
    {
        if (!TryComp<ActorComponent>(vampire, out var actor))
            return;

        _quickDialog.OpenDialog(actor.PlayerSession, Loc.GetString("vampire-commune-title"), Loc.GetString("vampire-commune-prompt"),
            (string message) =>
            {
                var finalMessage = string.IsNullOrWhiteSpace(message)
                    ? Loc.GetString("vampire-commune-default-message")
                    : FormattedMessage.EscapeText(message);

                foreach (var thrall in owner.ThrallOwned)
                {
                    if (TryComp<ActorComponent>(thrall, out var thrallActor))
                        _prayer.SendSubtleMessage(thrallActor.PlayerSession, thrallActor.PlayerSession, finalMessage, Loc.GetString("vampire-commune-default-message"));
                }

                var recipients = Filter.Entities([.. owner.ThrallOwned, vampire]);
                _chatManager.ChatMessageToManyFiltered(recipients, ChatChannel.Server, finalMessage, finalMessage, vampire, false, true, null);
            });
    }

    protected override void OpenThrallCommune(EntityUid thrall, EntityUid vampire, ThrallOwnerComponent owner)
    {
        if (!TryComp<ActorComponent>(thrall, out var actor))
            return;

        _quickDialog.OpenDialog(actor.PlayerSession, Loc.GetString("vampire-thrall-commune-title"), Loc.GetString("vampire-thrall-commune-prompt"),
            (string message) =>
            {
                var finalMessage = string.IsNullOrWhiteSpace(message)
                    ? Loc.GetString("vampire-commune-default-message")
                    : FormattedMessage.EscapeText(message);

                var formatted = Loc.GetString("vampire-thrall-commune-message",
                    ("name", Identity.Name(thrall, EntityManager)), ("message", finalMessage));

                var recipients = Filter.Entities([.. owner.ThrallOwned.Where(t => t != thrall), vampire]);
                _chatManager.ChatMessageToManyFiltered(recipients, ChatChannel.Server, formatted, formatted, thrall, false, true, null);
                _chatManager.ChatMessageToOne(ChatChannel.Server, finalMessage, finalMessage, thrall, false, actor.PlayerSession.Channel);
            });
    }

    protected override bool TryContractDisease(EntityUid target, ProtoId<ADTDiseasePrototype> disease)
    {
        return _disease.Contract(target, disease) != null; // TODO DELETE FUCKIN SHIT
    }

    public bool SetClass(EntityUid uid, ProtoId<VampireClassPrototype> classId)
    {
        if (!TryComp<VampireComponent>(uid, out var vampire))
            return false;

        return TrySelectClass((uid, vampire), classId, true);
    }
}
