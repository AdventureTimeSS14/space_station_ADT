using System.Numerics;
using Content.Goobstation.Shared.Weapons.Multishot;
using Content.Server.Movement.Components;
using Content.Shared.ADT.CCVar;
using Content.Shared.ADT.Weapons.Ranged.Prediction;
using Content.Shared.Damage.Components;
using Content.Shared.Projectiles;
using Content.Shared.Vehicle.Components;
using Content.Shared.Weapons.Hitscan.Components;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;
using Robust.Shared.Timing;
using PhysicsTransform = Robust.Shared.Physics.Transform;

namespace Content.Server.ADT.Weapons.Ranged.Prediction;

public sealed partial class ADTGunLagCompensationSystem : EntitySystem
{
    [Dependency] private ADTProjectileSweepSystem _sweep = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private EntityQuery<LagCompensationComponent> _lagQuery = default!;
    [Dependency] private EntityQuery<PhysicsComponent> _physicsQuery = default!;
    [Dependency] private EntityQuery<ProjectileComponent> _projectileQuery = default!;
    [Dependency] private EntityQuery<RequireProjectileTargetComponent> _requireTargetQuery = default!;

    private static readonly TimeSpan HistoryEpsilon = TimeSpan.FromMilliseconds(1);

    private const int RequestLifetime = 30;
    private const int BufferTicks = 2;
    private const float BaseSearchMargin = 1f;
    private const float MaxSearchMargin = 5f;
    private const float MaxTargetSpeed = 10f;
    private const float MaxHistoryStep = 2f;
    private const float CoverMinDistance = 0.35f;

    private readonly Dictionary<ICommonSession, ShotRequest> _requests = new();
    private readonly HashSet<Entity<LagCompensationComponent>> _candidates = new();
    private readonly List<ADTSweepHit> _hits = new();

    private bool _enabled;
    private bool _lagCompensation;
    private int _maxRewindMs;
    private int _pingSlackMs;
    private int _coverMs;
    private (EntityUid Gun, int Number, int Count) _lastHitscan;

    private readonly record struct ShotRequest(GameTick Received, int Lag);

    public override void Initialize()
    {
        base.Initialize();

        SubscribeNetworkEvent<RequestShootEvent>(OnShootRequest, before: [typeof(SharedGunSystem), typeof(SharedMultishotSystem)]);
        SubscribeLocalEvent<GunComponent, AmmoShotEvent>(OnAmmoShot);
        SubscribeLocalEvent<HitscanBasicRaycastComponent, ADTHitscanTraceCompensationEvent>(OnHitscanTrace);
        InitializeProjectiles();

        Subs.CVar(_cfg, ADTCCVars.GunPrediction, value => _enabled = value, true);
        Subs.CVar(_cfg, ADTCCVars.GunLagCompensation, value => _lagCompensation = value, true);
        Subs.CVar(_cfg, ADTCCVars.GunLagCompensationMaxMs, value => _maxRewindMs = Math.Max(0, value), true);
        Subs.CVar(_cfg, ADTCCVars.GunLagCompensationPingSlackMs, value => _pingSlackMs = Math.Max(0, value), true);
        Subs.CVar(_cfg, ADTCCVars.GunLagCompensationCoverMs, value => _coverMs = Math.Max(0, value), true);

        _player.PlayerStatusChanged += OnPlayerStatusChanged;
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _player.PlayerStatusChanged -= OnPlayerStatusChanged;
        _requests.Clear();
        _delayed.Clear();
    }

    private void OnPlayerStatusChanged(object? sender, SessionStatusEventArgs args)
    {
        if (args.NewStatus != SessionStatus.Disconnected)
            return;

        _requests.Remove(args.Session);
        _delayed.Remove(args.Session);
    }

    private void OnShootRequest(RequestShootEvent msg, EntitySessionEventArgs args)
    {
        StoreRequest(msg, args.SenderSession);
        DelayEarlyRequest(msg, args.SenderSession);
    }

    private void StoreRequest(RequestShootEvent msg, ICommonSession session)
    {
        var now = _timing.CurTick;
        var lag = Math.Max(0L, (long) now.Value - msg.LastRealTick.Value);

        _requests[session] = new ShotRequest(now, ClampLag(session, lag));
    }

