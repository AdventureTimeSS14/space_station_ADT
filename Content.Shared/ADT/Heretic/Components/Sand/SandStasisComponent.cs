using Content.Shared.DoAfter;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Heretic.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class SandStasisComponent : Component
{
    [DataField]
    public EntityUid Heretic;
}

[Serializable, NetSerializable]
public sealed partial class SandShakeStasisDoAfterEvent : SimpleDoAfterEvent;