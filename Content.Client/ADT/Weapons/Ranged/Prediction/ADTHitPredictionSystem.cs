using System.Diagnostics.CodeAnalysis;
using Content.Shared.ADT.ArmorPenetration;
using Content.Shared.ADT.CCVar;
using Content.Shared.ADT.Weapons.Ranged.Prediction;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Effects;
using Content.Shared.FixedPoint;
using Content.Shared.Inventory;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Projectiles;
using Content.Shared.Weapons.Hitscan.Components;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Reflect;
using Content.Shared.Whitelist;
using Robust.Client.Audio;
using Robust.Client.Timing;
using Robust.Shared.Audio;
using Robust.Shared.Configuration;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Client.ADT.Weapons.Ranged.Prediction;

public sealed partial class ADTHitPredictionSystem : SharedADTHitPredictionSystem
{
    [Dependency] private ADTProjectilePredictionSystem _projectiles = default!;
    [Dependency] private ArmorPenetrationSystem _penetration = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private IClientGameTiming _timing = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private ItemToggleSystem _toggle = default!;
    [Dependency] private MobThresholdSystem _thresholds = default!;

    private const uint DamageHoldTicks = 6;
    private const uint MatchTicks = 60;
    private const float PitchVariation = 0.05f;

    private readonly List<ADTPredictedHit> _hits = new();

