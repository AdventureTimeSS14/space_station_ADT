using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Audio;

[Serializable, NetSerializable]
public sealed partial class StopGlobalSoundsEvent : EntityEventArgs
{
    public float Duration;

    public StopGlobalSoundsEvent(float duration)
    {
        Duration = duration;
    }
}
