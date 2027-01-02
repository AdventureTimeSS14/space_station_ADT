using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Content.Shared.ADT.CCVar;
using Content.Shared.ADT.Crawling.Components;
using Content.Shared.ADT.Damage;
using Content.Shared.ADT.Weapons.Ranged.Prediction;
using Content.Shared.ADT.Weapons.Ranged.Upgrades;
using Content.Shared.CCVar;
using Content.Shared.Friction;
using Content.Shared.Mobs.Components;
using Content.Shared.Projectiles;
using Content.Shared.Weapons.Misc;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Client.GameObjects;
using Robust.Client.Timing;
using Robust.Shared;
using Robust.Shared.Configuration;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Dynamics;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Spawners;
using PhysicsTransform = Robust.Shared.Physics.Transform;

namespace Content.Client.ADT.Weapons.Ranged.Prediction;

public sealed partial class ADTProjectilePredictionSystem : EntitySystem
{
    [Dependency] private ADTGunUpgradeSystem _upgrades = default!;
    [Dependency] private ADTHitPredictionSystem _hitPrediction = default!;
    [Dependency] private ADTProjectileSweepSystem _sweep = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private IClientGameTiming _timing = default!;
    [Dependency] private IClientNetManager _net = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private PointLightSystem _light = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private EntityQuery<MobStateComponent> _mobQuery = default!;

    public const float MuzzleOffset = 0.35f;

    private const uint MatchTolerance = 6;
    private const uint UnmatchedTicks = 5;
    private const float MaxLifetime = 10f;
    private const float BlendTime = 0.1f;
    private const float MinSweepLength = 0.001f;
    private const float MaxSweepLength = 20f;
    private const float SearchMargin = 2f;
    private const float MaxMobStep = 1f;
    private const float StopTolerance = 1f;
    private const float VelocityTolerance = 0.15f;
    private const float MinMatchDirection = 0.7f;
    private const float MinDampedSpeed = 0.3f;

    private readonly HashSet<Entity<MobStateComponent>> _mobs = new();
    private Dictionary<EntityUid, Vector2> _mobPositions = new();
    private Dictionary<EntityUid, Vector2> _previousMobPositions = new();
    private readonly List<ADTSweepHit> _hits = new();

    private TimeSpan _lastFrame;
    private int _maxRewindMs;
    private int _pingSlackMs;

    public bool Enabled { get; private set; }

    public override void Initialize()
    {
        base.Initialize();

        UpdatesOutsidePrediction = true;
        UpdatesAfter.Add(typeof(TransformSystem));

        SubscribeLocalEvent<ADTClientProjectileComponent, ComponentShutdown>(OnShutdown);
        Subs.CVar(_cfg, ADTCCVars.GunPrediction, value => Enabled = value, true);
        Subs.CVar(_cfg, ADTCCVars.GunLagCompensationMaxMs, value => _maxRewindMs = value, true);
        Subs.CVar(_cfg, ADTCCVars.GunLagCompensationPingSlackMs, value => _pingSlackMs = value, true);
    }

    public bool IsWithinRewindLimit()
    {
        var ping = _net.ServerChannel?.Ping ?? 0;
        var allowed = Math.Min(_maxRewindMs, Math.Max(0, (int) ping) + _pingSlackMs);
        var lag = (long) _timing.CurTick.Value - _timing.LastRealTick.Value;
        return lag * _timing.TickPeriod.TotalMilliseconds <= allowed;
    }

    public bool CanPredict(EntityUid gun, EntityPrototype prototype, [NotNullWhen(true)] out Fixture? fixture)
    {
        fixture = null;

        if (!Enabled
            || HasComp<ADTGunPredictionIgnoredComponent>(gun)
            || prototype.HasComp<ADTGunPredictionIgnoredComponent>(Factory)
            || prototype.HasComp<GrapplingProjectileComponent>(Factory)
            || !prototype.HasComp<ProjectileComponent>(Factory)
            || !prototype.TryComp<FixturesComponent>(out var fixtures, Factory))
        {
            return false;
        }

        return fixtures.Fixtures.TryGetValue(SharedProjectileSystem.ProjectileFixture, out fixture);
    }

