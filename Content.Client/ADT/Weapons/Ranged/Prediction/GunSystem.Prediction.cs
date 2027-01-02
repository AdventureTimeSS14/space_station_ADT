using System.Linq;
using System.Numerics;
using Content.Client.ADT.Weapons.Ranged.Prediction;
using Content.Shared.ADT.Crawling.Components;
using Content.Shared.ADT.Weapons.Ranged.Prediction;
using Content.Shared.Clumsy.Components;
using Content.Shared.Damage.Components;
using Content.Shared.Mech.Components;
using Content.Shared.Projectiles;
using Content.Shared.StatusEffectNew;
using Content.Shared.Weapons.Hitscan.Components;
using Content.Shared.Weapons.Ranged;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Client.Timing;
using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client.Weapons.Ranged.Systems;

public sealed partial class GunSystem
{
    [Dependency] private ADTHitPredictionSystem _hitPrediction = default!;
    [Dependency] private ADTProjectilePredictionSystem _projectilePrediction = default!;
    [Dependency] private IClientGameTiming _clientTiming = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;

    private static readonly TimeSpan PendingHitscanLifetime = TimeSpan.FromSeconds(2);

    private const float HitscanMatchDistance = 0.6f;

    private readonly List<PendingHitscan> _pendingHitscans = new();
    private List<EntityUid>? _predictedHitscanEffects;

    private readonly record struct PredictedShot(
        Entity<GunComponent> Gun,
        EntityUid Shooter,
        EntityCoordinates FromCoordinates,
        MapCoordinates From,
        EntityUid Parent,
        Vector2 AimDirection,
        Vector2 Direction,
        int ProjectileCount);

    private sealed record PendingHitscan(ADTGunShotId Shot, TimeSpan Expires, int SpriteCount, MapCoordinates End, List<EntityUid> Effects);

    private void PredictShots(
        Entity<GunComponent> gun,
        List<(EntityUid? Entity, IShootable Shootable)> ammo,
        EntityCoordinates fromCoordinates,
        EntityCoordinates toCoordinates,
        EntityUid? user,
        bool throwItems)
    {
        if (user is not { } shooter || !IsLocalShooter(shooter))
            return;

        var from = TransformSystem.ToMapCoordinates(fromCoordinates);
        var to = TransformSystem.ToMapCoordinates(toCoordinates);
        var direction = to.Position - from.Position;

        var recoilDirection = AdvanceRecoil(gun, direction.ToAngle()).ToVec();

        if (throwItems
            || !Timing.IsFirstTimePredicted
            || !_projectilePrediction.Enabled
            || !_projectilePrediction.IsWithinRewindLimit()
            || MayMisfire(gun, shooter))
        {
            return;
        }

        if (from.MapId == MapId.Nullspace || from.MapId != to.MapId || direction.LengthSquared() < 0.0001f)
            return;

        var parent = Maps.TryFindGridAt(from, out var gridUid, out _)
            ? gridUid
            : _maps.GetMapOrInvalid(from.MapId);

        var shot = new PredictedShot(gun, shooter, fromCoordinates, from, parent, direction.Normalized(), recoilDirection, GetProjectileCount(ammo));
        var projectileIndex = 0;
        var hitscanIndex = 0;

        foreach (var (ent, shootable) in ammo)
        {
            if (shootable is HitscanAmmoComponent)
            {
                if (ent != null)
                    PredictHitscan(shot, ent.Value, hitscanIndex++);

                continue;
            }

            if (GetProjectilePrototype(ent, shootable) is { } prototype)
                PredictAmmo(shot, prototype, ref projectileIndex);
        }
    }

    private EntProtoId? GetProjectilePrototype(EntityUid? ent, IShootable shootable)
    {
        if (shootable is CartridgeAmmoComponent { Spent: false } cartridge)
            return cartridge.Prototype;

        if (shootable is AmmoComponent and not CartridgeAmmoComponent && ent is { } uid && Prototype(uid) is { } prototype)
            return prototype.ID;

        return null;
    }

    private int GetProjectileCount(List<(EntityUid? Entity, IShootable Shootable)> ammo)
    {
        var count = 0;
        foreach (var (ent, shootable) in ammo)
        {
            if (GetProjectilePrototype(ent, shootable) is not { } id || !ProtoMan.TryIndex(id, out var prototype))
                continue;

            count += prototype.TryComp<ProjectileSpreadComponent>(out var spread, Factory) ? Math.Max(1, spread.Count) : 1;
        }

        return count;
    }

