using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared.Shuttles.Events;

[Serializable, NetSerializable]
public sealed partial class ShuttleHijackDoAfterEvent : DoAfterEvent
{
    [DataField]
    public int Stage;

    [DataField]
    public NetEntity Shuttle;

    public override DoAfterEvent Clone() => (ShuttleHijackDoAfterEvent) MemberwiseClone();
}