    private void OnAmmoShot(Entity<GunComponent> ent, ref AmmoShotEvent args)
    {
        if (!_enabled)
            return;

        for (var i = 0; i < args.FiredProjectiles.Count; i++)
        {
            var uid = args.FiredProjectiles[i];
            if (!_projectileQuery.TryComp(uid, out var projectile) || GetSession(projectile.Shooter) is not { } session)
                continue;

            var predicted = EnsureComp<ADTPredictedProjectileComponent>(uid);
            predicted.Gun = ent;
            predicted.Tick = _timing.CurTick;
            predicted.Number = ent.Comp.ShotNumber;
            predicted.Index = i;
            predicted.Origin = Transform(uid).Coordinates;
            predicted.Shooter = session.AttachedEntity;
            Dirty(uid, predicted);

            if (_lagCompensation)
                StartCompensation((uid, projectile), GetLag(session));
        }
    }

    private void OnHitscanTrace(Entity<HitscanBasicRaycastComponent> ent, ref ADTHitscanTraceCompensationEvent args)
    {
        if (TryComp<ADTHitscanShotComponent>(ent, out var previous))
        {
            previous.Shot = null;
            return;
        }

        var shot = AddComp<ADTHitscanShotComponent>(ent);
        if (!_enabled || args.Shooter is not { } shooter || GetSession(shooter) is not { } session)
            return;

        if (TryComp<GunComponent>(args.Gun, out var gun))
            shot.Shot = new ADTGunShotId(GetNetEntity(args.Gun), gun.ShotNumber, NextHitscanIndex(args.Gun, gun.ShotNumber));

        shot.Shooter = session.AttachedEntity;

        if (!_lagCompensation)
            return;

        args.Results.RemoveAll(result => _lagQuery.HasComp(result.HitEntity));

        _hits.Clear();
        CollectRewoundRay(args.Origin, args.Direction, args.Distance, args.CollisionMask, GetLag(session), _hits);

        foreach (var hit in _hits)
        {
            if (hit.Target == shooter)
                continue;

            args.Results.Add(new RayCastResults(hit.Distance, args.Origin.Position + args.Direction * hit.Distance, hit.Target));
        }

        args.Results.Sort(static (a, b) => a.Distance.CompareTo(b.Distance));
    }

    private int NextHitscanIndex(EntityUid gun, int number)
    {
        var count = _lastHitscan.Gun == gun && _lastHitscan.Number == number ? _lastHitscan.Count + 1 : 0;
        _lastHitscan = (gun, number, count);
        return count;
    }

    private ICommonSession? GetSession(EntityUid? shooter)
    {
        if (TryComp<ActorComponent>(shooter, out var actor))
            return actor.PlayerSession;

        if (TryComp<VehicleComponent>(shooter, out var vehicle) && TryComp(vehicle.Operator, out actor))
            return actor.PlayerSession;

        return null;
    }

    private int GetLag(ICommonSession session)
    {
        return _requests.TryGetValue(session, out var request) && _timing.CurTick.Value - request.Received.Value <= RequestLifetime
            ? request.Lag
            : EstimateLag(session);
    }

    private int EstimateLag(ICommonSession session)
    {
        var ticks = (long) Math.Ceiling(session.Ping / _timing.TickPeriod.TotalMilliseconds) + BufferTicks;
        return ClampLag(session, ticks);
    }

    private int ClampLag(ICommonSession session, long ticks)
    {
        var allowed = Math.Min(_maxRewindMs, Math.Max(0, (int) session.Ping) + _pingSlackMs);
        return (int) Math.Min(ticks, ToTicks(allowed));
    }

    private int ToTicks(int milliseconds)
    {
        return (int) (milliseconds / _timing.TickPeriod.TotalMilliseconds);
    }

    private void CollectRewound(
        MapCoordinates shotOrigin,
        MapCoordinates origin,
        Vector2 direction,
        float length,
        float radius,
        int mask,
        int layer,
        int lag,
        float fraction,
        float step,
        List<ADTSweepHit> hits)
    {
        FindCandidates(origin, origin.Position + direction * length, lag);

        foreach (var target in _candidates)
        {
            var current = _physics.GetPhysicsTransform(target);
            var motion = Vector2.Zero;

            if (!TryGetRewound(target, lag, fraction, origin.MapId, out var rewound))
                rewound = current;
            else if (TryGetRewound(target, lag + 1, fraction + 1f - step, origin.MapId, out var before))
                motion = GetMotion(before, rewound);

            var start = new PhysicsTransform(rewound.Position - motion, rewound.Quaternion2D);
            if (!_sweep.TryGetHit(target, start, motion, origin.Position, direction, length, radius, mask, layer, out var hit))
                continue;

            if (!_sweep.TryGetHit(target, current, Vector2.Zero, origin.Position, direction, length, radius, mask, layer, out _)
                && IsBehindCover(target, shotOrigin, rewound.Position, current.Position, mask, lag))
            {
                continue;
            }

            hits.Add(hit);
        }
    }