    private bool MayMisfire(Entity<GunComponent> gun, EntityUid shooter)
    {
        return !gun.Comp.ClumsyProof && _statusEffects.HasEffectComp<ClumsyGunStatusEffectComponent>(shooter);
    }

    private bool IsLocalShooter(EntityUid shooter)
    {
        if (_player.LocalEntity is not { } local)
            return false;

        return shooter == local || TryComp<MechPilotComponent>(local, out var pilot) && pilot.Mech == shooter;
    }

    private void PredictAmmo(PredictedShot shot, EntProtoId ammo, ref int index)
    {
        if (!ProtoMan.TryIndex(ammo, out var prototype))
            return;

        if (!prototype.TryComp<ProjectileSpreadComponent>(out var spread, Factory))
        {
            PredictProjectile(shot, prototype, shot.Direction, index++);
            return;
        }

        var spreadEvent = new GunGetAmmoSpreadEvent(spread.Spread);
        RaiseLocalEvent(shot.Gun, ref spreadEvent);

        var center = shot.AimDirection.ToAngle();
        var count = Math.Max(1, spread.Count);
        var hasPellet = ProtoMan.TryIndex(spread.Proto, out var pellet);

        for (var i = 0; i < count; i++)
        {
            var part = count == 1 ? 0.5 : i / (double) (count - 1);
            var angle = new Angle(center.Theta + spreadEvent.Spread.Theta * (part - 0.5));
            var pelletPrototype = i > 0 && hasPellet ? pellet! : prototype;
            PredictProjectile(shot, pelletPrototype, angle.ToVec(), index++);
        }
    }

    private void PredictProjectile(PredictedShot shot, EntityPrototype prototype, Vector2 direction, int index)
    {
        if (!_projectilePrediction.CanPredict(shot.Gun, prototype, out var fixture))
            return;

        var shooterPosition = TransformSystem.ToCoordinates(shot.Parent, shot.From).Position;
        var localDirection = (-TransformSystem.GetWorldRotation(shot.Parent)).RotateVec(direction);
        var muzzle = shooterPosition + localDirection * ADTProjectilePredictionSystem.MuzzleOffset;

        var uid = _projectilePrediction.SpawnVisual(prototype, new EntityCoordinates(shot.Parent, muzzle));
        var projectile = Comp<ProjectileComponent>(uid);
        projectile.Shooter = shot.Shooter;
        projectile.Weapon = shot.Gun;
        projectile.WhenToStopIgnoringShooter = Timing.CurTime + projectile.DelayToAcknowledgeShooter;

        if (HasComp<ProjectileIgnoreCrawlingComponent>(shot.Shooter))
            EnsureComp<ProjectileIgnoreCrawlingComponent>(uid);

        if (HasComp<ADTPreciseProjectileTargetComponent>(shot.Shooter))
            EnsureComp<ADTPreciseProjectileTargetComponent>(uid);

        SetPredictedTarget(uid, shot);
        _projectilePrediction.Launch(uid, prototype, shot.Gun, index, shot.ProjectileCount, fixture, shooterPosition, localDirection, shot.Gun.Comp.ProjectileSpeedModified);
    }

    private void SetPredictedTarget(EntityUid projectile, PredictedShot shot)
    {
        if (shot.Gun.Comp.Target is not { } target || TerminatingOrDeleted(target))
            return;

        var targeted = EnsureComp<TargetedProjectileComponent>(projectile);
        targeted.Target = target;

        if (shot.Gun.Comp.ShootCoordinates is not { } coordinates)
            return;

        var map = TransformSystem.ToMapCoordinates(coordinates);
        if (_maps.TryGetMap(map.MapId, out var mapUid))
            targeted.TargetCoords = new EntityCoordinates(mapUid.Value, map.Position);
    }

