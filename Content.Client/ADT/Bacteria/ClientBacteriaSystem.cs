using Content.Client.DamageState;
using Content.Shared.ADT.Bacteria;
using Robust.Client.Animations;
using Robust.Client.GameObjects;
using Robust.Shared.Timing;

namespace Content.Client.ADT.Bacteria;

public sealed class ClientBacteriaSystem : SharedBacteriaSystem
{
    [Dependency] private readonly AnimationPlayerSystem _animation = default!;
    [Dependency] private readonly SpriteSystem _sprite = default!;
    [Dependency] private readonly IGameTiming _timing = default!;

    private const string AnimationKey = "bacteria-transform";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BacteriaComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<BacteriaComponent, AfterAutoHandleStateEvent>(OnAfterAutoHandleState);
        SubscribeLocalEvent<BacteriaComponent, AnimationCompletedEvent>(OnAnimationCompleted);
    }

    private void OnStartup(Entity<BacteriaComponent> ent, ref ComponentStartup args)
    {
        ent.Comp.LastTransformed = ent.Comp.Transformed;
        UpdateSpriteState(ent);
    }

    private void OnAfterAutoHandleState(Entity<BacteriaComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (ent.Comp.LastTransformed != ent.Comp.Transformed)
        {
            ent.Comp.LastTransformed = ent.Comp.Transformed;
            PlayTransformAnimation(ent);
            return;
        }

        if (!_animation.HasRunningAnimation(ent.Owner, AnimationKey))
            UpdateSpriteState(ent);
    }

    private void OnAnimationCompleted(Entity<BacteriaComponent> ent, ref AnimationCompletedEvent args)
    {
        if (args.Key != AnimationKey)
            return;

        UpdateSpriteState(ent);
    }

    protected override void OnTransformToggled(Entity<BacteriaComponent> ent)
    {
        base.OnTransformToggled(ent);

        if (!_timing.IsFirstTimePredicted)
            return;

        ent.Comp.LastTransformed = ent.Comp.Transformed;
        PlayTransformAnimation(ent);
    }

    protected override void OnMovementUpdated(Entity<BacteriaComponent> ent)
    {
        base.OnMovementUpdated(ent);

        if (!_animation.HasRunningAnimation(ent.Owner, AnimationKey))
            UpdateSpriteState(ent);
    }

    private void PlayTransformAnimation(Entity<BacteriaComponent> ent)
    {
        if (!TryComp<SpriteComponent>(ent.Owner, out var sprite))
            return;

        if (!_sprite.LayerMapTryGet((ent.Owner, sprite), DamageStateVisualLayers.Base, out _, false))
            return;

        EnsureComp<AnimationPlayerComponent>(ent.Owner);

        if (_animation.HasRunningAnimation(ent.Owner, AnimationKey))
            _animation.Stop(ent.Owner, AnimationKey);

        var step = ent.Comp.TransformAnimationDuration / 3f;
        var track = new AnimationTrackSpriteFlick
        {
            LayerKey = DamageStateVisualLayers.Base
        };

        if (ent.Comp.Transformed)
        {
            track.KeyFrames.Add(new AnimationTrackSpriteFlick.KeyFrame(ent.Comp.AssistantState, 0f));
            track.KeyFrames.Add(new AnimationTrackSpriteFlick.KeyFrame(ent.Comp.TransformStage1State, step));
            track.KeyFrames.Add(new AnimationTrackSpriteFlick.KeyFrame(ent.Comp.TransformStage2State, step));
            track.KeyFrames.Add(new AnimationTrackSpriteFlick.KeyFrame(ent.Comp.MonsterIdleState, step));
        }
        else
        {
            track.KeyFrames.Add(new AnimationTrackSpriteFlick.KeyFrame(ent.Comp.MonsterIdleState, 0f));
            track.KeyFrames.Add(new AnimationTrackSpriteFlick.KeyFrame(ent.Comp.TransformStage2State, step));
            track.KeyFrames.Add(new AnimationTrackSpriteFlick.KeyFrame(ent.Comp.TransformStage1State, step));
            track.KeyFrames.Add(new AnimationTrackSpriteFlick.KeyFrame(ent.Comp.AssistantState, step));
        }

        var animation = new Animation
        {
            Length = TimeSpan.FromSeconds(ent.Comp.TransformAnimationDuration),
            AnimationTracks = { track }
        };

        _animation.Play(ent.Owner, animation, AnimationKey);
    }

    private void UpdateSpriteState(Entity<BacteriaComponent> ent)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        if (!_sprite.LayerMapTryGet((ent.Owner, sprite), DamageStateVisualLayers.Base, out var layer, false))
            return;

        var state = !ent.Comp.Transformed
            ? ent.Comp.AssistantState
            : (ent.Comp.IsMoving ? ent.Comp.MonsterWalkState : ent.Comp.MonsterIdleState);

        _sprite.LayerSetRsiState((ent.Owner, sprite), layer, state);
        _sprite.LayerSetAutoAnimated((ent.Owner, sprite), layer, true);
    }
}
