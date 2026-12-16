using System.Numerics;
using Content.Shared.ActionBlocker;
using Content.Shared.ADT.Damage.Events;
using Content.Shared.Damage.Components;
using Content.Shared.Input;
using Content.Shared.Mobs;
using Content.Shared.Movement.Events;
using Content.Shared.Movement.Systems;
using Content.Shared.Stunnable;
using Robust.Shared.Input;
using Robust.Shared.Input.Binding;
using Robust.Shared.Timing;

namespace Content.Shared.ADT.Posing;

public abstract partial class SharedPosingSystem : EntitySystem
{
    [Dependency] private ActionBlockerSystem _actionBlocker = default!;
    [Dependency] protected IGameTiming Timing = default!;

    public const float PixelStep = 1f / 32f;

    public const float AngleStep = 1f;

    public const float RepeatInterval = 1f / 30f;

    protected static readonly (MoveButtons Button, BoundKeyFunction Function)[] OffsetBindings =
    {
        (MoveButtons.Up, ContentKeyFunctions.PosingOffsetUp),
        (MoveButtons.Down, ContentKeyFunctions.PosingOffsetDown),
        (MoveButtons.Left, ContentKeyFunctions.PosingOffsetLeft),
        (MoveButtons.Right, ContentKeyFunctions.PosingOffsetRight),
    };

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PosingComponent, UpdateCanMoveEvent>(OnUpdateCanMove);
        SubscribeLocalEvent<PosingComponent, MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<PosingComponent, StunnedEvent>(OnStunned);
        SubscribeLocalEvent<PosingComponent, StaminaCritEvent>(OnStaminaCrit);
        SubscribeLocalEvent<StunnedComponent, ComponentInit>(OnStunnedInit);
        SubscribeLocalEvent<PosingComponent, MoveEvent>(OnMove);
        SubscribeLocalEvent<PosingComponent, ComponentShutdown>(OnPosingShutdown);

        var binds = CommandBinds.Builder
            .Bind(ContentKeyFunctions.PosingShift, BindHeld(
                uid => SetShifting(uid, true),
                uid => SetShifting(uid, false)));

        foreach (var (button, function) in OffsetBindings)
        {
            binds = binds.Bind(function, BindHeld(
                uid => SetOffsetHeld(uid, button, true),
                uid => SetOffsetHeld(uid, button, false)));
        }