    private void CollectRewoundRay(MapCoordinates origin, Vector2 direction, float length, int mask, int lag, List<ADTSweepHit> hits)
    {
        FindCandidates(origin, origin.Position + direction * length, lag);

        foreach (var target in _candidates)
        {
            var current = _physics.GetPhysicsTransform(target);
            if (!TryGetRewound(target, lag, 0f, origin.MapId, out var rewound))
                rewound = current;

            if (!_sweep.TryGetRayHit(target, rewound, origin.Position, direction, length, mask, out var hit))
                continue;

            if (!_sweep.TryGetRayHit(target, current, origin.Position, direction, length, mask, out _)
                && IsBehindCover(target, origin, rewound.Position, current.Position, mask, lag))
            {
                continue;
            }

            hits.Add(hit);
        }
    }

    private void FindCandidates(MapCoordinates origin, Vector2 end, int lag)
    {
        var travelled = lag * (float) _timing.TickPeriod.TotalSeconds * MaxTargetSpeed;
        var margin = Math.Clamp(BaseSearchMargin + travelled, BaseSearchMargin, MaxSearchMargin);
        var bounds = new Box2(Vector2.Min(origin.Position, end), Vector2.Max(origin.Position, end)).Enlarged(margin);

        _candidates.Clear();
        _lookup.GetEntitiesIntersecting(origin.MapId, bounds, _candidates, LookupFlags.Dynamic | LookupFlags.Static | LookupFlags.Approximate);
    }

    private static Vector2 GetMotion(PhysicsTransform from, PhysicsTransform to)
    {
        var motion = to.Position - from.Position;
        return motion.LengthSquared() < MaxHistoryStep * MaxHistoryStep ? motion : Vector2.Zero;
    }

    private bool IsBehindCover(EntityUid target, MapCoordinates shotOrigin, Vector2 rewound, Vector2 current, int mask, int lag)
    {
        var grace = ToTicks(_coverMs);
        if (lag <= grace || (current - rewound).LengthSquared() < CoverMinDistance * CoverMinDistance)
            return false;

        if (!_sweep.IsBlocked(shotOrigin.MapId, shotOrigin.Position, current, mask, IsNotCover))
            return false;

        return TryGetRewound(target, grace, 0f, shotOrigin.MapId, out var recent)
               && _sweep.IsBlocked(shotOrigin.MapId, shotOrigin.Position, recent.Position, mask, IsNotCover);
    }

    private bool IsNotCover(EntityUid uid)
    {
        if (!_physicsQuery.TryComp(uid, out var body) || body.BodyType != BodyType.Static || _lagQuery.HasComp(uid))
            return true;

        return _requireTargetQuery.TryComp(uid, out var requireTarget) && requireTarget.Active;
    }

    private bool TryGetRewound(EntityUid uid, int lag, float fraction, MapId map, out PhysicsTransform transform)
    {
        transform = PhysicsTransform.Empty;

        var time = _timing.CurTime - _timing.TickPeriod * lag;
        if (!TryGetPast(uid, time, out var past, out var rotation) || past.MapId != map)
            return false;

        var position = past.Position;
        if (fraction > 0f
            && TryGetPast(uid, time + _timing.TickPeriod, out var next, out _)
            && next.MapId == map
            && (next.Position - position).LengthSquared() < MaxHistoryStep * MaxHistoryStep)
        {
            position = Vector2.Lerp(position, next.Position, fraction);
        }

        transform = new PhysicsTransform(position, rotation);
        return true;
    }

    private bool TryGetPast(EntityUid uid, TimeSpan time, out MapCoordinates position, out Angle rotation)
    {
        var xform = Transform(uid);
        var coordinates = xform.Coordinates;
        var localRotation = xform.LocalRotation;

        if (_lagQuery.TryComp(uid, out var lag))
        {
            var found = false;
            foreach (var (moved, pastCoordinates, pastRotation) in lag.Positions)
            {
                if (found && moved > time + HistoryEpsilon)
                    break;

                coordinates = pastCoordinates;
                localRotation = pastRotation;
                found = true;
            }
        }

        position = MapCoordinates.Nullspace;
        rotation = Angle.Zero;

        if (!coordinates.IsValid(EntityManager))
            return false;

        if (_lagQuery.HasComp(coordinates.EntityId))
        {
            if (!TryGetPast(coordinates.EntityId, time, out var parentPosition, out var parentRotation))
                return false;

            position = parentPosition.Offset(parentRotation.RotateVec(coordinates.Position));
            rotation = parentRotation + localRotation;
            return true;
        }

        position = _transform.ToMapCoordinates(coordinates, false);
        rotation = _transform.GetWorldRotation(coordinates.EntityId) + localRotation;
        return true;
    }
}
