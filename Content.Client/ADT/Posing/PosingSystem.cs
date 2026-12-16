using System.Numerics;
using Content.Client.ADT.PixelSnap;
using Content.Client.ADT.Segmented;
using Content.Client.ADT.Vehicle;
using Content.Client.Orbit;
using Content.Shared.ADT.Posing;
using Content.Shared.Input;
using Content.Shared.Movement.Systems;
using Robust.Client.GameObjects;
using Robust.Client.Input;
using Robust.Client.Player;
using Robust.Shared.GameObjects;
using Robust.Shared.Input;
using Robust.Shared.Map;
using Robust.Shared.Player;

namespace Content.Client.ADT.Posing;

public sealed partial class PosingSystem : SharedPosingSystem
{
    [Dependency] private IInputManager _input = default!;
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private InputSystem _inputSystem = default!;

    private const string PosingContext = "posing";
    private const string FallbackContext = "human";

    private readonly Dictionary<EntityUid, PoseVisual> _desiredPoses = new();
    private readonly Dictionary<EntityUid, PoseVisual> _appliedPoses = new();

    private string? _previousContext;
    private bool _contextDirty;
    private bool _desiredContextShifting;

    private EntityUid _repeatEntity = EntityUid.Invalid;
    private MoveButtons _repeatButtons = MoveButtons.None;
    private float _offsetRepeatTimer;
    private int _tiltDirection;
    private float _tiltRepeatTimer;

    public override void Initialize()
    {
        base.Initialize();

        UpdatesBefore.Add(typeof(AppearanceSystem));
        UpdatesBefore.Add(typeof(AnimationPlayerSystem));
        UpdatesBefore.Add(typeof(OrbitVisualsSystem));
        UpdatesBefore.Add(typeof(ADTScaledSpritePixelSnapSystem));
        UpdatesBefore.Add(typeof(ADTVehicleSystem));
        UpdatesBefore.Add(typeof(ADTSegmentVisualSystem));

        var posing = _input.Contexts.New(PosingContext, "common");
        posing.AddFunction(ContentKeyFunctions.PosingShift);
        foreach (var (_, function) in OffsetBindings)
        {
            posing.AddFunction(function);
        }
        posing.AddFunction(ContentKeyFunctions.PosingTiltLeft);
        posing.AddFunction(ContentKeyFunctions.PosingTiltRight);

        SubscribeLocalEvent<PosingComponent, AfterAutoHandleStateEvent>(OnAfterHandleState);
        SubscribeLocalEvent<LocalPlayerAttachedEvent>(OnLocalPlayerAttached);
        SubscribeLocalEvent<LocalPlayerDetachedEvent>(OnLocalPlayerDetached);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _input.Contexts.Remove(PosingContext);
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (_contextDirty)
        {
            _contextDirty = false;
            ApplyContext(_desiredContextShifting);
        }

        StripAppliedPoses();
        UpdateRepeat(frameTime);
    }

    private void UpdateRepeat(float frameTime)
    {
        if (_repeatEntity == EntityUid.Invalid || Timing.ApplyingState)
            return;

        if (_playerManager.LocalEntity != _repeatEntity ||
            !TryComp<PosingComponent>(_repeatEntity, out var posing) ||
            !posing.Shifting)
        {
            ResetRepeat();
            return;
        }

        var buttons = SharedMoverController.GetNormalizedMovement(posing.HeldPosingButtons) &
                      MoveButtons.AnyDirection;

        if (buttons != _repeatButtons)
        {
            _repeatButtons = buttons;
            _offsetRepeatTimer = 0f;
        }
        else if (buttons != MoveButtons.None)
        {
            _offsetRepeatTimer += frameTime;
            if (_offsetRepeatTimer >= RepeatInterval)
            {
                _offsetRepeatTimer = 0f;

                foreach (var (button, function) in OffsetBindings)
                {
                    if ((buttons & button) != 0)
                        SendRepeatCommand(function);
                }
            }
        }
        else
        {
            _offsetRepeatTimer = 0f;
        }

        var tiltDirection = posing.TiltLeftHeld == posing.TiltRightHeld
            ? 0
            : posing.TiltLeftHeld ? 1 : -1;

        if (tiltDirection != _tiltDirection)
        {
            _tiltDirection = tiltDirection;
            _tiltRepeatTimer = 0f;
        }
        else if (tiltDirection != 0)
        {
            _tiltRepeatTimer += frameTime;
            if (_tiltRepeatTimer >= RepeatInterval)
            {
                _tiltRepeatTimer = 0f;

                SendRepeatCommand(tiltDirection > 0
                    ? ContentKeyFunctions.PosingTiltLeft
                    : ContentKeyFunctions.PosingTiltRight);
            }
        }
        else
        {
            _tiltRepeatTimer = 0f;
        }
    }

    private void ResetRepeat()
    {
        _repeatEntity = EntityUid.Invalid;
        _repeatButtons = MoveButtons.None;
        _offsetRepeatTimer = 0f;
        _tiltDirection = 0;
        _tiltRepeatTimer = 0f;
    }

    private void SetRepeatEntity(EntityUid uid)
    {
        if (_repeatEntity == uid)
            return;

        ResetRepeat();
        _repeatEntity = uid;
    }

    private void SendRepeatCommand(BoundKeyFunction function)
    {
        if (_playerManager.LocalSession is not { } session)
            return;

        var message = new ClientFullInputCmdMessage(
            Timing.CurTick,
            Timing.TickFraction,
            _input.NetworkBindMap.KeyFunctionID(function))
        {
            State = BoundKeyState.Down,
            Coordinates = EntityCoordinates.Invalid,
            ScreenCoordinates = default,
            Uid = EntityUid.Invalid,
        };

        _inputSystem.HandleInputCommand(session, function, message, replay: true);
    }

