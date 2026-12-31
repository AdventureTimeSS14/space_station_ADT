using Content.Shared._Mono.Weapons.Ranged.Components;
using System.Numerics;
using Content.Shared.Interaction;
using Content.Shared.Projectiles;
using Robust.Server.GameObjects;
using Robust.Shared.Physics.Components;
using Robust.Shared.Utility;

namespace Content.Server._Mono.Projectiles.TargetSeeking;

/// <summary>
///     Handles the logic for target-seeking projectiles.
/// </summary>
public sealed partial class TargetSeekingSystem : EntitySystem
{
    [Dependency] private SharedTransformSystem _transform = null!;
    [Dependency] private RotateToFaceSystem _rotateToFace = null!;
    [Dependency] private PhysicsSystem _physics = null!;

    private EntityQuery<ProjectileComponent> _projectileQuery;
    private EntityQuery<PhysicsComponent> _physicsQuery;

    public override void Initialize()
    {
        base.Initialize();

        _projectileQuery = GetEntityQuery<ProjectileComponent>();
        _physicsQuery = GetEntityQuery<PhysicsComponent>();

        SubscribeLocalEvent<TargetSeekingComponent, ProjectileHitEvent>(OnProjectileHit);
        SubscribeLocalEvent<TargetSeekingComponent, EntParentChangedMessage>(OnParentChanged);

        SubscribeLocalEvent<TargetSeekingComponent, ComponentShutdown>(OnTargetSeekingShutdown);
    }

    private void OnTargetSeekingShutdown(Entity<TargetSeekingComponent> seekerEntity, ref ComponentShutdown args)
    {
        if (seekerEntity.Comp.CurrentTarget is { } oldTargetEntity)
            OnChangingSeekingTarget(seekerEntity, oldTargetEntity);
    }

    /// <summary>
    /// Called on a seeker when its <see cref="TargetSeekingComponent.CurrentTarget"/> is changed, directed at the new target.
    /// </summary>
    private void OnStartingSeeking(Entity<TargetSeekingComponent, TransformComponent?> seekerTransformEntity, EntityUid newTargetUid)
    {
        if (!Resolve(seekerTransformEntity, ref seekerTransformEntity.Comp2))
            return;

        var startedSeekingEvent = new EntityStartedBeingSeekedTargetEvent(seekerTransformEntity!, seekerTransformEntity.Comp1.ExposesTracking);
        RaiseLocalEvent(newTargetUid, ref startedSeekingEvent);
    }

    /// <summary>
    /// Called on a seeker when it either loses or changes its <see cref="TargetSeekingComponent.CurrentTarget"/>, directed at the old target.
    /// </summary>
    private void OnChangingSeekingTarget(Entity<TargetSeekingComponent, TransformComponent?> seekerTransformEntity, EntityUid oldTargetUid)
    {
        if (!Resolve(seekerTransformEntity, ref seekerTransformEntity.Comp2))
            return;

        // because you shouldn't be calling this outside of SetSeekerTarget and OnTargetSeekingShutdown improperly
        DebugTools.AssertNotNull(seekerTransformEntity.Comp1.CurrentTarget, "When raising EntityStoppedBeingSeekedTarget, CurrentTarget was already set to null!");

        var changedSeekingEvent = new EntityStoppedBeingSeekedTargetEvent(seekerTransformEntity!, seekerTransformEntity.Comp1.ExposesTracking);
        RaiseLocalEvent(oldTargetUid, ref changedSeekingEvent);
    }

