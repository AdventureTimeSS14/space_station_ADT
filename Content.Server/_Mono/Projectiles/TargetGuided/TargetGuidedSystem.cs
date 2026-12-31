using System.Numerics;
using Content.Shared.Interaction;
using Content.Shared._Mono.Weapons.Ranged.Components;
using Robust.Shared.Physics.Components;
using Content.Shared._Mono.FireControl;
using Robust.Server.GameObjects;
using EntityCoordinates = Robust.Shared.Map.EntityCoordinates;

namespace Content.Server._Mono.Projectiles.TargetGuided;

/// <summary>
/// Handles the logic for cursor-guided projectiles.
/// </summary>
public sealed partial class TargetGuidedSystem : EntitySystem
{
    [Dependency] private SharedTransformSystem _transform = null!;
    [Dependency] private RotateToFaceSystem _rotateToFace = null!;
    [Dependency] private PhysicsSystem _physics = null!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<TargetGuidedComponent, TransformComponent, PhysicsComponent>();
        while (query.MoveNext(out var uid, out var guidedComp, out var xform, out var body))
        {
            // Update lifetime
            guidedComp.CurrentLifetime += frameTime;
            if (guidedComp.CurrentLifetime >= guidedComp.MaxLifetime)
            {
                QueueDel(uid);
                continue;
            }

            // Update cursor tracking time
            guidedComp.TimeSinceLastUpdate += frameTime;

            // Update time since cursor has actually moved
            guidedComp.TimeSinceLastCursorMovement += frameTime;

            // LuaM Start
            guidedComp.CurrentSpeed = Math.Min(guidedComp.MaxSpeed,
                Math.Max(guidedComp.CurrentSpeed, guidedComp.LaunchSpeed) + guidedComp.Acceleration * frameTime);

            if (!guidedComp.ControlPermanentlyLost && HasLostConnection(uid, guidedComp))
            {
                guidedComp.FixedDirection = _transform.GetWorldRotation(xform);
                guidedComp.ConnectionLost = true;
                guidedComp.ControlPermanentlyLost = true;
            }

            if (!guidedComp.ControlPermanentlyLost)
                GuideToTarget(uid, guidedComp, xform, frameTime);
            else if (guidedComp.FixedDirection is { } fixedDirection)
                _transform.SetWorldRotation(xform, fixedDirection);

            // LinearVelocity is relative to the parent. Keep the same world speed across grid transitions.
            var velocity = _transform.GetWorldRotation(xform).ToWorldVec() * guidedComp.CurrentSpeed;
            _physics.SetLinearVelocity(uid, body.LinearVelocity + velocity - _physics.GetMapLinearVelocity(uid, body, xform), body: body);
            // LuaM End
        }
    }

    /// <summary>
    /// Sets the target position for a guided projectile.
    /// </summary>
    public void SetTargetPosition(EntityUid uid, EntityCoordinates coordinates, TargetGuidedComponent? component = null)
    {
        if (!Resolve(uid, ref component))
            return;

        // If control has been permanently lost, ignore new targeting commands
        if (component.ControlPermanentlyLost || !coordinates.IsValid(EntityManager) ||
            Transform(coordinates.EntityId).MapID != Transform(uid).MapID) // LuaM
            return;

        // Store the previous position to check if it's changed
        component.PreviousCursorPosition = component.TargetPosition;

        // If the position has changed, reset fallback timers
        if (component.TargetPosition is { } previous && previous.IsValid(EntityManager)) // LuaM
        {
            // Convert both coordinates to map positions to compare them
            var currentMapPos = _transform.ToMapCoordinates(coordinates);
            var previousMapPos = _transform.ToMapCoordinates(previous);

            // Check if they're on the same map and calculate distance
            if (currentMapPos.MapId == previousMapPos.MapId)
            {
                var distance = Vector2.Distance(currentMapPos.Position, previousMapPos.Position);
                if (distance > 0.1f)
                {
                    // Reset the timer only when the cursor actually moves
                    component.TimeSinceLastCursorMovement = 0f;
                }
            }
            else
            {
                // Different maps - definitely moved
                component.TimeSinceLastCursorMovement = 0f;
            }
        }

        // Always reset the update time as we're receiving input
        component.TimeSinceLastUpdate = 0f;
        component.TargetPosition = coordinates;
    }

    /// <summary>
    /// Guides the projectile toward its target position.
    /// </summary>
    private void GuideToTarget(EntityUid uid, TargetGuidedComponent guidedComp, TransformComponent xform, float frameTime)
    {
        if (guidedComp.TargetPosition is not { } target || !target.IsValid(EntityManager)) // LuaM
            return;

        // Get the positions in map coordinates
        var targetPos = _transform.ToMapCoordinates(target);
        var missilePos = _transform.ToMapCoordinates(xform.Coordinates);

        // Skip if on different maps
        if (targetPos.MapId != missilePos.MapId)
            return;

        // Calculate angle to the target position
        var angleToTarget = (targetPos.Position - missilePos.Position).ToWorldAngle();

        // Rotate toward that angle at our turn rate
        _rotateToFace.TryRotateTo(
            uid,
            angleToTarget,
            frameTime,
            new Angle(MathF.PI * 2), // Full rotation allowed
            guidedComp.TurnRate?.Theta ?? MathF.PI * 2,
            xform
        );
    }

    /// <summary>
    /// Determines if the missile has lost connection to its controlling console.
    /// When connection is lost, the missile should maintain its current direction.
    /// </summary>
    private bool HasLostConnection(EntityUid uid, TargetGuidedComponent component)
    {
        // Check if cursor hasn't been updated for too long (console closed/UI not active)
        if (component.TimeSinceLastUpdate > component.FallbackTime)
            return true;

        // Check if cursor hasn't moved for too long
        if (component.TimeSinceLastCursorMovement > component.FallbackTime)
            return true;

        // Check if controlling console still exists
        if (component.ControllingConsole.HasValue)
        {
            if (!TryComp<TransformComponent>(component.ControllingConsole, out var consoleTransform) ||
                !consoleTransform.Anchored || consoleTransform.MapID != Transform(uid).MapID ||
                !TryComp<ProjectileGridPhaseComponent>(uid, out var phase) || consoleTransform.GridUid != phase.SourceGrid) // LuaM
                return true;

            // Check if console is still powered/functioning
            if (!TryComp<FireControlConsoleComponent>(component.ControllingConsole.Value, out var console) ||
                console.ConnectedServer == null)
                return true;
        }

        return false;
    }
}
