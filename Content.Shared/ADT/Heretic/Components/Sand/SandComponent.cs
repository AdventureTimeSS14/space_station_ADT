using Content.Shared.Alert;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.ADT.Heretic.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class SandComponent : Component
{
    [DataField, AutoNetworkedField]
    public int Sand = 2;

    [DataField, AutoNetworkedField]
    public int MaxSand = 4;

    [DataField, AutoNetworkedField]
    public int SustainLevel;

    [DataField, AutoNetworkedField]
    public bool AscensionActive;

    [DataField]
    public int BaseMaxSand = 4;

    [DataField]
    public int AscendedMaxSand = 8;

    [DataField]
    public int MaxSustainLevel = 3;

    [DataField]
    public TimeSpan BaseHarvestInterval = TimeSpan.FromSeconds(6);

    [DataField]
    public TimeSpan HarvestIntervalPerSustain = TimeSpan.FromSeconds(1);

    [DataField]
    public TimeSpan HarvestInterval = TimeSpan.FromSeconds(6);

    [DataField]
    public int GraspHarvestAmount = 2;

    [DataField]
    public TimeSpan BaseRecoveryInterval = TimeSpan.FromSeconds(8);

    [DataField]
    public TimeSpan AscendedRecoveryInterval = TimeSpan.FromSeconds(4);

    [DataField]
    public TimeSpan RecoveryInterval = TimeSpan.FromSeconds(8);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextHarvest;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextGraspHarvest;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextRecovery;

    [DataField]
    public float HitRange = 7f;

    [DataField]
    public TimeSpan ClockHitInterval = TimeSpan.FromSeconds(0.8);

    [DataField]
    public Dictionary<EntityUid, TimeSpan> ClockHits = new();

    [DataField]
    public int HourglassLimit = 13;

    [DataField]
    public int AnchorLimit = 3;

    [DataField]
    public List<EntityUid> Hourglasses = new();

    [DataField]
    public List<EntityUid> Anchors = new();

    [DataField]
    public EntProtoId HourglassPrototype = "SandHourglass";

    [DataField]
    public EntProtoId AnchorPrototype = "SandAnchor";

    [DataField]
    public EntProtoId TempAnchorPrototype = "SandTempAnchor";

    [DataField]
    public EntProtoId MirePrototype = "SandMire";

    [DataField]
    public float MireHold = 1.5f;

    [DataField]
    public float MireLifetime = 4.5f;

    [DataField]
    public EntProtoId DroughtStatus = "StatusEffectSandDrought";

    [DataField]
    public TimeSpan BladeDroughtTime = TimeSpan.FromSeconds(8);

    [DataField]
    public TimeSpan GraspDroughtTime = TimeSpan.FromSeconds(8);

    [DataField]
    public float MarkStaminaDamage = 20f;

    [DataField]
    public int MarkSandGain = 1;

    [DataField]
    public EntProtoId RecallStatus = "StatusEffectSandRecall";

    [DataField]
    public TimeSpan RecallDuration = TimeSpan.FromSeconds(30);

    [DataField]
    public ProtoId<AlertPrototype> ResourceAlert = "SandResource";
}