    private void OnAfterHandleState(EntityUid uid, PosingComponent component, ref AfterAutoHandleStateEvent args)
    {
        HandlePoseUpdated(uid, component);
    }

    protected override void OnPosingChanged(EntityUid uid, PosingComponent component)
    {
        HandlePoseUpdated(uid, component);
    }

    private void HandlePoseUpdated(EntityUid uid, PosingComponent component)
    {
        if (uid == _playerManager.LocalEntity)
        {
            UpdateContext(component.Shifting);
            SetRepeatEntity(component.Shifting ? uid : EntityUid.Invalid);
        }

        var pose = new PoseVisual(
            component.DefaultOffset + component.CurrentOffset,
            Angle.FromDegrees(component.DefaultAngle) + component.CurrentAngle);

        if (pose.Offset != Vector2.Zero || pose.Angle != Angle.Zero)
            _desiredPoses[uid] = pose;
        else
            _desiredPoses.Remove(uid);
    }

    protected override void OnPosingRemoved(EntityUid uid, PosingComponent component)
    {
        _desiredPoses.Remove(uid);

        if (uid == _playerManager.LocalEntity)
        {
            UpdateContext(false);
            SetRepeatEntity(EntityUid.Invalid);
        }

        if (_appliedPoses.Remove(uid, out var applied) &&
            !TerminatingOrDeleted(uid) &&
            TryComp<SpriteComponent>(uid, out var sprite))
        {
            if (applied.Offset != Vector2.Zero)
                _sprite.SetOffset((uid, sprite), sprite.Offset - applied.Offset);

            if (applied.Angle != Angle.Zero)
                _sprite.SetRotation((uid, sprite), sprite.Rotation - applied.Angle);
        }
    }

    private void OnLocalPlayerAttached(LocalPlayerAttachedEvent args)
    {
        var shifting = TryComp<PosingComponent>(args.Entity, out var posing) && posing.Shifting;
        UpdateContext(shifting);
        SetRepeatEntity(shifting ? args.Entity : EntityUid.Invalid);
    }

    private void OnLocalPlayerDetached(LocalPlayerDetachedEvent args)
    {
        UpdateContext(false);
        SetRepeatEntity(EntityUid.Invalid);
    }

    private void UpdateContext(bool shifting)
    {
        if (Timing.InSimulation)
        {
            _desiredContextShifting = shifting;
            _contextDirty = true;
            return;
        }

        ApplyContext(shifting);
    }

    private void ApplyContext(bool shifting)
    {
        if (shifting)
        {
            if (_input.Contexts.ActiveContext.Name == PosingContext)
                return;

            _previousContext = _input.Contexts.ActiveContext.Name;
            _input.Contexts.SetActiveContext(PosingContext);
            return;
        }

        if (_input.Contexts.ActiveContext.Name != PosingContext)
            return;

        var previous = _previousContext ?? FallbackContext;
        _previousContext = null;

        if (!_input.Contexts.TryGetContext(previous, out _))
            previous = FallbackContext;

        _input.Contexts.SetActiveContext(previous);
    }

    internal void StripAppliedPoses()
    {
        if (_appliedPoses.Count == 0)
            return;

        foreach (var (uid, applied) in _appliedPoses)
        {
            if (TerminatingOrDeleted(uid) || !TryComp<SpriteComponent>(uid, out var sprite))
                continue;

            if (applied.Offset != Vector2.Zero)
                _sprite.SetOffset((uid, sprite), sprite.Offset - applied.Offset);

            if (applied.Angle != Angle.Zero)
                _sprite.SetRotation((uid, sprite), sprite.Rotation - applied.Angle);
        }

        _appliedPoses.Clear();
    }

    internal void ApplyPoses()
    {
        if (_desiredPoses.Count == 0)
            return;

        foreach (var (uid, pose) in _desiredPoses)
        {
            if (TerminatingOrDeleted(uid) || !TryComp<SpriteComponent>(uid, out var sprite))
                continue;

            if (pose.Offset != Vector2.Zero)
                _sprite.SetOffset((uid, sprite), sprite.Offset + pose.Offset);

            if (pose.Angle != Angle.Zero)
                _sprite.SetRotation((uid, sprite), sprite.Rotation + pose.Angle);

            _appliedPoses[uid] = pose;
        }
    }

    internal Vector2 GetPoseOffset(EntityUid uid)
    {
        return _desiredPoses.TryGetValue(uid, out var pose) ? pose.Offset : Vector2.Zero;
    }

    internal Vector2 GetBaseOffset(EntityUid uid, SpriteComponent sprite)
    {
        return _appliedPoses.TryGetValue(uid, out var applied)
            ? sprite.Offset - applied.Offset
            : sprite.Offset;
    }

    internal void SetBaseOffset(EntityUid uid, SpriteComponent sprite, Vector2 offset)
    {
        var applied = _appliedPoses.TryGetValue(uid, out var pose) ? pose.Offset : Vector2.Zero;
        _sprite.SetOffset((uid, sprite), offset + applied);
    }

    internal Angle GetBaseRotation(EntityUid uid, SpriteComponent sprite)
    {
        return _appliedPoses.TryGetValue(uid, out var applied)
            ? sprite.Rotation - applied.Angle
            : sprite.Rotation;
    }

    internal void SetBaseRotation(EntityUid uid, SpriteComponent sprite, Angle rotation)
    {
        var applied = _appliedPoses.TryGetValue(uid, out var pose) ? pose.Angle : Angle.Zero;
        _sprite.SetRotation((uid, sprite), rotation + applied);
    }

    private readonly record struct PoseVisual(Vector2 Offset, Angle Angle);
}