    /// <summary>
    /// Sets a target-seeking projectile's <see cref="TargetSeekingComponent.CurrentTarget"/>, and raises
    /// the appropriate events.
    /// </summary>
    // NOTE: In the future, someone could want to change this to separate whether `CurrentTarget` is null with whether the seeker is actually targeting something.
    //       If so, change this to take in whether the seeker should be targeting something, rather than whether the target exists.
    //       Then, you'd be free to set `CurrentTarget` without needing to use this function.. ideally.
    public void SetSeekerTarget(Entity<TargetSeekingComponent> seekerEntity, EntityUid? targetUid, TransformComponent? seekerTransform = null)
    {
        var (_, seekerComponent) = seekerEntity;

        // if the new target is different from the old target,
        if (seekerComponent.CurrentTarget != targetUid)
        {
            // and we had an old target, then raise changing-seeking
            if (seekerComponent.CurrentTarget is { } oldTargetUid)
                OnChangingSeekingTarget((seekerEntity, seekerComponent, seekerTransform), oldTargetUid);

            // and our new target isn't null, then raise starting-seeking
            if (targetUid != null)
                OnStartingSeeking((seekerEntity, seekerComponent, seekerTransform), targetUid.Value);
        }

        seekerComponent.CurrentTarget = targetUid;
    }

    /// <summary>
    /// Called when a target-seeking projectile hits something.
    /// </summary>
    private void OnProjectileHit(EntityUid uid, TargetSeekingComponent component, ref ProjectileHitEvent args)
    {
        // Reset the target since we've hit something
        SetSeekerTarget((uid, component), null);
    }

    /// <summary>
    /// Called when a target-seeking projectile changes parent (e.g., enters a grid).
    /// </summary>
    private void OnParentChanged(Entity<TargetSeekingComponent> seekerEntity, ref EntParentChangedMessage args)
    {
        // Check if the projectile has entered a grid
        if (args.Transform.GridUid == null)
            return;

        // LuaM Start
        if (GetLaunchGrid(seekerEntity.Owner) is { } grid && args.Transform.GridUid != grid)
        {
            seekerEntity.Comp.SeekingDisabled = true;
            SetSeekerTarget(seekerEntity, null);
        }
    }

