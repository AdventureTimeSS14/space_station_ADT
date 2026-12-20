// SPDX-FileCopyrightText: 2021-2026 Corvax
// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using System.Linq;
using System.Numerics;
using Content.Shared.ADT.Vampire.Components;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Clothing;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Fluids.Components;
using Content.Shared.Humanoid;
using Content.Shared.Localizations;
using Content.Shared.Mobs.Components;
using Content.Shared.Polymorph;
using Content.Shared.Popups;
using Content.Shared.Roles;
using Content.Shared.Standing;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Vampire;

public abstract partial class SharedVampireSystem
{
    [Dependency] private LoadoutSystem _loadout = default!;

    private void InitializeHemomancer()
    {
        SubscribeLocalEvent<VampireClawsComponent, MeleeHitEvent>(OnClawsHit);
        SubscribeLocalEvent<VampireClawsComponent, BeforeDamageChangedEvent>(OnClawsBeforeDamage);

        SubscribeLocalEvent<VampireComponent, VampireClawsActionEvent>(OnClaws);
        SubscribeLocalEvent<VampireComponent, VampireBloodTentacleAction>(OnBloodTendrils);
        SubscribeLocalEvent<VampireComponent, VampireBloodBarrierActionEvent>(OnBloodBarrier);
        SubscribeLocalEvent<VampireComponent, VampireSanguinePoolActionEvent>(OnSanguinePool);
        SubscribeLocalEvent<VampireComponent, VampirePredatorSensesActionEvent>(OnPredatorSenses);
        SubscribeLocalEvent<VampireComponent, VampireBloodEruptionActionEvent>(OnBloodEruption);
        SubscribeLocalEvent<VampireComponent, VampireBloodBringersRiteActionEvent>(OnBloodBringersRite);
    }

    private void OnClawsHit(Entity<VampireClawsComponent> ent, ref MeleeHitEvent args)
    {
        if (args.HitEntities.Count == 0 || !TryGetVampire(args.User, out var vampire))
            return;

        foreach (var hit in args.HitEntities)
        {
            if (!HasComp<BloodstreamComponent>(hit) || hit == args.User)
                continue;

            Damage.TryChangeDamage(args.User, ent.Comp.Damage, true, false, origin: ent);
            _stamina.TakeStaminaDamage(args.User, ent.Comp.StaminaMod, visual: false);
            Bloodstream.TryModifyBloodLevel(args.User, ent.Comp.ModifyBloodLevel);
            Bloodstream.TryModifyBleedAmount(args.User, ent.Comp.BloodlossModifier);

            if (!MobState.IsDead(hit))
                AddBlood(vampire.Value, ent.Comp.BloodStealAmount);
        }
    }

    private void OnClawsBeforeDamage(Entity<VampireClawsComponent> ent, ref BeforeDamageChangedEvent args)
    {
        var holder = Transform(ent).ParentUid;
        if (GetTruePower(holder) is { Active: true })
            args.Cancelled = true;
    }

    private void OnClaws(Entity<VampireComponent> ent, ref VampireClawsActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        if (Net.IsClient)
            return;

        var dropEvent = new DropHandItemsEvent();
        RaiseLocalEvent(ent, ref dropEvent);
        _loadout.Equip(ent, new List<ProtoId<StartingGearPrototype>> { args.ProtoId }, null);
    }

    private void OnBloodTendrils(Entity<VampireComponent> ent, ref VampireBloodTentacleAction args)
    {
        if (args.Handled)
            return;

        var coords = args.Target;
        var positions = new List<EntityCoordinates> { coords };
        var directions = args.OffsetDirections.ToList();
        var random = SharedRandomExtensionsPredicted(ent);

        for (var i = 0; i < args.ExtraSpawns && directions.Count > 0; i++)
        {
            var index = random.Next(directions.Count);
            var direction = directions[index];
            directions.RemoveAt(index);
            positions.Add(coords.Offset(direction.ToVec().Normalized()));
        }

        foreach (var position in positions)
        {
            if (TransformSys.GetGrid(position) is not { } grid || !TryComp<Robust.Shared.Map.Components.MapGridComponent>(grid, out var gridComp))
                continue;

            if (!Map.TryGetTileRef(grid, gridComp, position, out var tileRef)
                || Turf.IsTileBlocked(tileRef, Content.Shared.Physics.CollisionGroup.Impassable))
                continue;

            PredictedSpawnAtPosition(args.EntityId, position);
        }

        args.Handled = true;
    }

    private void OnBloodBarrier(Entity<VampireComponent> ent, ref VampireBloodBarrierActionEvent args)
    {
        if (args.Handled)
            return;

        var direction = Transform(ent).LocalRotation.ToWorldVec().Normalized();
        var perpendicular = new Vector2(-direction.Y, direction.X);

        var spawned = 0;
        for (var i = -1; i <= 1; i++)
        {
            if (TrySpawnBlocking(args.Target.Offset(perpendicular * i), args.EntityId, ent))
                spawned++;
        }

        if (spawned == 0)
            SkipCharge(args.Action);

        args.Handled = true;
    }

    private void OnSanguinePool(Entity<VampireComponent> ent, ref VampireSanguinePoolActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        if (TryRevertForm(args.Performer, null))
        {
            SkipCharge(args.Action);
            return;
        }

        if (Net.IsClient)
            return;

        if (!TryPolymorphVampire(ent, args.PolymorphProto, out _))
        {
            SkipCharge(args.Action);
            return;
        }

        SetFormActionActive(args.Action, true);

        Bloodstream.TryModifyBloodLevel(ent.Owner, -100f);
    }

