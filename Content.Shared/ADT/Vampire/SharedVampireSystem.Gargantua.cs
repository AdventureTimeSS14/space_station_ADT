// SPDX-FileCopyrightText: 2021-2026 Corvax
// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using System.Numerics;
using Content.Shared.ADT.Interaction.Components;
using Content.Shared.ADT.Vampire.Components;
using Content.Shared.Body;
using Content.Shared.CombatMode;
using Content.Shared.Coordinates;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Ensnaring.Components;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Popups;
using Content.Shared.Prying.Components;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Melee;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Shared.ADT.Vampire;

public abstract partial class SharedVampireSystem
{
    private void InitializeGargantua()
    {
        SubscribeLocalEvent<VampireComponent, VampireBloodSwellActionEvent>(OnBloodSwell);
        SubscribeLocalEvent<VampireComponent, VampireBloodRushActionEvent>(OnBloodRush);
        SubscribeLocalEvent<VampireComponent, VampireSeismicStompActionEvent>(OnSeismicStomp);
        SubscribeLocalEvent<VampireComponent, VampireOverwhelmingForceActionEvent>(OnOverwhelmingForce);
        SubscribeLocalEvent<VampireComponent, VampireDemonicGraspActionEvent>(OnDemonicGrasp);
        SubscribeLocalEvent<VampireComponent, VampireChargeActionEvent>(OnCharge);
        SubscribeLocalEvent<VampireChargingComponent, StopThrowEvent>(OnChargeStopped);
        SubscribeLocalEvent<VampireBloodSwellComponent, ComponentShutdown>(OnBloodSwellShutdown);
    }

    private bool CheckLegsFree(EntityUid uid)
    {
        if (!_ensnareable.IsEnsnared(uid))
            return true;

        Popup.PopupEntity(Loc.GetString("vampire-legs-ensnared"), uid, uid, PopupType.Medium);
        return false;
    }

    private void OnBloodSwell(Entity<VampireComponent> ent, ref VampireBloodSwellActionEvent args)
    {
        if (args.Handled)
            return;

        if (HasComp<VampireBloodSwellComponent>(ent))
        {
            Popup.PopupEntity(Loc.GetString("vampire-blood-swell-already"), ent, ent, PopupType.SmallCaution);
            return;
        }

        args.Handled = true;

        if (Net.IsClient)
            return;

        var swell = EnsureComp<VampireBloodSwellComponent>(ent);
        swell.EndTime = Timing.CurTime + args.Time;
        swell.NextStunReduction = Timing.CurTime;
        swell.Advanced = args.Advanced;
        swell.BonusDamageType = args.BonusDamageType;

        EnsureComp<BlockCombatModeInteractComponent>(ent);

        if (TryComp<MeleeWeaponComponent>(ent, out var melee))
        {
            swell.HadMelee = true;
            swell.OldAutoAttack = melee.AutoAttack;
            swell.OldAttackRate = melee.AttackRate;
            swell.HadBonusDamage = melee.Damage.DamageDict.TryGetValue(args.BonusDamageType, out var oldDamage);
            swell.OldBonusDamage = oldDamage;

            melee.AutoAttack = true;
            melee.AttackRate = args.AttackRate;
            melee.Damage.DamageDict[args.BonusDamageType] = oldDamage + args.BonusDamageAmount;
            Dirty(ent, melee);
        }

        if (args.Advanced)
        {
            var hadResistance = TryComp<StaminaResistanceComponent>(ent, out var resistance);
            swell.HadStaminaResistance = hadResistance;
            swell.OldStaminaCoefficient = resistance?.DamageCoefficient ?? 1f;
            swell.OldStaminaWorn = resistance?.Worn ?? false;

            resistance ??= EnsureComp<StaminaResistanceComponent>(ent);
            resistance.DamageCoefficient = swell.StaminaCoefficient;
            resistance.Worn = false;
            Dirty(ent, resistance);

            Damage.SetDamageModifierSetId(ent.Owner, args.AdvancedModifierSet);
        }

        Dirty(ent, swell);
        if (args.Effect is { } effectPrototype)
            swell.EffectUid = PredictedSpawnAttachedTo(effectPrototype, ent.Owner.ToCoordinates());
    }

