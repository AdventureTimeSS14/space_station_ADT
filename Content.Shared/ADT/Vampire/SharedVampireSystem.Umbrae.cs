// SPDX-FileCopyrightText: 2021-2026 Corvax
// SPDX-FileCopyrightText: 2024-2026 Wega Team
// SPDX-FileCopyrightText: 2026 Adventure Time SS14 contributors
//
// SPDX-License-Identifier: GPL-3.0-only
//
// Ported from Wega (https://github.com/wega-team/ss14-wega).
// Modified by Adventure Time SS14 in 2026

using Content.Shared.ADT.Vampire.Components;
using Content.Shared.Atmos.Components;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Damage;
using Content.Shared.DoAfter;
using Content.Shared.Coordinates;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Stealth.Components;
using Content.Shared.Stealth;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Vampire;

public abstract partial class SharedVampireSystem
{
    [Dependency] private SharedStealthSystem _stealth = default!;

    private readonly List<(Entity<VampireComponent>, VampireCloakComponent)> _cloaksToUpdate = new();

    private void InitializeUmbrae()
    {
        SubscribeLocalEvent<VampireComponent, VampireCloakOfDarknessActionEvent>(OnCloakOfDarkness);
        SubscribeLocalEvent<VampireComponent, VampireShadowSnareActionEvent>(OnShadowSnare);
        SubscribeLocalEvent<VampireComponent, VampireSoulAnchorActionEvent>(OnSoulAnchor);
        SubscribeLocalEvent<VampireComponent, SoulAnchorDoAfterEvent>(OnSoulAnchorDoAfter);
        SubscribeLocalEvent<VampireComponent, VampireDarkPassageActionEvent>(OnDarkPassage);
        SubscribeLocalEvent<VampireComponent, VampireExtinguishActionEvent>(OnExtinguish);
        SubscribeLocalEvent<VampireComponent, VampireShadowBoxingActionEvent>(OnShadowBoxing);
        SubscribeLocalEvent<VampireComponent, VampireEternalDarknessActionEvent>(OnEternalDarkness);
        SubscribeLocalEvent<VampireCloakComponent, DamageModifyEvent>(OnCloakDamageModify);
        SubscribeLocalEvent<VampireCloakComponent, RefreshMovementSpeedModifiersEvent>(OnCloakRefreshSpeed);
        SubscribeLocalEvent<VampireBloodRushComponent, RefreshMovementSpeedModifiersEvent>(OnBloodRushRefreshSpeed);
    }

    private void OnCloakOfDarkness(Entity<VampireComponent> ent, ref VampireCloakOfDarknessActionEvent args)
    {
        if (args.Handled)
            return;

        args.Toggle = true;
        args.Handled = true;

        if (HasComp<VampireCloakComponent>(ent))
        {
            DisableCloak(ent);
            Popup.PopupEntity(Loc.GetString("vampire-stealth-disabled"), ent, ent, PopupType.Small);
            return;
        }

        var cloak = EnsureComp<VampireCloakComponent>(ent);
        cloak.SpeedModifier = args.SpeedMod;
        cloak.LightCheckRange = args.LightCheckRange;
        cloak.Vulnerability = args.Vulnerability;
        cloak.NextCheck = Timing.CurTime;
        Dirty(ent, cloak);

        var stealth = EnsureComp<StealthComponent>(ent);
        _stealth.SetEnabled(ent, true, stealth);
        _stealth.SetVisibility(ent, 0.8f, stealth);

        Popup.PopupEntity(Loc.GetString("vampire-stealth-enabled"), ent, ent, PopupType.Small);
    }

    private void UpdateCloaks()
    {
        var now = Timing.CurTime;
        var query = EntityQueryEnumerator<VampireCloakComponent, VampireComponent>();
        while (query.MoveNext(out var uid, out var cloak, out var vampire))
        {
            if (now < cloak.NextCheck)
                continue;

            cloak.NextCheck = now + cloak.CheckInterval;
            _cloaksToUpdate.Add(((uid, vampire), cloak));
        }

        foreach (var (vampire, cloak) in _cloaksToUpdate)
        {
            UpdateCloak(vampire, cloak);
        }

        _cloaksToUpdate.Clear();
    }