    public EntityUid SpawnVisual(EntityPrototype prototype, EntityCoordinates coordinates)
    {
        var registry = new ComponentRegistry();
        CopyEntry<ProjectileComponent>(prototype, registry);
        CopyEntry<SpriteComponent>(prototype, registry);
        CopyEntry<PointLightComponent>(prototype, registry);
        CopyEntry<ProjectileIgnoreCrawlingComponent>(prototype, registry);
        CopyEntry<ADTProjectilePassDeadComponent>(prototype, registry);

        var uid = SpawnAttachedTo(null, coordinates);
        Transform(uid).GridTraversal = false;
        EntityManager.AddComponents(uid, registry);
        EnsureComp<PhysicsComponent>(uid);
        return uid;
    }

    public void Launch(
        EntityUid uid,
        EntityPrototype prototype,
        Entity<GunComponent> gun,
        int index,
        int count,
        Fixture fixture,
        Vector2 shooterPosition,
        Vector2 direction,
        float speed)
    {
        RemoveRejected(gun, gun.Comp.ShotNumber, index);

        var comp = EnsureComp<ADTClientProjectileComponent>(uid);
        var xform = Transform(uid);

        comp.Prototype = prototype;
        comp.Fixture = fixture;
        comp.Gun = gun;
        comp.Parent = xform.ParentUid;
        comp.Tick = _timing.CurTick;
        comp.Number = gun.Comp.ShotNumber;
        comp.Index = index;
        comp.StartTime = _timing.CurTime + _timing.TickPeriod;
        comp.StartRealTick = _timing.LastRealTick;
        comp.Origin = xform.LocalPosition;
        comp.Velocity = direction * speed;
        comp.LastPosition = shooterPosition;
        comp.AngleOffset = Comp<ProjectileComponent>(uid).Angle;
        comp.Radius = _sweep.GetRadius(fixture);
        comp.Damping = _cfg.GetCVar(CCVars.AirFriction) * (prototype.TryComp<TileFrictionModifierComponent>(out var friction, Factory) ? friction.Modifier : 1f);
        comp.FlightTime = GetFlightTime(prototype, _upgrades.GetLifetimeMultiplier(gun, index, count));

        _transform.SetLocalRotationNoLerp(uid, direction.ToWorldAngle() + comp.AngleOffset, xform);
    }

    private float GetFlightTime(EntityPrototype prototype, float multiplier)
    {
        if (!prototype.TryComp<TimedDespawnComponent>(out var despawn, Factory))
            return MaxLifetime;

        var lifetime = despawn.Lifetime * multiplier;
        if (lifetime >= MaxLifetime)
            return MaxLifetime;

        var tick = (float) _timing.TickPeriod.TotalSeconds;
        var ticks = 0;

        do
        {
            lifetime -= tick;
            ticks++;
        }
        while (lifetime > 0f);

        var substeps = MathF.Ceiling(_cfg.GetCVar(CVars.TargetMinimumTickrate) / (float) _timing.TickRate);
        return (ticks - 1f / substeps) * tick;
    }

    private void RemoveRejected(EntityUid gun, int number, int index)
    {
        var query = EntityQueryEnumerator<ADTClientProjectileComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.Gun == gun && comp.Number == number && comp.Index == index && comp.Server == null)
                QueueDel(uid);
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (!_timing.IsFirstTimePredicted)
            return;

