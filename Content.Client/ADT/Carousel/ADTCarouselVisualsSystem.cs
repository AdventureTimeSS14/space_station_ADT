using System.Numerics;
using Content.Client.ADT.PixelSnap;
using Content.Shared.ADT.Carousel;
using Content.Shared.Buckle.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;

namespace Content.Client.ADT.Carousel;

public sealed partial class ADTCarouselVisualsSystem : EntitySystem
{
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private TransformSystem _transform = default!;

    private Dictionary<EntityUid, RiderVisualState> _riders = new();
    private Dictionary<EntityUid, RiderVisualState> _nextRiders = new();

    public override void Initialize()
    {
        base.Initialize();

        UpdatesAfter.Add(typeof(TransformSystem));
        UpdatesAfter.Add(typeof(ADTScaledSpritePixelSnapSystem));
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var eyeRotation = _eye.CurrentEye.Rotation;
        var query = EntityQueryEnumerator<ADTCarouselSeatComponent, StrapComponent, SpriteComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var seat, out var strap, out var sprite, out var xform))
        {
            if (!xform.ParentUid.IsValid())
                continue;

            var turn = xform.LocalRotation.Theta + Transform(xform.ParentUid).LocalRotation.Theta;
            var bob = new Vector2(0f, seat.BobHeight * (float) Math.Sin(turn * seat.BobsPerTurn));

            var offset = seat.SpriteOffset + bob;
            if (sprite.Offset != offset)
                _sprite.SetOffset((uid, sprite), offset);

            var screenRotation = _transform.GetWorldRotation(xform) + eyeRotation;
            var riders = strap.BuckledEntities;
            foreach (var rider in riders)
            {
                UpdateRider(rider, seat.RiderOffset + bob, sprite.DirectionOverride, screenRotation);
            }
        }

        RestoreRiders();
        (_riders, _nextRiders) = (_nextRiders, _riders);
    }

    private void UpdateRider(EntityUid rider, Vector2 offset, Direction facing, Angle screenRotation)
    {
        if (!TryComp<SpriteComponent>(rider, out var sprite))
            return;

        if (!sprite.NoRotation)
            offset = (-screenRotation).RotateVec(offset);

        var hadState = _riders.Remove(rider, out var state);
        var original = hadState && sprite.Offset == state.Applied
            ? state.Original
            : sprite.Offset;

        var applied = original + offset;
        if (sprite.Offset != applied)
            _sprite.SetOffset((rider, sprite), applied);

        var hadOverride = hadState ? state.HadOverride : sprite.EnableDirectionOverride;
        if (!hadOverride)
        {
            sprite.DirectionOverride = facing;
            sprite.EnableDirectionOverride = true;
        }

        _nextRiders[rider] = new RiderVisualState(original, applied, hadOverride);
    }

    private void RestoreRiders()
    {
        foreach (var (rider, state) in _riders)
        {
            if (!TryComp<SpriteComponent>(rider, out var sprite))
                continue;

            if (sprite.Offset == state.Applied)
                _sprite.SetOffset((rider, sprite), state.Original);

            if (!state.HadOverride)
                sprite.EnableDirectionOverride = false;
        }

        _riders.Clear();
    }

    private readonly record struct RiderVisualState(Vector2 Original, Vector2 Applied, bool HadOverride);
}
