using Robust.Shared.Map;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Heretic;

[Serializable, NetSerializable]
public sealed class LivingHeartArrowEvent : EntityEventArgs
{
    public MapCoordinates Target;
    public TimeSpan Duration;

    public LivingHeartArrowEvent(MapCoordinates target, TimeSpan duration)
    {
        Target = target;
        Duration = duration;
    }
}