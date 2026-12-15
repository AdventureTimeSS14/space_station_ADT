using System.Diagnostics.CodeAnalysis;
using Content.Shared.ADT.Heretic.Common;
using Content.Shared.ADT.Heretic.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Examine;
using Content.Shared.Heretic;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared.ADT.Heretic.Systems;

public abstract class SharedSandSystem : EntitySystem
{
    [Dependency] protected readonly IGameTiming Timing = default!;
    [Dependency] protected readonly INetManager Net = default!;
    [Dependency] protected readonly SharedHereticSystem Heretic = default!;
    [Dependency] protected readonly DamageableSystem Damageable = default!;
    [Dependency] protected readonly SharedStaminaSystem Stamina = default!;
    [Dependency] protected readonly SharedStunSystem Stun = default!;
    [Dependency] protected readonly StatusEffectsSystem StatusNew = default!;
    [Dependency] protected readonly ExamineSystemShared Examine = default!;
    [Dependency] protected readonly MobStateSystem MobStateSystem = default!;
    [Dependency] protected readonly SharedTransformSystem Xform = default!;

    public const string SandPath = "Sand";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SandDroughtComponent, GetDoAfterDelayMultiplierEvent>(OnDroughtDoAfter);
        SubscribeLocalEvent<SandHasteComponent, GetDoAfterDelayMultiplierEvent>(OnHasteDoAfter);
        SubscribeLocalEvent<SandSlowtimeAffectedComponent, RefreshMovementSpeedModifiersEvent>(OnSlowtimeRefresh);
    }

    public bool IsSandHeretic(EntityUid user,
        [NotNullWhen(true)] out HereticComponent? heretic,
        [NotNullWhen(true)] out SandComponent? sand)
    {
        sand = null;
        return Heretic.TryGetHereticComponent(user, out heretic, out _) &&
               heretic.CurrentPath == SandPath &&
               TryComp(user, out sand);
    }

    public bool CanUse(EntityUid user)
    {
        return IsSandHeretic(user, out _, out _) && !MobStateSystem.IsDead(user);
    }

    public void GainSand(Entity<SandComponent> ent, int amount)
    {
        var sand = Math.Clamp(ent.Comp.Sand + amount, 0, ent.Comp.MaxSand);
        if (sand == ent.Comp.Sand)
            return;

        ent.Comp.Sand = sand;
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

        sand.NextHarvest = Timing.CurTime + sand.HarvestInterval;
        GainSand((user, sand), 1);
    }

    public void GraspHarvest(EntityUid user)
    {
        if (!IsSandHeretic(user, out _, out var sand) || Timing.CurTime < sand.NextGraspHarvest)
            return;

        sand.NextGraspHarvest = Timing.CurTime + sand.HarvestInterval;
        GainSand((user, sand), sand.GraspHarvestAmount);
    }

    public void SetSustainLevel(Entity<SandComponent> ent, int level)
    {
        ent.Comp.SustainLevel = Math.Clamp(level, 0, ent.Comp.MaxSustainLevel);
        UpdateCapacity(ent);
    }

    public void SetAscended(Entity<SandComponent> ent, bool ascended)
    {
        ent.Comp.AscensionActive = ascended;
        UpdateCapacity(ent);
    }

    protected void UpdateCapacity(Entity<SandComponent> ent)
    {
        var comp = ent.Comp;
        comp.MaxSand = comp.AscensionActive ? comp.AscendedMaxSand : comp.BaseMaxSand + comp.SustainLevel;
        comp.HarvestInterval = comp.BaseHarvestInterval - comp.HarvestIntervalPerSustain * comp.SustainLevel;
        comp.RecoveryInterval = comp.AscensionActive ? comp.AscendedRecoveryInterval : comp.BaseRecoveryInterval;
        comp.Sand = Math.Min(comp.Sand, comp.MaxSand);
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

    public bool CanAffect(EntityUid target)
    {
        var ev = new BeforeCastTouchSpellEvent(target, false);
        RaiseLocalEvent(target, ev, true);
        return !ev.Cancelled;
    }

    public bool Hit(EntityUid user, EntityUid victim, DamageSpecifier damage, float stamina, bool clockHit = false)
    {
        if (!IsSandHeretic(user, out _, out var sand) || !LineClear(user, victim, sand.HitRange))
            return false;

        if (clockHit && !TryClockHit(sand, victim))
            return false;

        if (!CanAffect(victim))
            return false;

        Damageable.TryChangeDamage(victim, damage, origin: user);
        Stamina.TakeStaminaDamage(victim, stamina);

        if (clockHit)
            Trip(victim);

        Harvest(user);
        return true;
    }

    private bool TryClockHit(SandComponent sand, EntityUid victim)
    {
        var now = Timing.CurTime;
        if (sand.ClockHits.TryGetValue(victim, out var next) && next > now)
            return false;

        foreach (var (hit, time) in sand.ClockHits)
        {
            if (time <= now)
                sand.ClockHits.Remove(hit);
        }

        sand.ClockHits[victim] = now + sand.ClockHitInterval;
        return true;
    }

    public bool Trip(EntityUid victim)
    {
        if (!TryComp(victim, out SandDroughtComponent? drought) || Timing.CurTime < drought.TripReady)
            return false;

        if (!Stun.TryKnockdown(victim, drought.TripTime, true))
            return false;

        drought.TripReady = Timing.CurTime + drought.TripCooldown;
        Dirty(victim, drought);
        return true;
    }

    public void ApplyBladeEffect(EntityUid user, EntityUid target)
    {
        if (!IsSandHeretic(user, out _, out var sand))
            return;

        StatusNew.TryAddStatusEffectDuration(target, sand.DroughtStatus, sand.BladeDroughtTime);
    }

    public void ApplyGraspEffect(EntityUid user, EntityUid target)
    {
        if (!IsSandHeretic(user, out _, out var sand))
            return;

        StatusNew.TryAddStatusEffectDuration(target, sand.DroughtStatus, sand.GraspDroughtTime);
        GraspHarvest(user);
    }

    public Entity<SandAnchorComponent>? NearestAnchor(EntityUid user, float range, bool temporary = false)
    {
        if (!TryComp(user, out SandComponent? sand))
            return null;

        var coords = Xform.GetMapCoordinates(user);
        Entity<SandAnchorComponent>? best = null;
        var bestDist = range;

        foreach (var uid in sand.Anchors)
        {
            if (!TryComp(uid, out SandAnchorComponent? anchor) || anchor.Temporary != temporary)
                continue;

            var anchorCoords = Xform.GetMapCoordinates(uid);
            if (anchorCoords.MapId != coords.MapId)
                continue;

            var dist = (anchorCoords.Position - coords.Position).Length();
            if (dist > bestDist || !temporary && dist <= 0.01f)
                continue;

            bestDist = dist;
            best = (uid, anchor);
        }

        return best;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (Net.IsClient)
            return;

        var now = Timing.CurTime;
        var query = EntityQueryEnumerator<SandComponent>();
        while (query.MoveNext(out var uid, out var sand))
        {
            if (now < sand.NextRecovery)
                continue;

            sand.NextRecovery = now + sand.RecoveryInterval;

            if (sand.AscensionActive || sand.Sand < 1)
                GainSand((uid, sand), 1);
        }
    }

    private void OnDroughtDoAfter(Entity<SandDroughtComponent> ent, ref GetDoAfterDelayMultiplierEvent args)
    {
        args.Multiplier *= ent.Comp.DoAfterMultiplier;
    }

    private void OnHasteDoAfter(Entity<SandHasteComponent> ent, ref GetDoAfterDelayMultiplierEvent args)
    {
        if (NearestAnchor(ent, ent.Comp.Range) != null)
            args.Multiplier *= ent.Comp.Multiplier;
    }

    private void OnSlowtimeRefresh(Entity<SandSlowtimeAffectedComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        args.ModifySpeed(ent.Comp.Multiplier);
    }

    protected virtual void UpdateResourceAlert(Entity<SandComponent> ent)
    {
    }
}
