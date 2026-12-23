using Content.Shared.Inventory;
using Content.Shared.Nutrition.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.ADT.Training;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
[Access(typeof(StrengthSystem))]
public sealed partial class StrengthComponent : Component
{
    [DataField]
    public ProtoId<StrengthLevelPrototype> BaseLevel = "ADTStrengthNormal";

    [DataField]
    public ProtoId<StrengthLevelPrototype>? FemaleBaseLevel;

    [DataField]
    public ProtoId<StrengthLevelPrototype> MaxLevel = "ADTStrengthIdeal";

    [DataField]
    public bool CanTrain = true;

    [DataField]
    public ProtoId<StrengthLevelPrototype> CloneLevel = "ADTStrengthWeak";

    [DataField]
    public ProtoId<StrengthLevelPrototype> StarvationMinLevel = "ADTStrengthWeak";

    [DataField]
    public TimeSpan StarvationLevelLossTime = TimeSpan.FromMinutes(5);

    [DataField]
    public SatiationValue StarvationThreshold = "Starving";

    [DataField]
    public SlotFlags ExamineBlockingSlots = SlotFlags.INNERCLOTHING | SlotFlags.OUTERCLOTHING;

    [DataField]
    public LocId LevelUpPopup = "strength-level-up";

    [DataField]
    public LocId LevelDownPopup = "strength-level-down";

    [DataField]
    public LocId TooTiredPopup = "strength-too-tired";

    [DataField]
    public LocId TooHungryPopup = "strength-too-hungry";

    [DataField, AutoNetworkedField]
    public ProtoId<StrengthLevelPrototype> Level = "ADTStrengthNormal";

    [DataField, AutoNetworkedField]
    public float Points;

    [DataField, AutoNetworkedField]
    public List<ProtoId<StrengthModifierPrototype>> Modifiers = new();

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? NextStarvationLoss;
}
