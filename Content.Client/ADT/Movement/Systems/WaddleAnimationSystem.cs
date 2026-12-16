using System.Numerics;
using Content.Client.ADT.Posing;
using Content.Client.Gravity;
using Content.Shared.ADT.Movement.Components;
using Content.Shared.ADT.Movement.Systems;
using Content.Shared.Movement.Components;
using Robust.Client.Animations;
using Robust.Client.GameObjects;
using Robust.Shared.Animations;

namespace Content.Client.ADT.Movement.Systems;

public sealed class WaddleAnimationSystem : SharedWaddleAnimationSystem
{
    [Dependency] private AnimationPlayerSystem _animation = default!;
    [Dependency] private GravitySystem _gravity = default!;
    [Dependency] private PosingSystem _posing = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeAllEvent<StartedWaddlingEvent>(OnStartWaddling);
        SubscribeLocalEvent<WaddleAnimationComponent, AnimationCompletedEvent>(OnAnimationCompleted);
        SubscribeLocalEvent<WaddleAnimationComponent, ComponentShutdown>(OnComponentShutdown);
        SubscribeAllEvent<StoppedWaddlingEvent>(OnStopWaddling);
        SubscribeLocalEvent<WaddleAnimationComponent, AfterAutoHandleStateEvent>(OnAfterAutoHandleState);
    }

    private void OnStartWaddling(StartedWaddlingEvent msg, EntitySessionEventArgs args)
    {
        if (TryComp<WaddleAnimationComponent>(GetEntity(msg.Entity), out var comp))
            StartWaddling((GetEntity(msg.Entity), comp));
    }

    private void OnStopWaddling(StoppedWaddlingEvent msg, EntitySessionEventArgs args)
    {
        if (TryComp<WaddleAnimationComponent>(GetEntity(msg.Entity), out var comp))
            StopWaddling((GetEntity(msg.Entity), comp));
    }

    private void OnAfterAutoHandleState(Entity<WaddleAnimationComponent> entity, ref AfterAutoHandleStateEvent args)
    {
        var isAnimating = _animation.HasRunningAnimation(entity.Owner, entity.Comp.KeyName);

        if (entity.Comp.IsCurrentlyWaddling && !isAnimating)
            StartWaddling(entity);
        else if (!entity.Comp.IsCurrentlyWaddling && isAnimating)
            StopWaddling(entity);
    }

    private bool CanWaddle(EntityUid uid)
    {
        if (!TryComp<InputMoverComponent>(uid, out var mover))
            return false;

        if (_gravity.IsWeightless(uid))
            return false;

        return true;
    }

    private void StartWaddling(Entity<WaddleAnimationComponent> entity)
    {
        if (_animation.HasRunningAnimation(entity.Owner, entity.Comp.KeyName))
            return;

        if (!CanWaddle(entity.Owner))
            return;

        if (!TryComp<InputMoverComponent>(entity.Owner, out var mover))
            return;

        PlayWaddleAnimationUsing(
            (entity.Owner, entity.Comp),
            CalculateAnimationLength(entity.Comp, mover),
            CalculateTumbleIntensity(entity.Comp)
        );
    }

    private static float CalculateTumbleIntensity(WaddleAnimationComponent component)
    {
        return component.LastStep ? -component.TumbleIntensity : component.TumbleIntensity;
    }

    private static float CalculateAnimationLength(WaddleAnimationComponent component, InputMoverComponent mover)
    {
        return mover.Sprinting ? component.AnimationLength * component.RunAnimationLengthMultiplier : component.AnimationLength;
    }

    private void OnAnimationCompleted(Entity<WaddleAnimationComponent> entity, ref AnimationCompletedEvent args)
    {
        if (args.Key != entity.Comp.KeyName)
            return;

        if (!entity.Comp.IsCurrentlyWaddling || !CanWaddle(entity.Owner))
        {
            StopWaddling(entity);
            return;
        }

        if (!TryComp<InputMoverComponent>(entity.Owner, out var mover))
            return;

        PlayWaddleAnimationUsing(
            (entity.Owner, entity.Comp),
            CalculateAnimationLength(entity.Comp, mover),
            CalculateTumbleIntensity(entity.Comp)
        );
    }

    private void StopWaddling(Entity<WaddleAnimationComponent> entity)
    {
        if (_animation.HasRunningAnimation(entity.Owner, entity.Comp.KeyName))
            _animation.Stop(entity.Owner, entity.Comp.KeyName);

        entity.Comp.LastStep = false;

        if (TryComp<SpriteComponent>(entity.Owner, out var sprite))
        {
            _sprite.SetOffset((entity.Owner, sprite), Vector2.Zero);
            _posing.SetBaseRotation(entity.Owner, sprite, Angle.Zero);
        }
    }

    private void PlayWaddleAnimationUsing(Entity<WaddleAnimationComponent> entity, float len, float tumbleIntensity)
    {
        var previousTumble = entity.Comp.LastStep ? entity.Comp.TumbleIntensity : -entity.Comp.TumbleIntensity;
        entity.Comp.LastStep = !entity.Comp.LastStep;

        var anim = new Animation()
        {
            Length = TimeSpan.FromSeconds(len),
            AnimationTracks =
            {
                new AnimationTrackComponentProperty()
                {
                    ComponentType = typeof(SpriteComponent),
                    Property = nameof(SpriteComponent.Rotation),
                    InterpolationMode = AnimationInterpolationMode.Linear,
                    KeyFrames =
                    {
                        new AnimationTrackProperty.KeyFrame(Angle.FromDegrees(previousTumble), 0),
                        new AnimationTrackProperty.KeyFrame(Angle.FromDegrees(tumbleIntensity), len),
                    }
                },
                new AnimationTrackComponentProperty()
                {
                    ComponentType = typeof(SpriteComponent),
                    Property = nameof(SpriteComponent.Offset),
                    InterpolationMode = AnimationInterpolationMode.Linear,
                    KeyFrames =
                    {
                        new AnimationTrackProperty.KeyFrame(new Vector2(), 0),
                        new AnimationTrackProperty.KeyFrame(entity.Comp.HopIntensity, len/2),
                        new AnimationTrackProperty.KeyFrame(new Vector2(), len),
                    }
                }
            }
        };

        _animation.Play(entity.Owner, anim, entity.Comp.KeyName);
    }

    private void OnComponentShutdown(Entity<WaddleAnimationComponent> entity, ref ComponentShutdown args)
    {
        StopWaddling(entity);
    }
}
