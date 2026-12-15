using Content.Shared.Damage;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.ADT.Heretic.Components;

[Serializable, NetSerializable]
public enum SandHourglassVisuals : byte
{
    Counted,
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class SandHourglassComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntityUid? Heretic;

    [DataField, AutoNetworkedField]
    public EntityUid? RecordedTarget;

    [DataField, AutoNetworkedField]
    public bool Delayed;

    [DataField]
    public bool CountedDown;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan ResolveTime;

    [DataField]
    public TimeSpan Fuse = TimeSpan.FromSeconds(1.5);

    [DataField]
    public TimeSpan DelayTime = TimeSpan.FromSeconds(1.5);

    [DataField]
    public TimeSpan CountdownLead = TimeSpan.FromSeconds(0.5);

    [DataField]
    public DamageSpecifier ImpactDamage = new();

    [DataField]
    public float ImpactStaminaDamage = 20f;

    [DataField]
    public float ImpactRange = 0.5f;

    [DataField, AutoNetworkedField]
    public float RecallRange = 9f;

    [DataField]
    public EntProtoId ImpactEffect = "EffectSandImpact";

    [DataField]
    public SoundSpecifier ImpactSound = new SoundPathSpecifier("/Audio/ADT/Heretic/sand_impact.ogg");

    [DataField]
    public SoundSpecifier CountdownSound = new SoundCollectionSpecifier("SandCountdown");
}
