using Content.Shared.DoAfter;
using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.ADT.Heretic.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SandStasisComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntityUid? Heretic;

    [DataField]
    public TimeSpan ShakeTime = TimeSpan.FromSeconds(2);
}

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class SandStasisPendingComponent : Component
{
    [DataField]
    public EntityUid Heretic;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan ApplyAt;

    [DataField]
    public MapCoordinates Origin;

    [DataField]
    public float Range;

    [DataField]
    public TimeSpan Duration;

    [DataField]
    public EntProtoId Status;

    [DataField]
    public EntProtoId SealEffect;
}

[Serializable, NetSerializable]
public sealed partial class SandShakeStasisDoAfterEvent : SimpleDoAfterEvent;
