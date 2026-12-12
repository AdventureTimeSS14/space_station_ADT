using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Shared.ADT.Heretic.Common;
using Content.Shared.ADT.Heretic.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Examine;
using Content.Shared.Heretic;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared.ADT.Heretic.Systems;

public abstract class SharedSandSystem : EntitySystem
{
    [Dependency] protected readonly IGameTiming Timing = default!;
    [Dependency] protected readonly INetManager Net = default!;
    [Dependency] protected readonly SharedHereticSystem Heretic = default!;
    [Dependency] protected readonly EntityLookupSystem Lookup = default!;
    [Dependency] protected readonly SharedTransformSystem _transform = default!;
    [Dependency] protected readonly DamageableSystem Damageable = default!;
    [Dependency] protected readonly SharedStaminaSystem Stamina = default!;
    [Dependency] protected readonly SharedStunSystem Stun = default!;
    [Dependency] protected readonly StatusEffectsSystem StatusNew = default!;
    [Dependency] protected readonly SharedPopupSystem Popup = default!;
    [Dependency] protected readonly SharedAudioSystem Audio = default!;
    [Dependency] protected readonly ExamineSystemShared Examine = default!;
    [Dependency] protected readonly MobStateSystem MobState = default!;

    public static readonly EntProtoId DroughtStatus = "StatusEffectSandDrought";
    public static readonly EntProtoId StasisStatus = "StatusEffectSandStasis";
    public static readonly EntProtoId MiredStatus = "StatusEffectSandMired";
    public static readonly EntProtoId RecallStatus = "StatusEffectSandRecall";
    public static readonly EntProtoId RewindStatus = "StatusEffectSandRewind";

    public const float HitRange = 7f;
    public const float RecallRange = 9f;
    public const float RewindRange = 25f;
    public const int HourglassLimit = 13;
    public const int AnchorLimit = 3;
    public static readonly TimeSpan Fuse = TimeSpan.FromSeconds(1.5);
    public static readonly TimeSpan ClockHitInterval = TimeSpan.FromSeconds(0.8);
    public static readonly TimeSpan TripCooldown = TimeSpan.FromSeconds(4);
    public static readonly TimeSpan TripTime = TimeSpan.FromSeconds(1.5);

    public bool IsSandHeretic(EntityUid user,
        [NotNullWhen(true)] out HereticComponent? heretic,
        [NotNullWhen(true)] out SandComponent? sand)
    {
        sand = null;
        return Heretic.TryGetHereticComponent(user, out heretic, out _) &&
               heretic.CurrentPath == "Sand" &&
               TryComp(user, out sand);
    }

    public bool CanUse(EntityUid user)
    {
        return IsSandHeretic(user, out _, out _) && !MobState.IsDead(user);
    }

    public void GainSand(Entity<SandComponent> ent, int amount)
    {
        ent.Comp.Sand = Math.Clamp(ent.Comp.Sand + amount, 0, ent.Comp.MaxSand);
        Dirty(ent);
        UpdateResourceAlert(ent);
    }

    public bool SpendSand(Entity<SandComponent> ent, int amount)
    {
        if (ent.Comp.Sand < amount)
            return false;

        ent.Comp.Sand -= amount;
        Dirty(ent);
        UpdateResourceAlert(ent);
        return true;
    }

    public void Harvest(EntityUid user)
    {
        if (!IsSandHeretic(user, out _, out var sand) || Timing.CurTime < sand.NextHarvest)
            return;

        GainSand((user, sand), 1);
        sand.NextHarvest = Timing.CurTime + sand.HarvestInterval;
    }

    public void GraspHarvest(EntityUid user)
    {
        if (!IsSandHeretic(user, out _, out var sand) || Timing.CurTime < sand.NextGraspHarvest)
            return;

        GainSand((user, sand), 2);
        sand.NextGraspHarvest = Timing.CurTime + sand.HarvestInterval;
    }

