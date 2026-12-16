using Content.Client.ADT.PixelSnap;
using Content.Client.ADT.Segmented;
using Content.Client.ADT.Vehicle;
using Content.Client.Orbit;
using Robust.Client.GameObjects;

namespace Content.Client.ADT.Posing;

public sealed class PosingVisualSystem : EntitySystem
{
    [Dependency] private PosingSystem _posing = default!;

    public override void Initialize()
    {
        base.Initialize();

        UpdatesAfter.Add(typeof(PosingSystem));
        UpdatesAfter.Add(typeof(AppearanceSystem));
        UpdatesAfter.Add(typeof(AnimationPlayerSystem));
        UpdatesAfter.Add(typeof(OrbitVisualsSystem));
        UpdatesAfter.Add(typeof(ADTScaledSpritePixelSnapSystem));
        UpdatesAfter.Add(typeof(ADTVehicleSystem));
        UpdatesAfter.Add(typeof(ADTSegmentVisualSystem));
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        _posing.ApplyPoses();
    }
}