    private EntityUid? GetLaunchGrid(EntityUid uid)
    {
        if (TryComp<ProjectileGridPhaseComponent>(uid, out var phase))
            return phase.SourceGrid;

        return _projectileQuery.TryComp(uid, out var projectile) &&
               TryComp<TransformComponent>(projectile.Shooter, out var shooter) ? shooter.GridUid : null;
    }
    // LuaM End

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<TargetSeekingComponent, PhysicsComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var seekingComp, out var body, out var xform))
        {
            // LuaM Start
            // The gun already gives the projectile an initial velocity. Do not add a second launch impulse.
            var worldVelocity = _physics.GetMapLinearVelocity(uid, body, xform);
            var heading = _transform.GetWorldRotation(xform).ToWorldVec();
            var velocity = worldVelocity;
            if (!seekingComp.Launched)
            {
                velocity += heading * Math.Max(0, seekingComp.LaunchSpeed - Vector2.Dot(velocity, heading));
                seekingComp.Launched = true;
            }

            velocity += heading * (seekingComp.Acceleration * frameTime);
            var speed = velocity.Length();
            if (speed > seekingComp.MaxSpeed && speed > 0f)
                velocity *= seekingComp.MaxSpeed / speed;

            _physics.SetLinearVelocity(uid, body.LinearVelocity + velocity - worldVelocity, body: body);
            // LuaM End

            // Skip seeking behavior if disabled (e.g., after entering an enemy grid)
            if (seekingComp.SeekingDisabled)
                continue;

            if (seekingComp.TrackDelay > 0f)
            {
                seekingComp.TrackDelay -= frameTime;
                continue;
            }

            // If we have a target, track it using the selected algorithm
            if (seekingComp.CurrentTarget.HasValue && !TerminatingOrDeleted(seekingComp.CurrentTarget))
            {
                var target = seekingComp.CurrentTarget.Value;
                // LuaM Start
                if (!_physicsQuery.TryComp(target, out var targetBody) || Transform(target).MapID != xform.MapID ||
                    target == GetLaunchGrid(uid))
                {
                    SetSeekerTarget((uid, seekingComp), null);
                    continue;
                }
                // LuaM End

                var targetXform = Transform(target);

                Angle wantAngle = new Angle(0);
                switch (seekingComp.TrackingAlgorithm)
                {
                    case TrackingMethod.Direct:
                        wantAngle = ApplyDirectTracking((uid, xform), (target, targetXform), frameTime); break;
                    case TrackingMethod.Predictive:
                        wantAngle = ApplyPredictiveTracking((uid, seekingComp, body, xform), (target, targetBody, targetXform), frameTime); break;
                    case TrackingMethod.AdvancedPredictive:
                        wantAngle = ApplyAdvancedTracking((uid, seekingComp, body, xform), (target, targetBody, targetXform), frameTime); break;
                }

                _rotateToFace.TryRotateTo(
                    uid,
                    wantAngle,
                    frameTime,
                    seekingComp.Tolerance,
                    seekingComp.TurnRate?.Theta ?? MathF.PI * 2,
                    xform
                );
            }
            else
            {
                // Try to acquire a new target
                AcquireTarget(uid, seekingComp, xform);
            }
        }
    }

    /// <summary>
    /// Finds the closest valid target within range and tracking parameters.
    /// </summary>
    public void AcquireTarget(EntityUid uid, TargetSeekingComponent component, TransformComponent transform)
    {
        var closestDistance = float.MaxValue;
        EntityUid? bestTarget = null;

        // LuaM Start
        var launchGrid = GetLaunchGrid(uid);
        var sourcePos = _transform.GetWorldPosition(transform);
        var currentRotation = _transform.GetWorldRotation(transform);
        // LuaM End
        var shuttleQuery = EntityQueryEnumerator<TargetSeekingTargetComponent>();

        while (shuttleQuery.MoveNext(out var targetUid, out _))
        {
            var targetXform = Transform(targetUid);
            if (targetXform.MapID != transform.MapID || launchGrid != null && targetXform.GridUid == launchGrid) // LuaM
                continue;

            // If this entity has a grid UID, use that as our actual target
            // This targets the ship grid rather than just the console
            var actualTarget = targetXform.GridUid ?? targetUid;

            // Get angle to the target
            var targetPos = _transform.ToMapCoordinates(targetXform.Coordinates).Position;
            var angleToTarget = (targetPos - sourcePos).ToWorldAngle();

            // Check if target is within field of view
            var angleDifference = Angle.ShortestDistance(currentRotation, angleToTarget).Degrees;
            if (MathF.Abs((float)angleDifference) > component.ScanArc / 2)
            {
                continue; // Target is outside our field of view
            }

            // Calculate distance to target
            var distance = Vector2.Distance(sourcePos, targetPos);

            // Skip if target is out of range
            if (distance > component.DetectionRange)
                continue;

            // If this is closer than our previous best target, update
            if (closestDistance > distance)
            {
                closestDistance = distance;
                bestTarget = actualTarget;
            }
        }

        // Set our new target
        if (bestTarget.HasValue)
            SetSeekerTarget((uid, component), bestTarget, transform);
    }

    /// <summary>
    /// Advanced tracking that predicts where the target will be based on its velocity.
    /// </summary>
    public Angle ApplyPredictiveTracking(Entity<TargetSeekingComponent, PhysicsComponent, TransformComponent> ent, Entity<PhysicsComponent, TransformComponent> target, float frameTime)
    {
        // Get current positions
        var currentTargetPosition = _transform.GetWorldPosition(target.Comp2);
        var sourcePosition = _transform.GetWorldPosition(ent.Comp3);

        // Calculate current distance
        var toTargetVec = currentTargetPosition - sourcePosition;
        var currentDistance = toTargetVec.Length();

        var targetVelocity = _physics.GetMapLinearVelocity(target, target.Comp1, target.Comp2);
        var ourVelocity = _physics.GetMapLinearVelocity(ent, ent.Comp2, ent.Comp3);
        var relVel = ourVelocity - targetVelocity;

        // LuaM Start
        if (currentDistance < 0.001f)
            return _transform.GetWorldRotation(ent.Comp3);

        var closingRate = Vector2.Dot(relVel, toTargetVec) / currentDistance;
        if (closingRate <= 0.001f)
            return toTargetVec.ToWorldAngle();

        var timeToIntercept = currentDistance / closingRate;
        // LuaM End

        // Predict where the target will be when we reach it
        var predictedPosition = currentTargetPosition + (targetVelocity * timeToIntercept);

        // Calculate angle to the predicted position
        var targetAngle = (predictedPosition - sourcePosition).ToWorldAngle();

        return targetAngle;
    }

    /// <summary>
    /// More advanced and accurate tracking.
    /// Works best for missiles with low friction and high max speed, where they spend all or most of their lifetime accelerating and being under max speed.
    /// </summary>
    // see: https://github.com/Ilya246/orbitfight/blob/master/src/entities.cpp for original
    public Angle ApplyAdvancedTracking(Entity<TargetSeekingComponent, PhysicsComponent, TransformComponent> ent, Entity<PhysicsComponent, TransformComponent> target, float frameTime)
    {
        var accel = ent.Comp1.Acceleration;

        var ownVel = _physics.GetMapLinearVelocity(ent, ent.Comp2, ent.Comp3);
        var ownPos = _transform.GetWorldPosition(ent.Comp3);
        var targetVel = _physics.GetMapLinearVelocity(target, target.Comp1, target.Comp2);
        var targetPos = _transform.GetWorldPosition(target.Comp2);
        var relVel = targetVel - ownVel;
        var relPos = targetPos - ownPos;

        return CalculateAdvancedTracking(relPos, relVel, accel);
    }

    public float CalculateAdvancedTrackingTime(Vector2 relPos, Vector2 relVel, float accel)
    {
        if (accel <= 0f || relPos.LengthSquared() < 1e-6f) // LuaM
            return 0f;

        const int guidanceIterations = 3;

        var vel = relVel.Length();
        var refVec = vel == 0f ? new Vector2(1f, 0f) : relVel / vel;
        var projX = Vector2.Dot(relPos, refVec);
        var projY = relPos.Y * refVec.X - relPos.X * refVec.Y;
        var itime = GuessInterceptTime(0f, -projX, -vel, projY, accel);
        for (var i = 0; i < guidanceIterations; i++)
            itime = GuessInterceptTime(itime, -projX, -vel, projY, accel);

        return float.IsFinite(itime) && itime >= 0f ? itime : 0f; // LuaM

        // the explanation for how this works would take more space than the enclosing method so it's not included here
        float GuessInterceptTime(float prev, float x0, float vel, float y0, float accel)
        {
            var x = x0 + vel * prev;
            var d = MathF.Sqrt(x * x + y0 * y0);
            if (d < 0.001f) // LuaM
                return prev;

            var dd = vel * x / d;
            return (dd + MathF.Sqrt(dd * dd + 2f * accel * (d - dd * prev))) / (accel);
        }
    }

    public Angle CalculateAdvancedTracking(Vector2 relPos, Vector2 relVel, float accel)
    {
        var itime = CalculateAdvancedTrackingTime(relPos, relVel, accel);
        var targetRot = (relPos + relVel * itime).ToWorldAngle();

        return targetRot;
    }

    /// <summary>
    /// Basic tracking that points directly at the current target position.
    /// </summary>
    public Angle ApplyDirectTracking(Entity<TransformComponent> ent, Entity<TransformComponent> target, float frameTime)
    {
        // Get the angle directly toward the target
        var angleToTarget = (_transform.GetWorldPosition(target.Comp) - _transform.GetWorldPosition(ent.Comp)).ToWorldAngle();

        return angleToTarget;
    }
}
