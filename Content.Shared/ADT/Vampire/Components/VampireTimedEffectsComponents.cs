using Content.Shared.ADT.Vampire.Prototypes;
using Content.Shared.ADT.Damage;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.FixedPoint;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.ADT.Vampire.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class VampireBloodSwellComponent : Component
{
    [ViewVariables]
    public EntityUid? EffectUid;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan EndTime;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextStunReduction;

    [DataField]
    public TimeSpan StunReductionInterval = TimeSpan.FromSeconds(1);

    [DataField]
    public TimeSpan StunReduction = TimeSpan.FromSeconds(3);

    [DataField, AutoNetworkedField]
    public bool Advanced;

    [DataField]
    public bool HadMelee;

    [DataField]
    public bool OldAutoAttack;

    [DataField]
    public float OldAttackRate;

    [DataField]
    public ProtoId<DamageTypePrototype> BonusDamageType = "Blunt";

    [DataField]
    public FixedPoint2 OldBonusDamage;

    [DataField]
    public bool HadBonusDamage;

    [DataField]
    public bool HadStaminaResistance;

    [DataField]
    public float OldStaminaCoefficient = 1f;

    [DataField]
    public bool OldStaminaWorn;

    [DataField]
    public float StaminaCoefficient = 0.5f;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class VampireBloodRushComponent : Component
{
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan EndTime;

    [DataField, AutoNetworkedField]
    public float SpeedModifier = 2f;
}

[RegisterComponent]
public sealed partial class VampireExtinguishWaveComponent : Component
{
    [ViewVariables]
    public List<(EntityUid Light, TimeSpan Time)> Pending = new();

    [DataField]
    public DamageSpecifier Damage = new();

    [DataField]
    public EntProtoId? SnuffEffect;

    [DataField]
    public SoundSpecifier? SnuffSound;

    [DataField]
    public int SoundLimit = 6;
}

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class VampireShadowCloneComponent : Component
{
    [DataField]
    public EntityUid? Source;

    [DataField]
    public EntityUid? Target;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan EndTime;

    [DataField]
    public float MaxRange = 10f;

    [DataField]
    public EntProtoId? VanishEffect;

    [DataField]
    public bool Vanished;
}

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class VampireMarkedPreyComponent : Component
{
    [ViewVariables]
    public EntityUid? EffectUid;

    [DataField]
    public EntityUid? Vampire;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan EndTime;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextTick;

    [DataField]
    public float Chance;

    [DataField]
    public DamageSpecifier Damage = new();
}

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class VampireLungeComponent : Component
{
    [DataField]
    public EntityUid Body;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan ImpactTime;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? NextJumpTime;

    [DataField]
    public float Radius;

    [DataField]
    public float StunSeconds;

    [DataField]
    public FixedPoint2 BloodAmount;

    [DataField]
    public bool StealBlood;

    [DataField]
    public int JumpsLeft;

    [DataField]
    public float MaxRange;

    [DataField]
    public float Speed = 20f;

    [DataField]
    public VampireImpact? Impact;

    [DataField]
    public TimeSpan JumpInterval = TimeSpan.FromSeconds(1);

    [DataField]
    public SoundSpecifier? LaunchSound;

    [DataField]
    public EntProtoId? VictimEffect;

    [DataField]
    public ComponentRegistry LaunchComponents = new();

    [DataField]
    public ComponentRegistry Added = new();
}

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class VampireDecoyComponent : Component
{
    [DataField]
    public EntityUid? Clone;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan EndTime;
}

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class VampireChargingComponent : Component
{
    [DataField]
    public VampireImpact? Impact;

    [DataField]
    public ComponentRegistry Added = new();

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan EndTime;
}

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class VampireHealOverTimeComponent : Component
{
    [DataField]
    public EntProtoId? Effect;

    [DataField]
    public EntityUid? Origin;

    [DataField]
    public int Remaining;

    [DataField]
    public TimeSpan Interval = TimeSpan.FromSeconds(3);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextTick;

    [DataField]
    public DamageSpecifier? Heal;

    [DataField]
    public GroupHealSpecifier? HealGroups;

    [DataField]
    public bool ScaleWithDamage;

    [DataField]
    public float Multiplier = 1f;
}

[RegisterComponent, NetworkedComponent]
public sealed partial class VampirePacifiedStatusEffectComponent : Component
{
    [DataField]
    public EntProtoId? Effect;

    [ViewVariables]
    public EntityUid? EffectUid;

    [DataField]
    public bool AddedPacified;
}
