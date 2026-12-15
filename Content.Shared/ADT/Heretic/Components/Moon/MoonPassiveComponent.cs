using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.ADT.Heretic.Components.Moon;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class MoonPassiveComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool AmuletEquipped;

    [DataField]
    public ProtoId<DamageTypePrototype> HealType = "Cellular";

    [DataField]
    public float HealPerStage = 0.5f;

    [DataField]
    public float MinHeal = 0.5f;

    [DataField]
    public float NoAmuletMultiplier = 0.5f;

    [DataField]
    public float AscendedHeal = 5f;

    [DataField]
    public TimeSpan HealInterval = TimeSpan.FromSeconds(1);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextHeal;

    [DataField]
    public int SleepImmunityStage = 4;

    [DataField]
    public List<EntProtoId> BlockedStatuses = new();

    [DataField]
    public List<string> BlockedOldStatuses = new();

    [DataField]
    public List<EntProtoId> RechargedActions = new();

    [DataField]
    public float RechargeFraction = 0.25f;

    [DataField]
    public int HallucinationCount = 2;

    [DataField]
    public float HallucinationDuration = 15f;

    [DataField]
    public float BladeSanityDamage = 10f;

    [DataField]
    public float BladeSaneThreshold = 100f;

    [DataField]
    public DamageSpecifier BladeDamage = new();

    [DataField]
    public DamageSpecifier BladeWeakenedDamage = new();

    [DataField]
    public TimeSpan BladeJitterTime = TimeSpan.FromSeconds(10);

    [DataField]
    public EntProtoId GraspHideStatus = "MoonGraspHideStatusEffect";

    [DataField]
    public TimeSpan GraspHideTime = TimeSpan.FromSeconds(15);

    [DataField]
    public float GraspSanityDamage = 30f;

    [DataField]
    public int GraspMarkStage = 3;

    [DataField]
    public EntProtoId MarkStatus = "MoonMarkStatusEffect";

    [DataField]
    public EntProtoId ConfusedStatus = "MoonConfusedStatusEffect";

    [DataField]
    public TimeSpan GraspStatusTime = TimeSpan.FromSeconds(30);

    [DataField]
    public TimeSpan MarkJitterTime = TimeSpan.FromSeconds(30);

    [DataField]
    public EntProtoId MarkSlurStatus = "StatusEffectSlurred";

    [DataField]
    public TimeSpan MarkSlurTime = TimeSpan.FromSeconds(10);

    [DataField]
    public DamageSpecifier MarkDamage = new();
}