    public void UpdateCapacity(Entity<SandComponent> ent)
    {
        var level = ent.Comp.SustainLevel;
        ent.Comp.MaxSand = ent.Comp.AscensionActive ? 8 : level > 0 ? 4 + level : 4;
        ent.Comp.HarvestInterval = TimeSpan.FromSeconds(6 - level);
        ent.Comp.RecoveryInterval = TimeSpan.FromSeconds(ent.Comp.AscensionActive ? 4 : 8);
        ent.Comp.Sand = Math.Min(ent.Comp.Sand, ent.Comp.MaxSand);
        Dirty(ent);
        UpdateResourceAlert(ent);
    }

    public bool LineClear(EntityUid origin, EntityUid target, float range)
    {
        return Examine.InRangeUnOccluded(origin, target, range);
    }

    public bool LineClear(EntityUid origin, EntityCoordinates target, float range)
    {
        return Examine.InRangeUnOccluded(origin, target, range);
    }

    public bool CanAffect(EntityUid user, EntityUid target)
    {
        var ev = new BeforeCastTouchSpellEvent(target, false);
        RaiseLocalEvent(target, ev, true);
        return !ev.Cancelled;
    }

    public bool Hit(EntityUid user, EntityUid victim, float damage, float stamina, bool clockHit = false)
    {
        if (!IsSandHeretic(user, out _, out var sand) || !LineClear(user, victim, HitRange))
            return false;

        if (clockHit)
        {
            foreach (var key in sand.ClockHits.Keys.Where(k => sand.ClockHits[k] <= Timing.CurTime).ToList())
                sand.ClockHits.Remove(key);

            if (sand.ClockHits.TryGetValue(victim, out var next) && next > Timing.CurTime)
                return false;

            sand.ClockHits[victim] = Timing.CurTime + ClockHitInterval;
        }

        if (!CanAffect(user, victim))
            return false;

        Damageable.TryChangeDamage(victim,
            new DamageSpecifier
            {
                DamageDict =
                {
                    { "Blunt", damage },
                },
            },
            origin: user);

        Stamina.TakeStaminaDamage(victim, stamina);

        if (clockHit)
            Trip(victim);

        Harvest(user);
        return true;
    }

    public bool Trip(EntityUid victim)
    {
        if (!TryComp(victim, out SandDroughtComponent? drought) || Timing.CurTime < drought.TripReady)
            return false;

        if (!Stun.TryKnockdown(victim, TripTime, true))
            return false;

        drought.TripReady = Timing.CurTime + TripCooldown;
        Dirty(victim, drought);
        return true;
    }

    public void ApplyDrought(EntityUid target, TimeSpan duration)
    {
        StatusNew.TryAddStatusEffectDuration(target, DroughtStatus, duration);
    }

    public Entity<SandAnchorComponent>? NearestAnchor(EntityUid user, float range)
    {
        var coords = _transform.GetMapCoordinates(user);
        Entity<SandAnchorComponent>? best = null;
        var bestDist = float.MaxValue;

        var query = EntityQueryEnumerator<SandAnchorComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var anchor, out var xform))
        {
            if (anchor.Owner != user || anchor.Temporary || xform.MapID != coords.MapId)
                continue;

            var dist = (_transform.GetWorldPosition(xform) - coords.Position).Length();
            if (dist <= 0.01f || dist > range || dist >= bestDist)
                continue;

            bestDist = dist;
            best = (uid, anchor);
        }

        return best;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (!Net.IsServer)
            return;

        var query = EntityQueryEnumerator<SandComponent>();
        while (query.MoveNext(out var uid, out var sand))
        {
            if (sand.NextRecovery == TimeSpan.Zero)
            {
                sand.NextRecovery = Timing.CurTime + sand.RecoveryInterval;
                continue;
            }

            if (Timing.CurTime < sand.NextRecovery)
                continue;

            if (sand.AscensionActive || sand.Sand < 1)
                GainSand((uid, sand), 1);

            sand.NextRecovery = Timing.CurTime + sand.RecoveryInterval;
        }
    }

    protected virtual void UpdateResourceAlert(Entity<SandComponent> ent) { }

    public virtual EntityUid SpawnHourglass(EntityCoordinates coords, EntityUid owner, float damage, EntProtoId proto) => EntityUid.Invalid;

    public virtual void CreateMire(EntityCoordinates coords, EntityUid owner) { }

    public virtual bool PlaceAnchor(EntityUid user, EntityCoordinates coords) => false;

    public virtual void ClearSand(EntityUid user) { }
}