    private void UpdateCloak(Entity<VampireComponent> ent, VampireCloakComponent cloak)
    {
        if (TryComp<FlammableComponent>(ent, out var flammable) && flammable.OnFire)
        {
            DisableCloak(ent);
            Popup.PopupEntity(Loc.GetString("vampire-cloak-broken-fire"), ent, ent, PopupType.MediumCaution);
            return;
        }

        var inDarkness = GetClass(ent.Comp) is { CloakIgnoresLight: true } || !IsInSpace(ent) && !IsLit(ent, cloak.LightCheckRange);
        if (inDarkness == cloak.InDarkness)
            return;

        cloak.InDarkness = inDarkness;
        Dirty(ent, cloak);

        if (TryComp<StealthComponent>(ent, out var stealth))
            _stealth.SetVisibility(ent, inDarkness ? 0.3f : 0.8f, stealth);

        MovementSpeed.RefreshMovementSpeedModifiers(ent.Owner);
    }

    protected void DisableCloak(Entity<VampireComponent> ent)
    {
        if (!RemComp<VampireCloakComponent>(ent))
            return;

        if (TryComp<StealthComponent>(ent, out var stealth))
            _stealth.SetEnabled(ent, false, stealth);

        if (TryGetVampireAction<VampireCloakOfDarknessActionEvent>(ent.Comp, out var cloakAction))
            Actions.SetToggled(cloakAction, false);

        MovementSpeed.RefreshMovementSpeedModifiers(ent.Owner);
    }

    private void OnCloakRefreshSpeed(Entity<VampireCloakComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (ent.Comp.InDarkness)
            args.ModifySpeed(ent.Comp.SpeedModifier, ent.Comp.SpeedModifier);
    }

    private void OnBloodRushRefreshSpeed(Entity<VampireBloodRushComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        args.ModifySpeed(ent.Comp.SpeedModifier, ent.Comp.SpeedModifier);
    }

    private void OnCloakDamageModify(Entity<VampireCloakComponent> ent, ref DamageModifyEvent args)
    {
        args.Damage = DamageSpecifier.ApplyModifierSet(args.Damage, ent.Comp.Vulnerability);
    }

    private bool IsLit(EntityUid uid, float range)
    {
        foreach (var other in Lookup.GetEntitiesInRange(Transform(uid).Coordinates, range))
        {
            if (other != uid && PointLight.TryGetLight(other, out var light) && light.Enabled && light.Energy > 0f)
                return true;
        }

        return false;
    }

    protected bool IsLightSource(EntityUid uid)
    {
        return PointLight.TryGetLight(uid, out _);
    }

    protected void DamageLightsInRange(EntityUid uid, float radius, DamageSpecifier damage)
    {
        foreach (var other in Lookup.GetEntitiesInRange(Transform(uid).Coordinates, radius))
        {
            if (!PointLight.TryGetLight(other, out _) || !HasComp<DamageableComponent>(other) || HasComp<MobStateComponent>(other))
                continue;

            Damage.TryChangeDamage(other, damage, true, origin: uid);
        }
    }

    protected virtual void CoolSurroundingAtmosphere(EntityUid uid, float targetTemperature, float coolingRate)
    {
    }

    private void OnShadowSnare(Entity<VampireComponent> ent, ref VampireShadowSnareActionEvent args)
    {
        if (args.Handled)
            return;

        if (!TrySpawnBlocking(args.Target, args.EntityId, ent))
            return;

        args.Handled = true;
    }

    private EntityUid? FindSoulAnchor(EntityUid vampire)
    {
        var query = EntityQueryEnumerator<BeaconSoulComponent>();
        while (query.MoveNext(out var uid, out var beacon))
        {
            if (beacon.VampireOwner == vampire)
                return uid;
        }

        return null;
    }

