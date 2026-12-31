using System.Numerics;
using Content.Shared.ADT.Rift;
using Robust.Client.Animations;
using Robust.Client.GameObjects;
using Robust.Shared.Animations;

namespace Content.Client.ADT.Rift;

public sealed class ADTRiftVisualsSystem : EntitySystem
{
    [Dependency] private AnimationPlayerSystem _animationPlayer = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    private const string AnimationKey = "adt-rift";

    private static readonly Vector2 ClosedScale = new(0.02f);

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTRiftComponent, ComponentStartup>(OnStartup);
    }

    private void OnStartup(Entity<ADTRiftComponent> ent, ref ComponentStartup args)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        var hold = Math.Max(0f, ent.Comp.Lifetime - ent.Comp.GrowTime - ent.Comp.ShrinkTime);

        _sprite.SetScale((ent, sprite), ClosedScale);
        _animationPlayer.Play(ent, new Animation
        {
            Length = TimeSpan.FromSeconds(ent.Comp.GrowTime + hold + ent.Comp.ShrinkTime),
            AnimationTracks =
            {
                new AnimationTrackComponentProperty
                {
                    ComponentType = typeof(SpriteComponent),
                    Property = nameof(SpriteComponent.Scale),
                    InterpolationMode = AnimationInterpolationMode.Linear,
                    KeyFrames =
                    {
                        new AnimationTrackProperty.KeyFrame(ClosedScale, 0f),
                        new AnimationTrackProperty.KeyFrame(Vector2.One, ent.Comp.GrowTime),
                        new AnimationTrackProperty.KeyFrame(Vector2.One, hold),
                        new AnimationTrackProperty.KeyFrame(ClosedScale, ent.Comp.ShrinkTime),
                    },
                },
            },
        }, AnimationKey);
    }
}