    private void PredictHitscan(PredictedShot shot, EntityUid hitscan, int index)
    {
        if (HasComp<ADTGunPredictionIgnoredComponent>(shot.Gun)
            || HasComp<ADTGunPredictionIgnoredComponent>(hitscan)
            || !TryComp<HitscanBasicRaycastComponent>(hitscan, out var raycast)
            || !TryComp<HitscanBasicVisualsComponent>(hitscan, out var visuals))
        {
            return;
        }

        var pierces = HasComp<HitscanPierceComponent>(hitscan);
        var hit = pierces ? null : GetPredictedHitscanHit(shot, raycast);
        var distance = hit?.Distance ?? raycast.MaxDistance;

        var sprites = GetPredictedHitscanSprites(shot, distance, visuals);
        if (sprites.Count == 0)
            return;

        _pendingHitscans.RemoveAll(pending => pending.Expires < Timing.RealTime);

        var effects = new List<EntityUid>();
        _predictedHitscanEffects = effects;

        try
        {
            OnHitscan(new HitscanEvent
            {
                Sprites = sprites,
                Lifetime = visuals.EffectLifetime,
            });
        }
        finally
        {
            _predictedHitscanEffects = null;
        }

        var id = new ADTGunShotId(GetNetEntity(shot.Gun), shot.Gun.Comp.ShotNumber, index);
        RemoveRejectedHitscan(id);

        var end = TransformSystem.ToMapCoordinates(sprites[^1].coordinates);
        _pendingHitscans.Add(new PendingHitscan(id, Timing.RealTime + PendingHitscanLifetime, sprites.Count, end, effects));

        if (hit is { } result && Prototype(hitscan) is { } prototype)
        {
            var coordinates = TransformSystem.ToCoordinates(shot.Parent, shot.From.Offset(shot.Direction * result.Distance));
            _hitPrediction.PredictHit(id, result.HitEntity, prototype, shot.Shooter, coordinates);
        }
    }

    private RayCastResults? GetPredictedHitscanHit(PredictedShot shot, HitscanBasicRaycastComponent raycast)
    {
        var ray = new CollisionRay(shot.From.Position, shot.Direction, (int) raycast.CollisionMask);
        var contained = Containers.IsEntityOrParentInContainer(shot.Shooter);

        var results = Physics.IntersectRay(shot.From.MapId, ray, raycast.MaxDistance, shot.Shooter, false).ToList();

        _projectilePrediction.AddMobRayHits(shot.From, shot.Direction, raycast.MaxDistance, (int) raycast.CollisionMask, shot.Shooter, results);

        foreach (var result in results)
        {
            if (contained
                || result.HitEntity == shot.Gun.Comp.Target
                || CompOrNull<RequireProjectileTargetComponent>(result.HitEntity)?.Active != true)
            {
                return result;
            }
        }

        return null;
    }

    private List<(NetCoordinates coordinates, Angle angle, SpriteSpecifier Sprite, float Distance)> GetPredictedHitscanSprites(
        PredictedShot shot,
        float distance,
        HitscanBasicVisualsComponent visuals)
    {
        var sprites = new List<(NetCoordinates coordinates, Angle angle, SpriteSpecifier Sprite, float Distance)>();
        if (distance <= 0f)
            return sprites;

        var origin = TransformSystem.ToCoordinates(shot.Parent, shot.From);
        var angle = shot.Direction.ToAngle() - TransformSystem.GetWorldRotation(shot.Parent);
        var direction = angle.ToVec();

        if (distance >= 1f)
        {
            if (visuals.MuzzleFlash != null)
                sprites.Add((GetNetCoordinates(origin.Offset(direction / 2f)), angle, visuals.MuzzleFlash, 1f));

            if (visuals.TravelFlash != null)
                sprites.Add((GetNetCoordinates(origin.Offset(direction * (distance + 0.5f) / 2f)), angle, visuals.TravelFlash, distance - 1.5f));
        }

        if (visuals.ImpactFlash != null)
            sprites.Add((GetNetCoordinates(origin.Offset(direction * distance)), angle.FlipPositive(), visuals.ImpactFlash, 1f));

        return sprites;
    }

    private bool ConsumePredictedHitscan(HitscanEvent ev)
    {
        if (ev.Shot is not { } shot || ev.Sprites.Count == 0)
            return false;

        var index = _pendingHitscans.FindIndex(pending => pending.Shot == shot);
        if (index < 0)
            return false;

        var pending = _pendingHitscans[index];
        _pendingHitscans.RemoveAt(index);

        var end = TransformSystem.ToMapCoordinates(ev.Sprites[^1].coordinates);
        if (ev.Sprites.Count == pending.SpriteCount && end.InRange(pending.End, HitscanMatchDistance))
            return true;

        foreach (var effect in pending.Effects)
        {
            QueueDel(effect);
        }

        return false;
    }

    private void RemoveRejectedHitscan(ADTGunShotId shot)
    {
        var index = _pendingHitscans.FindIndex(pending => pending.Shot == shot);
        if (index < 0)
            return;

        foreach (var effect in _pendingHitscans[index].Effects)
        {
            QueueDel(effect);
        }

        _pendingHitscans.RemoveAt(index);
    }
}