    private void OnSoulAnchor(Entity<VampireComponent> ent, ref VampireSoulAnchorActionEvent args)
    {
        if (args.Handled)
            return;

        var cost = GetBaseCost(args.Action);
        SkipCharge(args.Action);
        args.Handled = true;

        if (FindSoulAnchor(ent) is { } beacon)
        {
            if (!TryUseBlood(ent, cost))
                return;

            if (args.DepartureEffect is { } departureEffect)
                PredictedSpawnAtPosition(departureEffect, Transform(ent).Coordinates);
            TransformSys.SetCoordinates(ent, Transform(beacon).Coordinates);
            if (args.ArrivalEffect is { } arrivalEffect)
                PredictedSpawnAtPosition(arrivalEffect, Transform(ent).Coordinates);
            QueueDel(beacon);
            return;
        }

        DoAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, ent, TimeSpan.FromSeconds(15), new SoulAnchorDoAfterEvent(cost, args.Beacon), ent)
        {
            BreakOnMove = false,
            NeedHand = false,
        });
    }

    private void OnSoulAnchorDoAfter(Entity<VampireComponent> ent, ref SoulAnchorDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;

        if (FindSoulAnchor(ent) != null || Net.IsClient)
            return;

        var beacon = SpawnAtPosition(args.Beacon, Transform(ent).Coordinates);
        EnsureComp<BeaconSoulComponent>(beacon).VampireOwner = ent;
        Popup.PopupEntity(Loc.GetString("vampire-soul-anchor-placed"), ent, ent, PopupType.Small);
    }

    private void OnDarkPassage(Entity<VampireComponent> ent, ref VampireDarkPassageActionEvent args)
    {
        if (args.Handled)
            return;

        if (!HasTruePower(ent)
            && !Interaction.InRangeUnobstructed(ent, args.Target, range: 1000f, collisionMask: Content.Shared.Physics.CollisionGroup.Impassable, popup: false))
        {
            Popup.PopupEntity(Loc.GetString("vampire-teleport-failed"), ent, ent, PopupType.Small);
            return;
        }

        var current = Transform(ent).Coordinates;
        TransformSys.SetCoordinates(ent, args.Target);
        PlayImpact(ent, args.Impact);
        PredictedSpawnAtPosition(args.MistEffect, current);
        PredictedSpawnAtPosition(args.MistReappearEffect, args.Target);
        args.Handled = true;
    }

    private void OnExtinguish(Entity<VampireComponent> ent, ref VampireExtinguishActionEvent args)
    {
        if (args.Handled)
            return;

        DamageLightsInRange(ent, 15f, args.Damage);
        args.Handled = true;
    }

    private void OnShadowBoxing(Entity<VampireComponent> ent, ref VampireShadowBoxingActionEvent args)
    {
        if (args.Handled)
            return;

        var boxing = EnsureComp<VampireShadowBoxingComponent>(ent);
        boxing.Proto = args.EntityId;
        boxing.Effect = args.Effect;
        boxing.Remaining = args.Repeats;
        boxing.Interval = args.TimeInterval;
        boxing.NextSpawn = Timing.CurTime;
        args.Handled = true;
    }

    private void UpdateShadowBoxing()
    {
        var now = Timing.CurTime;
        var query = EntityQueryEnumerator<VampireShadowBoxingComponent>();
        while (query.MoveNext(out var uid, out var boxing))
        {
            if (now < boxing.NextSpawn)
                continue;

            if (boxing.Remaining <= 0)
            {
                RemCompDeferred<VampireShadowBoxingComponent>(uid);
                continue;
            }

            boxing.Remaining--;
            boxing.NextSpawn = now + boxing.Interval;
            var shadow = SpawnAtPosition(boxing.Proto, Transform(uid).Coordinates);
            if (boxing.Effect is { } effectPrototype)
                PredictedSpawnAttachedTo(effectPrototype, shadow.ToCoordinates());
        }
    }

    private void OnEternalDarkness(Entity<VampireComponent> ent, ref VampireEternalDarknessActionEvent args)
    {
        if (args.Handled || !StartUltimate(ent, args.Action, args.Alert, 0))
            return;

        args.Toggle = true;
        args.Handled = true;
    }

    private void EternalDarknessTick(Entity<VampireComponent> ent, VampireEternalDarknessActionEvent args)
    {
        CoolSurroundingAtmosphere(ent, args.TargetTemperature, args.CoolingRate);
        DamageLightsInRange(ent, 4f, args.Damage);
    }
}
