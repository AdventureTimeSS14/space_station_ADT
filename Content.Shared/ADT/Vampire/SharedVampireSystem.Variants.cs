// SPDX-FileCopyrightText: 2021-2026 Corvax
// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using Content.Shared.ADT.Vampire.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.DoAfter;
using Content.Shared.Humanoid;
using Content.Shared.Jittering;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Tag;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Vampire;

public abstract partial class SharedVampireSystem
{
    [Dependency] private SharedJitteringSystem _jittering = default!;
    [Dependency] private TagSystem _tag = default!;

    private void InitializeVariants()
    {
        SubscribeLocalEvent<VampireComponent, VampireGoonDiseaseActionEvent>(OnGoonDisease);
        SubscribeLocalEvent<VampireComponent, VampireBlinkActionEvent>(OnBlink);
        SubscribeLocalEvent<VampireComponent, VampireHypnotiseActionEvent>(OnHypnotise);
        SubscribeLocalEvent<VampireComponent, VampireHypnotiseDoAfterEvent>(OnHypnotiseDoAfter);
        SubscribeLocalEvent<VampireComponent, VampireScreechActionEvent>(OnScreech);
    }

    private bool IsValidVariantTarget(EntityUid target)
    {
        return HasComp<HumanoidProfileComponent>(target)
            && !MobState.IsDead(target)
            && !HasComp<VampireComponent>(target)
            && !HasComp<ThrallComponent>(target);
    }

    private void OnGoonDisease(Entity<VampireComponent> ent, ref VampireGoonDiseaseActionEvent args)
    {
        if (args.Handled)
            return;

        if (!IsValidVariantTarget(args.Target))
        {
            Popup.PopupEntity(Loc.GetString("vampire-disease-failed"), ent, ent, PopupType.SmallCaution);
            return;
        }

        args.Handled = true;

        if (Net.IsClient)
            return;

        if (!TryContractDisease(args.Target, args.Disease))
        {
            SkipCharge(args.Action);
            Popup.PopupEntity(Loc.GetString("vampire-disease-failed"), ent, ent, PopupType.SmallCaution);
            return;
        }

        Popup.PopupEntity(Loc.GetString("vampire-disease-success"), ent, ent, PopupType.Small);
    }

    protected virtual bool TryContractDisease(EntityUid target, ProtoId<Content.Shared.ADT.Virology.Prototypes.ADTDiseasePrototype> disease)
    {
        return false;
    }

    private void OnBlink(Entity<VampireComponent> ent, ref VampireBlinkActionEvent args)
    {
        if (args.Handled)
            return;

        var coords = Transform(ent).Coordinates;
        var random = SharedRandomExtensionsPredicted(ent);

        for (var i = 0; i < args.Attempts; i++)
        {
            var target = coords.Offset(random.NextAngle().ToVec() * random.NextFloat(args.InnerRadius, args.OuterRadius));

            if (!Interaction.InRangeUnobstructed(ent, target, range: args.OuterRadius,
                    collisionMask: Content.Shared.Physics.CollisionGroup.Impassable, popup: false))
                continue;

            var mapCoords = TransformSys.ToMapCoordinates(target);
            if (!Map.TryFindGridAt(mapCoords, out var gridUid, out var grid)
                || !Map.TryGetTileRef(gridUid, grid, mapCoords.Position, out var tileRef)
                || IsStarlightTile(ent, tileRef))
                continue;

            TransformSys.SetCoordinates(ent, target);
            args.Handled = true;
            return;
        }

        Popup.PopupEntity(Loc.GetString("vampire-teleport-failed"), ent, ent, PopupType.Small);
    }

    private void OnHypnotise(Entity<VampireComponent> ent, ref VampireHypnotiseActionEvent args)
    {
        if (args.Handled)
            return;

        if (!IsValidVariantTarget(args.Target))
        {
            Popup.PopupEntity(Loc.GetString("vampire-hypnotise-failed"), ent, ent, PopupType.SmallCaution);
            return;
        }

        var cost = GetBaseCost(args.Action);
        SkipCharge(args.Action);

        var doAfter = new DoAfterArgs(EntityManager, ent, args.Delay, new VampireHypnotiseDoAfterEvent(cost, args.SleepTime, args.SleepStatusEffect), ent, args.Target)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            MovementThreshold = 0.05f,
            DistanceThreshold = 1.5f,
            NeedHand = true
        };

        if (DoAfter.TryStartDoAfter(doAfter))
            args.Handled = true;
    }

    private void OnHypnotiseDoAfter(Entity<VampireComponent> ent, ref VampireHypnotiseDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Args.Target is not { } target)
            return;

        args.Handled = true;

        if (Net.IsClient || MobState.IsDead(target) || HasComp<VampireComponent>(target))
            return;

        if (!TryUseBlood(ent, args.BloodCost))
            return;

        Status.TryAddStatusEffectDuration(target, args.SleepStatusEffect, args.SleepTime);
        Popup.PopupEntity(Loc.GetString("vampire-hypnotise-success"), ent, ent, PopupType.Small);
        Popup.PopupEntity(Loc.GetString("vampire-hypnotise-target"), target, target, PopupType.MediumCaution);
    }

    private void OnScreech(Entity<VampireComponent> ent, ref VampireScreechActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        var coords = Transform(ent).Coordinates;
        Audio.PlayPredicted(args.Sound, ent, ent);

        foreach (var window in Lookup.GetEntitiesInRange<DamageableComponent>(coords, args.Range))
        {
            if (_tag.HasTag(window.Owner, args.WindowTag))
                Damage.TryChangeDamage(window.Owner, args.WindowDamage, origin: ent);
        }

        foreach (var victim in Lookup.GetEntitiesInRange<MobStateComponent>(coords, args.Range))
        {
            if (victim.Owner == ent.Owner || MobState.IsDead(victim.Owner)
                || HasComp<VampireComponent>(victim.Owner) || HasComp<ThrallComponent>(victim.Owner))
                continue;

            Stun.TryKnockdown(victim.Owner, args.KnockdownTime);
            _jittering.DoJitter(victim.Owner, args.JitterTime, true, 80f, 8f);
            Status.TryAddStatusEffectDuration(victim.Owner, args.StutterStatusEffect, args.StutterTime);
            _stamina.TakeStaminaDamage(victim.Owner, args.StaminaDamage);
        }
    }
}