    private bool _enabled;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeNetworkEvent<ADTShotHitEvent>(OnShotHit);
        Subs.CVar(_cfg, ADTCCVars.GunHitPrediction, value => _enabled = value, true);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _hits.Clear();
    }

    public void PredictHit(ADTGunShotId shot, EntityUid target, EntityPrototype ammo, EntityUid? shooter, EntityCoordinates coordinates)
    {
        if (!_enabled || TerminatingOrDeleted(target) || CanReflect(target, ammo))
            return;

        var hit = new ADTPredictedHit(shot, target, ammo.ID, shooter, coordinates);

        if (ammo.TryComp<ProjectileComponent>(out var projectile, Factory))
        {
            hit.Damage = GetProjectileDamage(ammo, projectile, target, shooter);
            hit.IgnoreResistances = projectile.IgnoreResistances;
        }
        else if (ammo.TryComp<HitscanBasicDamageComponent>(out var hitscan, Factory))
        {
            hit.Damage = hitscan.Damage * _damageable.UniversalHitscanDamageModifier;
        }

        _hits.RemoveAll(old => old.Shot == shot);
        _hits.Add(hit);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (!_timing.IsFirstTimePredicted)
            return;

        _hits.RemoveAll(IsExpired);

        foreach (var hit in _hits)
        {
            if (hit.Tick is not { } tick)
            {
                StartHit(hit);
                continue;
            }

            if (_timing.LastRealTick.Value > tick.Value + DamageHoldTicks)
                hit.AppliesDamage = false;

            if (!hit.AppliesDamage || hit.AppliedOver == _timing.LastRealTick)
                continue;

            hit.AppliedOver = _timing.LastRealTick;

            using var area = _timing.StartPastPredictionArea();
            TryApplyDamage(hit, out _);
        }
    }

    private bool IsExpired(ADTPredictedHit hit)
    {
        return TerminatingOrDeleted(hit.Target)
               || hit.Tick is { } tick && _timing.LastRealTick.Value > tick.Value + MatchTicks;
    }

    private void StartHit(ADTPredictedHit hit)
    {
        hit.Tick = _timing.CurTick;
        hit.AppliedOver = _timing.LastRealTick;

        DamageSpecifier? dealt = null;
        if (HasComp<DamageableComponent>(hit.Target) && !HasComp<GodmodeComponent>(hit.Target))
        {
            hit.AppliesDamage = HasComp<MobStateComponent>(hit.Target);

            if (!TryApplyDamage(hit, out dealt))
                dealt = hit.Damage;
        }

        PlayHit(hit.Ammo, hit.Target, dealt, hit.Coordinates);
    }

    private bool TryApplyDamage(ADTPredictedHit hit, [NotNullWhen(true)] out DamageSpecifier? dealt)
    {
        dealt = null;

        if (!hit.AppliesDamage || ChangesMobState(hit))
            return false;

        _damageable.TryChangeDamage(hit.Target, hit.Damage, out dealt, hit.IgnoreResistances, origin: hit.Shooter);
        return true;
    }

    private bool ChangesMobState(ADTPredictedHit hit)
    {
        if (!TryComp<MobStateComponent>(hit.Target, out var state) || !TryComp<MobThresholdsComponent>(hit.Target, out var thresholds))
            return true;

        return _thresholds.TryGetNextState(hit.Target, state.CurrentState, out var next, thresholds)
               && _thresholds.TryGetThresholdForState(hit.Target, next.Value, out var threshold, thresholds)
               && _damageable.GetTotalDamage(hit.Target) + hit.Damage.GetTotal() >= threshold;
    }

    private DamageSpecifier GetProjectileDamage(EntityPrototype ammo, ProjectileComponent projectile, EntityUid target, EntityUid? shooter)
    {
        var damage = projectile.Damage;

        if (ammo.TryComp<ComplexProjectileDamageComponent>(out var complex, Factory))
            damage = GetComplexDamage(complex, target, damage);

        damage *= _damageable.UniversalProjectileDamageModifier;

        if (ammo.TryComp<ArmorPenetrationComponent>(out var penetration, Factory))
            damage = _penetration.ApplyPenetration(target, damage, penetration.Penetration);

        return damage;
    }

    private DamageSpecifier GetComplexDamage(ComplexProjectileDamageComponent complex, EntityUid target, DamageSpecifier fallback)
    {
        foreach (var option in complex.DamageOptions)
        {
            if (_whitelist.CheckBoth(target, option.Blacklist, option.Whitelist))
                return option.Damage;
        }

        return fallback;
    }

    private void OnShotHit(ADTShotHitEvent ev)
    {
        _projectiles.ConfirmHit(ev.Shot);

        var target = GetEntity(ev.Target);
        if (FindHit(ev.Shot, target) is { } hit)
        {
            _hits.Remove(hit);
            return;
        }

        PlayHit(ev.Ammo, target, ev.Damage, GetCoordinates(ev.Coordinates));
    }

    private ADTPredictedHit? FindHit(ADTGunShotId shot, EntityUid target)
    {
        var found = _hits.Find(hit => hit.Shot == shot);
        if (found == null || found.Target == target)
            return found;

        found.AppliesDamage = false;
        return HasComp<MobStateComponent>(found.Target) || HasComp<MobStateComponent>(target) ? null : found;
    }

    private void PlayHit(EntProtoId ammoId, EntityUid target, DamageSpecifier? damage, EntityCoordinates coordinates)
    {
        if (!ProtoMan.TryIndex(ammoId, out var ammo))
            return;

        if (ammo.TryComp<ProjectileComponent>(out var projectile, Factory))
        {
            PlayTargetEffects(target, damage, damage is { Empty: false } ? Color.Red : null, projectile.SoundHit, projectile.ForceSound);

            if (projectile.ImpactEffect is { } impact && coordinates.IsValid(EntityManager))
                RaiseLocalEvent(new ImpactEffectEvent(impact, GetNetCoordinates(coordinates)));

            return;
        }

        if (damage is { Empty: false } && ammo.TryComp<HitscanBasicEffectsComponent>(out var hitscan, Factory))
            PlayTargetEffects(target, damage, damage.GetTotal() != FixedPoint2.Zero ? hitscan.HitColor : null, hitscan.Sound, hitscan.ForceSound);
    }

    private void PlayTargetEffects(EntityUid target, DamageSpecifier? damage, Color? color, SoundSpecifier? sound, bool force)
    {
        if (TerminatingOrDeleted(target))
            return;

        if (color != null)
            RaiseLocalEvent(new ColorFlashEffectEvent(color.Value, new List<NetEntity> { GetNetEntity(target) }));

        var (impact, parameters) = GetImpactSound(target, damage, sound, force);
        if (impact != null)
            _audio.PlayEntity(impact, Filter.Local(), target, false, parameters);
    }

    private (SoundSpecifier? Sound, AudioParams Parameters) GetImpactSound(EntityUid target, DamageSpecifier? damage, SoundSpecifier? sound, bool force)
    {
        if (!force
            && damage != null
            && damage.GetTotal() > FixedPoint2.Zero
            && TryComp<RangedDamageSoundComponent>(target, out var ranged)
            && SharedMeleeWeaponSystem.GetHighestDamageSound(damage, ProtoMan) is { } type)
        {
            SoundSpecifier? found = null;
            if (ranged.SoundTypes?.TryGetValue(type, out found) == true || ranged.SoundGroups?.TryGetValue(type, out found) == true)
                return (found, (found?.Params ?? AudioParams.Default).WithVariation(PitchVariation));
        }

        return (sound, sound?.Params ?? AudioParams.Default);
    }

    private bool CanReflect(EntityUid target, EntityPrototype ammo)
    {
        var type = ReflectType.None;
        if (ammo.TryComp<ReflectiveComponent>(out var reflective, Factory))
            type = reflective.Reflective;
        else if (ammo.TryComp<HitscanReflectComponent>(out var hitscan, Factory))
            type = hitscan.ReflectiveType;

        if (type == ReflectType.None)
            return false;

        if (Reflects(target, type, false))
            return true;

        foreach (var item in _inventory.GetHandOrInventoryEntities(target))
        {
            if (Reflects(item, type, true))
                return true;
        }

        return false;
    }

    private bool Reflects(EntityUid uid, ReflectType type, bool worn)
    {
        return TryComp<ReflectComponent>(uid, out var reflect)
               && (reflect.Reflects & type) != ReflectType.None
               && reflect.ReflectProb > 0f
               && (!worn || reflect.InRightPlace)
               && _toggle.IsActivated(uid);
    }
}