    private void UpdateBloodSwell()
    {
        var now = Timing.CurTime;
        var query = EntityQueryEnumerator<VampireBloodSwellComponent>();
        while (query.MoveNext(out var uid, out var swell))
        {
            if (now >= swell.EndTime)
            {
                EndBloodSwell((uid, swell));
                continue;
            }

            if (now < swell.NextStunReduction)
                continue;

            swell.NextStunReduction = now + swell.StunReductionInterval;
            Status.TryRemoveTime(uid, SharedStunSystem.StunId, swell.StunReduction);
            Stun.AddKnockdownTime(uid, -swell.StunReduction);
        }
    }

    private void EndBloodSwell(Entity<VampireBloodSwellComponent> ent)
    {
        if (ent.Comp.HadMelee && TryComp<MeleeWeaponComponent>(ent, out var melee))
        {
            if (ent.Comp.HadBonusDamage)
                melee.Damage.DamageDict[ent.Comp.BonusDamageType] = ent.Comp.OldBonusDamage;
            else
                melee.Damage.DamageDict.Remove(ent.Comp.BonusDamageType);

            melee.AutoAttack = ent.Comp.OldAutoAttack;
            melee.AttackRate = ent.Comp.OldAttackRate;
            Dirty(ent, melee);
        }

        if (ent.Comp.Advanced)
        {
            Damage.SetDamageModifierSetId(ent.Owner, CompOrNull<VampireBodyComponent>(ent)?.DamageModifierSet);

            if (!ent.Comp.HadStaminaResistance)
            {
                RemComp<StaminaResistanceComponent>(ent);
            }
            else if (TryComp<StaminaResistanceComponent>(ent, out var resistance))
            {
                resistance.DamageCoefficient = ent.Comp.OldStaminaCoefficient;
                resistance.Worn = ent.Comp.OldStaminaWorn;
                Dirty(ent, resistance);
            }
        }

        RemComp<BlockCombatModeInteractComponent>(ent);
        RemComp<VampireBloodSwellComponent>(ent);
        Popup.PopupEntity(Loc.GetString("vampire-blood-swell-end"), ent, ent, PopupType.Medium);
    }

    private void OnBloodRush(Entity<VampireComponent> ent, ref VampireBloodRushActionEvent args)
    {
        if (args.Handled)
            return;

        var rush = EnsureComp<VampireBloodRushComponent>(ent);
        rush.EndTime = Timing.CurTime + (HasTruePower(ent) ? args.Time * 2 : args.Time);
        Dirty(ent, rush);
        MovementSpeed.RefreshMovementSpeedModifiers(ent.Owner);
        args.Handled = true;
    }

    private void UpdateBloodRush()
    {
        var now = Timing.CurTime;
        var query = EntityQueryEnumerator<VampireBloodRushComponent>();
        while (query.MoveNext(out var uid, out var rush))
        {
            if (now < rush.EndTime)
                continue;

            RemComp<VampireBloodRushComponent>(uid);
            MovementSpeed.RefreshMovementSpeedModifiers(uid);
        }
    }

    private void OnSeismicStomp(Entity<VampireComponent> ent, ref VampireSeismicStompActionEvent args)
    {
        if (args.Handled || !CheckLegsFree(ent))
            return;

        args.Handled = true;
        Audio.PlayPredicted(args.Sound, ent, ent);
        PlayImpact(ent, args.Impact);

        var position = TransformSys.GetWorldPosition(ent);

        if (Net.IsServer && TransformSys.GetGrid(ent.Owner) is { } gridUid && TryComp<MapGridComponent>(gridUid, out var grid))
        {
            foreach (var tile in Map.GetTilesIntersecting(gridUid, grid, Box2.CenteredAround(position, new Vector2(6, 6)), ignoreEmpty: true))
            {
                if (Random.Prob(0.5f))
                    Tile.PryTile(tile);
            }
        }

        foreach (var body in Lookup.GetEntitiesInRange<BodyComponent>(Transform(ent).Coordinates, 3f))
        {
            if (body.Owner == ent.Owner || IsProtectedByFaith(body, ent) || !TryComp<PhysicsComponent>(body, out var physics))
                continue;

            var direction = (TransformSys.GetWorldPosition(body) - position).Normalized();
            var force = physics.Mass <= 50f ? 20f : 10f;
            Throwing.TryThrow(body, direction * (force / 2), force);
            Stun.TryKnockdown(body.Owner, TimeSpan.FromSeconds(2), true, true, false);
        }
    }