        binds
            .Bind(ContentKeyFunctions.PosingTiltLeft, BindHeld(
                uid => SetTiltHeld(uid, true, true),
                uid => SetTiltHeld(uid, true, false)))
            .Bind(ContentKeyFunctions.PosingTiltRight, BindHeld(
                uid => SetTiltHeld(uid, false, true),
                uid => SetTiltHeld(uid, false, false)))
            .Register<SharedPosingSystem>();
    }

    public override void Shutdown()
    {
        base.Shutdown();
        CommandBinds.Unregister<SharedPosingSystem>();
    }

    private static InputCmdHandler BindHeld(Action<EntityUid?> down, Action<EntityUid?> up)
    {
        return InputCmdHandler.FromDelegate(
            session => down(session?.AttachedEntity),
            session => up(session?.AttachedEntity),
            handle: false);
    }

    private void OnUpdateCanMove(EntityUid uid, PosingComponent component, UpdateCanMoveEvent args)
    {
        if (component.Shifting)
            args.Cancel();
    }

    private void OnMobStateChanged(EntityUid uid, PosingComponent component, ref MobStateChangedEvent args)
    {
        ResetPosing(uid, component);
    }

    private void OnStunned(EntityUid uid, PosingComponent component, ref StunnedEvent args)
    {
        ResetPosing(uid, component);
    }

    private void OnStaminaCrit(EntityUid uid, PosingComponent component, ref StaminaCritEvent args)
    {
        ResetPosing(uid, component);
    }

    private void OnStunnedInit(EntityUid uid, StunnedComponent component, ComponentInit args)
    {
        if (TryComp<PosingComponent>(uid, out var posing))
            ResetPosing(uid, posing);
    }

    private void OnMove(EntityUid uid, PosingComponent component, ref MoveEvent args)
    {
        if (Timing.ApplyingState)
            return;

        if (component.CurrentOffset == Vector2.Zero && component.CurrentAngle == Angle.Zero)
            return;

        if (!args.ParentChanged && (args.NewPosition.Position - args.OldPosition.Position).LengthSquared() <= 1e-8f)
            return;

        SetPose(uid, component, Vector2.Zero, Angle.Zero);
    }

    private void OnPosingShutdown(EntityUid uid, PosingComponent component, ComponentShutdown args)
    {
        OnPosingRemoved(uid, component);

        if (!component.Shifting)
            return;

        component.Shifting = false;

        if (!TerminatingOrDeleted(uid))
            _actionBlocker.UpdateCanMove(uid);
    }

    protected virtual void OnPosingChanged(EntityUid uid, PosingComponent component)
    {
    }

    protected virtual void OnPosingRemoved(EntityUid uid, PosingComponent component)
    {
    }

    private void SetShifting(EntityUid? uid, bool value)
    {
        if (uid is not { } id || !TryComp<PosingComponent>(id, out var component) || component.Shifting == value)
            return;

        if (value && !CanPose(id))
            return;

        if (!value)
        {
            component.HeldPosingButtons = MoveButtons.None;
            component.TiltLeftHeld = false;
            component.TiltRightHeld = false;
        }

        component.Shifting = value;
        Dirty(id, component);
        _actionBlocker.UpdateCanMove(id);
        OnPosingChanged(id, component);
    }

    private void SetOffsetHeld(EntityUid? uid, MoveButtons button, bool pressed)
    {
        if (uid is not { } id || !TryComp<PosingComponent>(id, out var component))
            return;

        if (!pressed)
        {
            component.HeldPosingButtons &= ~button;
            return;
        }

        if (!component.Shifting || !CanPose(id))
            return;

        component.HeldPosingButtons |= button;
        ApplyOffsetStep(id, component, button);
    }

    private void SetTiltHeld(EntityUid? uid, bool left, bool pressed)
    {
        if (uid is not { } id || !TryComp<PosingComponent>(id, out var component))
            return;

        if (!pressed)
        {
            if (left)
                component.TiltLeftHeld = false;
            else
                component.TiltRightHeld = false;
            return;
        }

        if (!component.Shifting || !CanPose(id))
            return;

        if (left)
            component.TiltLeftHeld = true;
        else
            component.TiltRightHeld = true;

        var target = Angle.FromDegrees(Math.Clamp(component.CurrentAngle.Degrees + (left ? AngleStep : -AngleStep),
            -component.AngleLimits,
            component.AngleLimits));

        SetPose(id, component, component.CurrentOffset, target);
    }

    private void ApplyOffsetStep(EntityUid uid, PosingComponent component, MoveButtons button)
    {
        var delta = Vector2.Zero;

        if ((button & MoveButtons.Up) != 0)
            delta.Y += PixelStep;
        if ((button & MoveButtons.Down) != 0)
            delta.Y -= PixelStep;
        if ((button & MoveButtons.Right) != 0)
            delta.X += PixelStep;
        if ((button & MoveButtons.Left) != 0)
            delta.X -= PixelStep;

        if (delta == Vector2.Zero)
            return;

        var target = Vector2.Clamp(component.CurrentOffset + delta,
            -component.OffsetLimits,
            component.OffsetLimits);

        SetPose(uid, component, target, component.CurrentAngle);
    }

    private void SetPose(EntityUid uid, PosingComponent component, Vector2 offset, Angle angle)
    {
        if (component.CurrentOffset == offset && component.CurrentAngle == angle)
            return;

        component.CurrentOffset = offset;
        component.CurrentAngle = angle;
        Dirty(uid, component);
        OnPosingChanged(uid, component);
    }

    private void ResetPosing(EntityUid uid, PosingComponent component)
    {
        var wasShifting = component.Shifting;
        var changed = wasShifting ||
                      component.CurrentOffset != Vector2.Zero ||
                      component.CurrentAngle != Angle.Zero;

        component.Shifting = false;
        component.HeldPosingButtons = MoveButtons.None;
        component.TiltLeftHeld = false;
        component.TiltRightHeld = false;
        component.CurrentOffset = Vector2.Zero;
        component.CurrentAngle = Angle.Zero;

        if (!changed)
            return;

        if (wasShifting)
            _actionBlocker.UpdateCanMove(uid);

        Dirty(uid, component);
        OnPosingChanged(uid, component);
    }

    private bool CanPose(EntityUid uid)
    {
        if (!_actionBlocker.CanConsciouslyPerformAction(uid))
            return false;

        if (TryComp<StaminaComponent>(uid, out var stamina) && stamina.Critical)
            return false;

        return !HasComp<StunnedComponent>(uid);
    }
}