    private void OnPredatorSenses(Entity<VampireComponent> ent, ref VampirePredatorSensesActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        foreach (var humanoid in Lookup.GetEntitiesInRange<HumanoidProfileComponent>(Transform(ent).Coordinates, 6f))
        {
            if (humanoid.Owner == ent.Owner || MobState.IsIncapacitated(humanoid))
                continue;

            PredictedSpawnAtPosition(args.EntityId, Transform(humanoid).Coordinates);
            Audio.PlayPredicted(args.Sound, humanoid, ent);
            Popup.PopupEntity(Loc.GetString("vampire-predator-senses-puddle"), humanoid, humanoid, PopupType.SmallCaution);
            Stun.TryUpdateParalyzeDuration(humanoid, TimeSpan.FromSeconds(4));
            return;
        }

        if (Net.IsClient)
            return;

        if (FindClosestHumanoidOnMap(ent) is { } closest)
        {
            var direction = (TransformSys.GetWorldPosition(closest) - TransformSys.GetWorldPosition(ent)).GetDir();
            var directionString = ContentLocalizationManager.FormatDirection(direction).ToLower();
            Popup.PopupEntity(Loc.GetString("vampire-predator-senses-warning", ("direction", directionString)), ent, ent, PopupType.Medium);
        }
        else
        {
            Popup.PopupEntity(Loc.GetString("vampire-predator-senses-nobody"), ent, ent, PopupType.SmallCaution);
        }
    }

    private EntityUid? FindClosestHumanoidOnMap(EntityUid source)
    {
        var sourceXform = Transform(source);
        var sourcePos = TransformSys.GetWorldPosition(sourceXform);
        EntityUid? closest = null;
        var closestDistance = float.MaxValue;

        var query = EntityQueryEnumerator<HumanoidProfileComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var xform))
        {
            if (uid == source || xform.MapID != sourceXform.MapID || MobState.IsIncapacitated(uid))
                continue;

            var distance = (TransformSys.GetWorldPosition(xform) - sourcePos).LengthSquared();
            if (distance >= closestDistance)
                continue;

            closestDistance = distance;
            closest = uid;
        }

        return closest;
    }

    private void OnBloodEruption(Entity<VampireComponent> ent, ref VampireBloodEruptionActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        PlayImpact(ent, args.Impact);
        var reagents = args.Reagents;
        foreach (var puddle in Lookup.GetEntitiesInRange<PuddleComponent>(Transform(ent).Coordinates, 4f))
        {
            if (!TryComp<SolutionComponent>(puddle.Owner, out var solution)
                || !solution.Solution.Contents.Any(r => reagents.Contains(r.Reagent.Prototype)))
                continue;

            if (args.Effect is { } effectPrototype)
                PredictedSpawnAtPosition(effectPrototype, Transform(puddle).Coordinates);

            foreach (var target in Lookup.GetEntitiesInRange<DamageableComponent>(Transform(puddle).Coordinates, 0.1f))
            {
                if (target.Owner == ent.Owner || IsProtectedByFaith(target, ent))
                    continue;

                Damage.TryChangeDamage(target.Owner, args.Damage, origin: ent);
                Stun.TryUpdateParalyzeDuration(target.Owner, TimeSpan.FromSeconds(3));
                Popup.PopupEntity(Loc.GetString("vampire-blood-eruption-effect-message"), target, target, PopupType.MediumCaution);
            }
        }
    }

    private void OnBloodBringersRite(Entity<VampireComponent> ent, ref VampireBloodBringersRiteActionEvent args)
    {
        if (args.Handled || !StartUltimate(ent, args.Action, args.Alert))
            return;

        args.Toggle = true;
        args.Handled = true;
    }

    private void BloodBringersRiteTick(Entity<VampireComponent> ent, VampireBloodBringersRiteActionEvent args, FixedPoint2 cost)
    {
        var nearby = Lookup.GetEntitiesInRange<MobStateComponent>(Transform(ent).Coordinates, 7f)
            .Where(e => e.Owner != ent.Owner && !MobState.IsDead(e.Owner))
            .ToList();

        if (nearby.Count == 0)
            return;

        GroupHeal.Heal(ent.Owner, args.Heal, args.HealGroups, nearby.Count, false, ent);
        _stamina.TakeStaminaDamage(ent, args.StaminaMod * nearby.Count, visual: false);

        foreach (var target in nearby)
        {
            if (HasComp<VampireComponent>(target.Owner) || IsProtectedByFaith(target.Owner, ent))
                continue;

            Audio.PlayPvs(args.Sound, target);
            Bloodstream.TryBleedOut(target.Owner, cost);
            Popup.PopupEntity(Loc.GetString("vampire-blood-true-power-affected"), target, target, PopupType.SmallCaution);
        }
    }

    protected Robust.Shared.Random.IRobustRandom SharedRandomExtensionsPredicted(EntityUid uid)
    {
        return Content.Shared.Random.Helpers.SharedRandomExtensions.PredictedRandom(Timing, GetNetEntity(uid));
    }

    protected virtual bool TryPolymorphVampire(EntityUid uid, ProtoId<PolymorphPrototype> proto, out EntityUid? polymorphed)
    {
        polymorphed = null;
        return false;
    }

    protected virtual void RevertPolymorph(EntityUid polymorphed)
    {
    }
}