    private void OnOverwhelmingForce(Entity<VampireComponent> ent, ref VampireOverwhelmingForceActionEvent args)
    {
        if (args.Handled || !CheckLegsFree(ent))
            return;

        args.Toggle = true;
        args.Handled = true;

        if (Net.IsClient)
            return;

        if (HasComp<PryingComponent>(ent))
        {
            PredictedQueueDel(ent.Comp.ForceEffectUid);
            ent.Comp.ForceEffectUid = null;
            RemComp<PryingComponent>(ent);
            EnsureComp<EnsnareableComponent>(ent);
            EnsureComp<PullableComponent>(ent);
            return;
        }

        var prying = EnsureComp<PryingComponent>(ent);
        prying.PryPowered = true;
        prying.Force = true;
        prying.SpeedModifier = 2.5f;
        Dirty(ent, prying);

        RemComp<EnsnareableComponent>(ent);
        RemComp<PullableComponent>(ent);
        if (args.Effect is { } effectPrototype)
            ent.Comp.ForceEffectUid = PredictedSpawnAttachedTo(effectPrototype, ent.Owner.ToCoordinates());
    }

    private void OnDemonicGrasp(Entity<VampireComponent> ent, ref VampireDemonicGraspActionEvent args)
    {
        if (args.Handled || !TryComp<CombatModeComponent>(ent, out var combat) || IsProtectedByFaith(args.Target, ent))
            return;

        var direction = (TransformSys.GetWorldPosition(ent) - TransformSys.GetWorldPosition(args.Target)).Normalized();
        if (!combat.IsInCombatMode)
            direction = -direction;

        if (HasComp<PhysicsComponent>(args.Target))
        {
            Throwing.TryThrow(args.Target, direction * 3);
            Stun.TryUpdateStunDuration(args.Target, TimeSpan.FromSeconds(3));
        }

        args.Handled = true;
    }

    private void OnCharge(Entity<VampireComponent> ent, ref VampireChargeActionEvent args)
    {
        if (args.Handled || !CheckLegsFree(ent))
            return;

        var position = TransformSys.GetWorldPosition(ent);
        var target = TransformSys.ToMapCoordinates(args.Target).Position;
        var delta = target - position;
        if (delta.IsLengthZero())
            return;

        var direction = delta.Normalized();
        var distance = args.Distance;

        if (Net.IsServer)
        {
            var charging = EnsureComp<VampireChargingComponent>(ent);
            charging.Added = new ComponentRegistry();
            foreach (var (name, entry) in args.EnsurableComponents)
            {
                if (!EntityManager.HasComponent(ent, entry.Component.GetType()))
                    charging.Added.Add(name, entry);
            }
            charging.Impact = args.Impact;
            charging.EndTime = Timing.CurTime + TimeSpan.FromSeconds(distance / args.Speed + 0.5f);
            EntityManager.AddComponents(ent, charging.Added, false);
        }

        Dash(ent, position + direction * distance, distance, args.Speed);
        Audio.PlayPredicted(args.Sound, ent, ent);
        args.Handled = true;
    }

    private void OnChargeStopped(Entity<VampireChargingComponent> ent, ref StopThrowEvent args)
    {
        EndCharge(ent);
    }

    private void EndCharge(Entity<VampireChargingComponent> ent)
    {
        if (Net.IsClient)
            return;

        PlayImpact(ent, ent.Comp.Impact, false);
        EntityManager.RemoveComponents(ent, ent.Comp.Added);
        RemCompDeferred<VampireChargingComponent>(ent);
    }

    private void UpdateCharging()
    {
        var now = Timing.CurTime;
        var query = EntityQueryEnumerator<VampireChargingComponent>();
        while (query.MoveNext(out var uid, out var charging))
        {
            if (now >= charging.EndTime)
                EndCharge((uid, charging));
        }
    }

    private void OnBloodSwellShutdown(Entity<VampireBloodSwellComponent> ent, ref ComponentShutdown args)
    {
        PredictedQueueDel(ent.Comp.EffectUid);
    }
}
