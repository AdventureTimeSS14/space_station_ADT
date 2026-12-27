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
using Content.Shared.Coordinates;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Vampire;

public abstract partial class SharedVampireSystem
{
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
        SubscribeLocalEvent<VampireShadowCloneComponent, DamageChangedEvent>(OnShadowCloneDamaged);
        SubscribeLocalEvent<VampireComponent, VampireEternalDarknessActionEvent>(OnEternalDarkness);
        SubscribeLocalEvent<VampireCloakComponent, DamageModifyEvent>(OnCloakDamageModify);
        SubscribeLocalEvent<VampireCloakComponent, RefreshMovementSpeedModifiersEvent>(OnCloakRefreshSpeed);
        SubscribeLocalEvent<VampireCloakComponent, ExamineAttemptEvent>(OnCloakExamineAttempt);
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
            args.Toggle = false;
            SkipCharge(args.Action);
            DisableCloak(ent);
            Popup.PopupEntity(Loc.GetString("vampire-stealth-disabled"), ent, ent, PopupType.Small);
            return;
        }

        var cloak = EnsureComp<VampireCloakComponent>(ent);
        cloak.SpeedModifier = args.SpeedMod;
        cloak.LightCheckRange = args.LightCheckRange;
        cloak.Vulnerability = args.Vulnerability;
        cloak.DisableEffect = args.DisableEffect;
        cloak.DisableSound = args.DisableSound;
        cloak.NextCheck = Timing.CurTime;
        cloak.InDarkness = GetClass(ent.Comp) is { CloakIgnoresLight: true } || !IsInSpace(ent) && !IsLit(ent, cloak.LightCheckRange);
        Dirty(ent, cloak);
        MovementSpeed.RefreshMovementSpeedModifiers(ent.Owner);

        Audio.PlayPredicted(args.EnableSound, ent, ent);
        if (args.EnableEffect is { } effect)
            PredictedSpawnAttachedTo(effect, ent.Owner.ToCoordinates());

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
        MovementSpeed.RefreshMovementSpeedModifiers(ent.Owner);
    }

    protected void DisableCloak(Entity<VampireComponent> ent)
    {
        if (!TryComp<VampireCloakComponent>(ent, out var cloak))
            return;

        var effect = cloak.DisableEffect;
        var sound = cloak.DisableSound;
        RemComp<VampireCloakComponent>(ent);

        Audio.PlayPredicted(sound, ent, ent);
        if (effect is { } effectId)
            PredictedSpawnAttachedTo(effectId, ent.Owner.ToCoordinates());

        if (TryGetVampireAction<VampireCloakOfDarknessActionEvent>(ent.Comp, out var cloakAction))
            Actions.SetToggled(cloakAction, false);

        MovementSpeed.RefreshMovementSpeedModifiers(ent.Owner);
    }

    private void OnCloakExamineAttempt(Entity<VampireCloakComponent> ent, ref ExamineAttemptEvent args)
    {
        if (!ent.Comp.InDarkness || args.Examiner == ent.Owner)
            return;

        if (HasComp<VampireComponent>(args.Examiner) || HasComp<ThrallComponent>(args.Examiner))
            return;

        if (TransformSys.InRange(ent.Owner, args.Examiner, 1.5f))
            return;

        args.Cancel();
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

        if (args.PlaceEffect is { } effect)
            PredictedSpawnAtPosition(effect, args.Target);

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

        if (FindSoulAnchor(ent) is { } beacon)
        {
            if (!TryUseBlood(ent, cost))
                return;

            args.Handled = true;

            if (args.DepartureEffect is { } departureEffect)
                PredictedSpawnAtPosition(departureEffect, Transform(ent).Coordinates);

            TransformSys.SetCoordinates(ent, Transform(beacon).Coordinates);

            if (args.ArrivalEffect is { } arrivalEffect)
                PredictedSpawnAttachedTo(arrivalEffect, ent.Owner.ToCoordinates());

            PredictedQueueDel(beacon);
            return;
        }

        var completion = new SoulAnchorDoAfterEvent(cost, args.Beacon);
        var doAfter = new DoAfterArgs(EntityManager, ent, args.PlaceTime, completion, ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            MovementThreshold = 0.1f,
            NeedHand = false,
        };

        if (!DoAfter.TryStartDoAfter(doAfter, out var id))
        {
            Popup.PopupClient(Loc.GetString("vampire-soul-anchor-cancelled"), ent, ent, PopupType.Small);
            return;
        }

        if (!DoAfter.IsRunning(id))
            return;

        Popup.PopupClient(Loc.GetString("vampire-soul-anchor-placing"), ent, ent, PopupType.Small);

        if (args.ChannelEffect is { } channelEffect)
        {
            var effect = PredictedSpawnAttachedTo(channelEffect, ent.Owner.ToCoordinates());
            completion.Effect = GetNetEntity(effect);
        }
    }

    private void OnSoulAnchorDoAfter(Entity<VampireComponent> ent, ref SoulAnchorDoAfterEvent args)
    {
        if (TryGetEntity(args.Effect, out var effect))
            PredictedQueueDel(effect);

        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;

        if (FindSoulAnchor(ent) != null)
            return;

        if (TryGetVampireAction<VampireSoulAnchorActionEvent>(ent.Comp, out var action)
            && Actions.GetEvent(action) is VampireSoulAnchorActionEvent anchor)
        {
            Actions.SetCooldown(action, anchor.PlaceCooldown);
            Audio.PlayPredicted(anchor.PlaceSound, ent, ent);
        }

        if (Net.IsClient)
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

        PredictedSpawnAtPosition(args.MistEffect, Transform(ent).Coordinates);
        TransformSys.SetCoordinates(ent, args.Target);
        PredictedSpawnAttachedTo(args.MistReappearEffect, ent.Owner.ToCoordinates());
        PlayImpact(ent, args.Impact);
        args.Handled = true;
    }

    private void OnExtinguish(Entity<VampireComponent> ent, ref VampireExtinguishActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        if (args.Effect is { } effect)
            PredictedSpawnAttachedTo(effect, ent.Owner.ToCoordinates());

        if (Net.IsClient)
            return;

        var now = Timing.CurTime;
        var origin = TransformSys.GetWorldPosition(ent);
        var wave = EnsureComp<VampireExtinguishWaveComponent>(ent);
        wave.Pending.Clear();
        wave.Damage = args.Damage;
        wave.SnuffEffect = args.SnuffEffect;
        wave.SnuffSound = args.SnuffSound;
        wave.SoundLimit = 6;

        foreach (var other in Lookup.GetEntitiesInRange(Transform(ent).Coordinates, args.Range))
        {
            if (!PointLight.TryGetLight(other, out _) || !HasComp<DamageableComponent>(other) || HasComp<MobStateComponent>(other))
                continue;

            var distance = (TransformSys.GetWorldPosition(other) - origin).Length();
            wave.Pending.Add((other, now + TimeSpan.FromSeconds(distance / Math.Max(args.WaveSpeed, 0.1f))));
        }

        wave.Pending.Sort((a, b) => b.Time.CompareTo(a.Time));
    }

    private void UpdateExtinguishWaves()
    {
        var now = Timing.CurTime;
        var query = EntityQueryEnumerator<VampireExtinguishWaveComponent>();
        while (query.MoveNext(out var uid, out var wave))
        {
            while (wave.Pending.Count > 0 && wave.Pending[wave.Pending.Count - 1].Time <= now)
            {
                var light = wave.Pending[wave.Pending.Count - 1].Light;
                wave.Pending.RemoveAt(wave.Pending.Count - 1);
                SnuffLight(uid, wave, light);
            }

            if (wave.Pending.Count == 0)
                RemCompDeferred<VampireExtinguishWaveComponent>(uid);
        }
    }

    private void SnuffLight(EntityUid vampire, VampireExtinguishWaveComponent wave, EntityUid light)
    {
        if (TerminatingOrDeleted(light))
            return;

        var wasOn = PointLight.TryGetLight(light, out var pointLight) && pointLight.Enabled && pointLight.Energy > 0f;
        Damage.TryChangeDamage(light, wave.Damage, true, origin: vampire);

        if (!wasOn)
            return;

        var coords = Transform(light).Coordinates;
        if (wave.SnuffEffect is { } effect)
            SpawnAtPosition(effect, coords);

        if (wave.SoundLimit <= 0)
            return;

        wave.SoundLimit--;
        Audio.PlayPvs(wave.SnuffSound, coords);
    }

    private void OnShadowBoxing(Entity<VampireComponent> ent, ref VampireShadowBoxingActionEvent args)
    {
        if (args.Handled || args.Target == ent.Owner)
            return;

        if (!HasComp<MobStateComponent>(args.Target) || MobState.IsDead(args.Target))
        {
            Popup.PopupClient(Loc.GetString("vampire-shadow-boxing-invalid"), ent, ent, PopupType.SmallCaution);
            return;
        }

        args.Handled = true;

        if (Net.IsServer)
            SpawnShadowClones(ent, args);
    }

    protected virtual void SpawnShadowClones(Entity<VampireComponent> ent, VampireShadowBoxingActionEvent args)
    {
    }

    private void OnShadowCloneDamaged(Entity<VampireShadowCloneComponent> ent, ref DamageChangedEvent args)
    {
        if (Net.IsClient || !args.DamageIncreased)
            return;

        VanishShadowClone(ent);
    }

    private void UpdateShadowClones()
    {
        var now = Timing.CurTime;
        var query = EntityQueryEnumerator<VampireShadowCloneComponent>();
        while (query.MoveNext(out var uid, out var clone))
        {
            if (now < clone.EndTime
                && clone.Source is { } source
                && clone.Target is { } target
                && !TerminatingOrDeleted(source)
                && !TerminatingOrDeleted(target)
                && !MobState.IsDead(target)
                && TransformSys.InRange(source, target, clone.MaxRange))
                continue;

            VanishShadowClone((uid, clone));
        }
    }

    private void VanishShadowClone(Entity<VampireShadowCloneComponent> clone)
    {
        if (clone.Comp.Vanished)
            return;

        clone.Comp.Vanished = true;

        if (clone.Comp.VanishEffect is { } effect)
            SpawnAtPosition(effect, Transform(clone).Coordinates);

        QueueDel(clone);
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
