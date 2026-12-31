using Content.Client.ADT.PixelSnap;
using Robust.Client.GameObjects;

namespace Content.Client.ADT.Carousel;

public sealed partial class ADTCarouselRiderRestoreSystem : EntitySystem
{
    [Dependency] private ADTCarouselVisualsSystem _visuals = default!;

    public override void Initialize()
    {
        base.Initialize();

        UpdatesBefore.Add(typeof(AnimationPlayerSystem));
        UpdatesBefore.Add(typeof(ADTScaledSpritePixelSnapSystem));
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        _visuals.RestoreRiders();
    }
}
