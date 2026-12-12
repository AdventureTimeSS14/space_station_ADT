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
using Content.Shared.Coordinates;
using Content.Shared.DoAfter;
using Content.Shared.Humanoid;
using Content.Shared.Jittering;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Tag;
using Robust.Shared.Prototypes;
using Robust.Shared.Spawners;

namespace Content.Shared.ADT.Vampire;

public abstract partial class SharedVampireSystem
{
    [Dependency] private SharedJitteringSystem _jittering = default!;
    [Dependency] private TagSystem _tag = default!;

    private void InitializeVariants()
    {
        SubscribeLocalEvent<VampireComponent, VampireBlinkActionEvent>(OnBlink);
        SubscribeLocalEvent<VampireComponent, VampireHypnotiseActionEvent>(OnHypnotise);
        SubscribeLocalEvent<VampireComponent, VampireHypnotiseDoAfterEvent>(OnHypnotiseDoAfter);
        SubscribeLocalEvent<VampireComponent, VampireScreechActionEvent>(OnScreech);
    }

    protected bool IsValidVariantTarget(EntityUid target)
    {
        return HasComp<HumanoidProfileComponent>(target)
            && !MobState.IsDead(target)
            && !HasComp<VampireComponent>(target)
            && !HasComp<ThrallComponent>(target);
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

            if (args.DepartureEffect is { } departureEffect)
                PredictedSpawnAtPosition(departureEffect, coords);

            TransformSys.SetCoordinates(ent, target);

            if (args.ArrivalEffect is { } arrivalEffect)
                PredictedSpawnAttachedTo(arrivalEffect, ent.Owner.ToCoordinates());

            PlayImpact(ent, args.Impact);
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

        var completion = new VampireHypnotiseDoAfterEvent(cost, args.SleepTime, args.SleepStatusEffect);
        var doAfter = new DoAfterArgs(EntityManager, ent, args.Delay, completion, ent, args.Target)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            MovementThreshold = 0.05f,
            DistanceThreshold = 1.5f,
            NeedHand = true
        };

        if (DoAfter.TryStartDoAfter(doAfter, out var id))
        {
            if (DoAfter.IsRunning(id) && args.Effect is { } effectPrototype)
            {
                var effect = PredictedSpawnAttachedTo(effectPrototype, args.Target.ToCoordinates());
                Comp<TimedDespawnComponent>(effect).Lifetime = (float) doAfter.Delay.TotalSeconds;
                completion.Effect = GetNetEntity(effect);
            }

            args.Handled = true;
        }
    }

    private void OnHypnotiseDoAfter(Entity<VampireComponent> ent, ref VampireHypnotiseDoAfterEvent args)
    {
        if (TryGetEntity(args.Effect, out var effect))
            PredictedQueueDel(effect);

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
        PlayImpact(ent, args.Impact);

        foreach (var window in Lookup.GetEntitiesInRange<DamageableComponent>(coords, args.Range))
        {
            if (_tag.HasTag(window.Owner, args.WindowTag))
                Damage.TryChangeDamage(window.Owner, args.WindowDamage, true, origin: ent);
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
