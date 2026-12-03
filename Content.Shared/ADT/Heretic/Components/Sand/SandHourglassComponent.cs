using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Heretic.Components;

[Serializable, NetSerializable]
public enum SandHourglassVisuals : byte
{
    Counted,
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SandHourglassComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntityUid Owner;

    [DataField, AutoNetworkedField]
    public EntityUid? RecordedTarget;

    [DataField, AutoNetworkedField]
    public bool Delayed;

    [DataField, AutoNetworkedField]
    public bool CountedDown;

    [DataField]
    public TimeSpan ResolveTime;

    [DataField]
    public float ImpactDamage = 32f;

    [DataField]
    public float RecallRange = 9f;

    [DataField]
    public EntProtoId MireProto = "SandMire";

    [DataField]
    public EntProtoId ImpactEffect = "EffectSandImpact";
}