        var query = EntityQueryEnumerator<ADTClientProjectileComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (!IsStillValid((uid, comp)))
                QueueDel(uid);
        }
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (_lastFrame != _timing.CurTime)
        {
            _lastFrame = _timing.CurTime;
            (_previousMobPositions, _mobPositions) = (_mobPositions, _previousMobPositions);
            _mobPositions.Clear();
        }

        var query = EntityQueryEnumerator<ADTClientProjectileComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var comp, out var xform))
        {
            if (comp.Server is { } server && !TerminatingOrDeleted(server))
                Hide(server);

            if (!comp.Stopped && !TerminatingOrDeleted(comp.Parent))
                Fly((uid, comp, xform));
        }
    }

    private void OnShutdown(Entity<ADTClientProjectileComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.Server is not { } server || TerminatingOrDeleted(server))
            return;

        if (TryComp<SpriteComponent>(server, out var sprite))
            _sprite.SetVisible((server, sprite), ent.Comp.ServerSpriteVisible);

        if (TryComp<PointLightComponent>(server, out var light))
            _light.SetEnabled(server, ent.Comp.ServerLightEnabled, light);
    }

    private bool IsStillValid(Entity<ADTClientProjectileComponent> ent)
    {
        if (TerminatingOrDeleted(ent.Comp.Parent) || (_timing.CurTime - ent.Comp.StartTime).TotalSeconds > MaxLifetime)
            return false;

        if (ent.Comp.Server is { } server)
            return FollowsPrediction(ent.Comp, server);

        if (TryFindServerProjectile(ent.Comp, out var match))
            return TryMatch(ent.Comp, match.Value);

        return _timing.LastRealTick.Value <= ent.Comp.Tick.Value + UnmatchedTicks;
    }

    private bool TryFindServerProjectile(
        ADTClientProjectileComponent comp,
        [NotNullWhen(true)] out Entity<ADTPredictedProjectileComponent, PhysicsComponent, TransformComponent>? match)
    {
        match = null;

        var query = EntityQueryEnumerator<ADTPredictedProjectileComponent, PhysicsComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var projectile, out var body, out var xform))
        {
            if (projectile.Gun != comp.Gun || projectile.Number != comp.Number || projectile.Index != comp.Index || projectile.Claimed)
                continue;

            if (Math.Abs((long) projectile.Tick.Value - comp.Tick.Value) > MatchTolerance)
                continue;

            match = (uid, projectile, body, xform);
            return true;
        }

        return false;
    }

    private bool TryMatch(ADTClientProjectileComponent comp, Entity<ADTPredictedProjectileComponent, PhysicsComponent, TransformComponent> server)
    {
        server.Comp1.Claimed = true;

        var velocity = _physics.GetMapLinearVelocity(server.Owner, server.Comp2, server.Comp3);
        var localVelocity = (-_transform.GetWorldRotation(comp.Parent)).RotateVec(server.Comp2.LinearVelocity);
        var product = localVelocity.Length() * comp.Velocity.Length();

        if (server.Comp3.MapID == MapId.Nullspace
            || !server.Comp1.Origin.IsValid(EntityManager)
            || product <= 0f
            || Vector2.Dot(localVelocity, comp.Velocity) / product < MinMatchDirection)
        {
            return false;
        }

        comp.ServerSpriteVisible = TryComp<SpriteComponent>(server.Owner, out var sprite) && sprite.Visible;
        comp.ServerLightEnabled = TryComp<PointLightComponent>(server.Owner, out var light) && light.Enabled;
        comp.Server = server.Owner;
        comp.ServerOrigin = _transform.WithEntityId(server.Comp1.Origin, comp.Parent).Position;
        comp.ServerVelocity = localVelocity;
        comp.ServerMapVelocity = velocity;
        comp.MatchedAt = _timing.RealTime;

        Hide(server.Owner);
        return true;
    }

    private bool FollowsPrediction(ADTClientProjectileComponent comp, EntityUid server)
    {
        if (TerminatingOrDeleted(server) || !TryComp<PhysicsComponent>(server, out var body))
            return false;

        var xform = Transform(server);
        if (xform.MapID == MapId.Nullspace)
            return false;

        var velocity = _physics.GetMapLinearVelocity(server, body, xform);
        var expected = comp.ServerMapVelocity;
        if (comp.Damping > 0f)
            expected *= Math.Clamp(Vector2.Dot(velocity, expected) / expected.LengthSquared(), MinDampedSpeed, 1f);

        if ((velocity - expected).Length() > comp.ServerMapVelocity.Length() * VelocityTolerance)
            return false;

        if (!comp.Stopped)
            return true;

        var position = _transform.WithEntityId(xform.Coordinates, comp.Parent).Position;
        return (position - comp.ServerOrigin).Length() <= comp.StopDistance + StopTolerance;
    }

    private void Hide(EntityUid uid)
    {
        if (TryComp<SpriteComponent>(uid, out var sprite) && sprite.Visible)
            _sprite.SetVisible((uid, sprite), false);

        if (TryComp<PointLightComponent>(uid, out var light) && light.Enabled)
            _light.SetEnabled(uid, false, light);
    }

    private void Fly(Entity<ADTClientProjectileComponent, TransformComponent> ent)
    {
        var comp = ent.Comp1;
        var ticks = Math.Max(0L, (long) _timing.LastRealTick.Value - comp.StartRealTick.Value);
        var elapsed = (float) (_timing.TickPeriod * ticks + _timing.TickRemainder).TotalSeconds;
        var expired = elapsed >= comp.FlightTime;
        elapsed = MathF.Min(elapsed, comp.FlightTime);

        if (comp.Damping > 0f)
            elapsed = (1f - MathF.Exp(-comp.Damping * elapsed)) / comp.Damping;

        var position = comp.Origin + comp.Velocity * elapsed;
        var velocity = comp.Velocity;

        if (comp.Server != null)
        {
            var blend = Math.Clamp((float) (_timing.RealTime - comp.MatchedAt).TotalSeconds / BlendTime, 0f, 1f);
            position = Vector2.Lerp(position, comp.ServerOrigin + comp.ServerVelocity * elapsed, blend);
            velocity = Vector2.Lerp(velocity, comp.ServerVelocity, blend);
        }

        if (TryFindHit(ent, position, out var hitPosition, out var target))
        {
            position = hitPosition;
            Stop((ent.Owner, comp), position);
            PredictHit(comp, ent.Owner, target, position);
        }
        else if (expired)
        {
            Stop((ent.Owner, comp), position);
        }

        comp.LastPosition = position;
        _transform.SetLocalPositionNoLerp(ent.Owner, position, ent.Comp2);
        _transform.SetLocalRotationNoLerp(ent.Owner, velocity.ToWorldAngle() + comp.AngleOffset, ent.Comp2);
    }

    private void Stop(Entity<ADTClientProjectileComponent> ent, Vector2 position)
    {
        ent.Comp.Stopped = true;
        ent.Comp.StopDistance = (position - ent.Comp.Origin).Length();
        Hide(ent.Owner);
    }

    private bool TryFindHit(Entity<ADTClientProjectileComponent, TransformComponent> ent, Vector2 position, out Vector2 hitPosition, out EntityUid target)
    {
        hitPosition = position;
        target = EntityUid.Invalid;

        var comp = ent.Comp1;
        var from = _transform.ToMapCoordinates(new EntityCoordinates(comp.Parent, comp.LastPosition));
        var to = _transform.ToMapCoordinates(new EntityCoordinates(comp.Parent, position));
        var delta = to.Position - from.Position;
        var length = delta.Length();

        if (from.MapId == MapId.Nullspace
            || length is < MinSweepLength or > MaxSweepLength
            || !TryComp<PhysicsComponent>(ent.Owner, out var body))
        {
            return false;
        }

        var direction = delta / length;
        var bounds = new Box2(Vector2.Min(from.Position, to.Position), Vector2.Max(from.Position, to.Position)).Enlarged(SearchMargin);

        _hits.Clear();
        _mobs.Clear();
        _lookup.GetEntitiesIntersecting(from.MapId, bounds, _mobs, LookupFlags.Dynamic | LookupFlags.Static | LookupFlags.Approximate);

        foreach (var mob in _mobs)
        {
            var transform = _physics.GetPhysicsTransform(mob);
            var motion = GetMobMotion(mob, transform.Position);
            if (_sweep.TryGetHit(
                    mob,
                    new PhysicsTransform(transform.Position - motion, transform.Quaternion2D),
                    motion,
                    from.Position,
                    direction,
                    length,
                    comp.Radius,
                    comp.Fixture.CollisionMask,
                    comp.Fixture.CollisionLayer,
                    out var hit))
            {
                _hits.Add(hit);
            }
        }

        _sweep.AddObstacles(from.MapId, from.Position, direction, length, comp.Radius, comp.Fixture, uid => IsIgnoredObstacle(ent.Owner, uid), _hits);
        _hits.Sort(static (a, b) => a.Distance.CompareTo(b.Distance));

        foreach (var hit in _hits)
        {
            if (!_sweep.CanCollide((ent.Owner, body), comp.Fixture, hit))
                continue;

            hitPosition = Vector2.Lerp(comp.LastPosition, position, hit.Distance / length);
            target = hit.Target;
            return true;
        }

        return false;
    }

    private Vector2 GetMobMotion(EntityUid mob, Vector2 position)
    {
        _mobPositions[mob] = position;

        if (!_previousMobPositions.TryGetValue(mob, out var previous))
            return Vector2.Zero;

        var motion = position - previous;
        return motion.LengthSquared() < MaxMobStep * MaxMobStep ? motion : Vector2.Zero;
    }

    public void AddMobRayHits(MapCoordinates origin, Vector2 direction, float length, int mask, EntityUid shooter, List<RayCastResults> results)
    {
        var end = origin.Position + direction * length;
        var bounds = new Box2(Vector2.Min(origin.Position, end), Vector2.Max(origin.Position, end)).Enlarged(SearchMargin);

        results.RemoveAll(result => _mobQuery.HasComp(result.HitEntity));
        _mobs.Clear();
        _lookup.GetEntitiesIntersecting(origin.MapId, bounds, _mobs, LookupFlags.Dynamic | LookupFlags.Static | LookupFlags.Approximate);

        foreach (var mob in _mobs)
        {
            if (mob.Owner != shooter
                && _sweep.TryGetRayHit(mob, _physics.GetPhysicsTransform(mob), origin.Position, direction, length, mask, out var hit))
            {
                results.Add(new RayCastResults(hit.Distance, origin.Position + direction * hit.Distance, mob));
            }
        }

        results.Sort(static (a, b) => a.Distance.CompareTo(b.Distance));
    }

    private void PredictHit(ADTClientProjectileComponent comp, EntityUid projectile, EntityUid target, Vector2 position)
    {
        if (comp.Confirmed || TerminatingOrDeleted(comp.Gun))
            return;

        var shot = new ADTGunShotId(GetNetEntity(comp.Gun), comp.Number, comp.Index);
        var shooter = CompOrNull<ProjectileComponent>(projectile)?.Shooter;
        _hitPrediction.PredictHit(shot, target, comp.Prototype, shooter, new EntityCoordinates(comp.Parent, position));
    }

    public void ConfirmHit(ADTGunShotId shot)
    {
        var gun = GetEntity(shot.Gun);
        var query = EntityQueryEnumerator<ADTClientProjectileComponent>();

        while (query.MoveNext(out _, out var comp))
        {
            if (comp.Gun == gun && comp.Index == shot.Index && comp.Number == shot.Number)
                comp.Confirmed = true;
        }
    }

    private bool IsIgnoredObstacle(EntityUid projectile, EntityUid uid)
    {
        return uid == projectile || _mobQuery.HasComp(uid);
    }

    private void CopyEntry<T>(EntityPrototype prototype, ComponentRegistry registry) where T : IComponent, new()
    {
        var name = Factory.GetComponentName<T>();
        if (prototype.Components.TryGetValue(name, out var entry))
            registry[name] = entry;
    }
}
