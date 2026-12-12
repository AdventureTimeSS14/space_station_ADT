// SPDX-FileCopyrightText: 2021-2026 Corvax
// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Content.Server.ADT.Hallucinations.Systems;
using Content.Server.ADT.Stunnable.Components;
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
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction.Components;
using Content.Shared.Inventory.VirtualItem;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.NPC.Systems;
using Content.Shared.Polymorph;
using Content.Shared.SSDIndicator;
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
    [Dependency] private NpcFactionSystem _faction = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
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

    protected override void SpawnShadowClones(Entity<VampireComponent> ent, VampireShadowBoxingActionEvent args)
    {
        var origin = TransformSys.GetMapCoordinates(ent);
        var destinations = new List<Vector2> { origin.Position };
        var baseAngle = Random.NextAngle();
        for (var i = 0; i < args.Clones; i++)
        {
            var angle = baseAngle + new Angle(Math.Tau * i / args.Clones);
            destinations.Add(origin.Position + angle.ToVec() * args.SplitDistance);
        }

        if (args.SpawnEffect is { } effect)
            SpawnAtPosition(effect, Transform(ent).Coordinates);

        var vampireSlot = Random.Next(destinations.Count);
        var endTime = Timing.CurTime + args.Duration;
        for (var i = 0; i < destinations.Count; i++)
        {
            if (i == vampireSlot || !_cloning.TryCloning(ent, origin, args.CloneSettings, out var clone))
                continue;

            SetupShadowClone(ent, clone.Value, args, endTime);
            Dash(clone.Value, destinations[i], args.SplitDistance, args.SplitSpeed);
        }

        Dash(ent, destinations[vampireSlot], args.SplitDistance, args.SplitSpeed);
    }

    private void SetupShadowClone(Entity<VampireComponent> vampire, EntityUid clone, VampireShadowBoxingActionEvent args, TimeSpan endTime)
    {
        EntityManager.AddComponents(clone, args.CloneComponents);

        var comp = EnsureComp<VampireShadowCloneComponent>(clone);
        comp.Source = vampire;
        comp.Target = args.Target;
        comp.EndTime = endTime;
        comp.MaxRange = args.MaxRange;
        comp.VanishEffect = args.VanishEffect;

        RemComp<SSDIndicatorComponent>(clone);
        RemComp<MindExaminableComponent>(clone);
        _faction.AggroEntity(clone, args.Target);

        foreach (var hand in _hands.EnumerateHands(vampire.Owner))
        {
            if (!_hands.TryGetHeldItem(vampire.Owner, hand, out var held)
                || HasComp<VirtualItemComponent>(held)
                || MetaData(held.Value).EntityPrototype?.ID is not { } proto)
                continue;

            var copy = Spawn(proto, Transform(clone).Coordinates);
            if (!_hands.TryPickup(clone, copy, hand, checkActionBlocker: false, animate: false))
                Del(copy);
        }

        foreach (var item in Inventory.GetHandOrInventoryEntities(clone))
        {
            EnsureComp<UnremoveableComponent>(item);
        }
    }

    public bool SetClass(EntityUid uid, ProtoId<VampireClassPrototype> classId)
    {
        if (!TryComp<VampireComponent>(uid, out var vampire))
            return false;

        return TrySelectClass((uid, vampire), classId, true);
    }
}
