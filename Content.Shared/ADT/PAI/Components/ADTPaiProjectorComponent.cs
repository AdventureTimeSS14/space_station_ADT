using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.PAI.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ADTPaiProjectorComponent : Component
{
    [DataField]
    public EntProtoId HologramPrototype = "ADTPaiHologram";

    [DataField]
    public ProtoId<ADTPaiChassisPrototype> Chassis = "ADTPaiRepairbot";

    [DataField]
    public Color Color = Color.FromHex("#6adaff");

    [DataField, AutoNetworkedField]
    public bool Allowed = true;

    [DataField, AutoNetworkedField]
    public int Range = 9;

    [DataField]
    public List<int> Ranges = new()
    {
        3,
        6,
        9,
    };

    [DataField]
    public float Durability = 20f;

    [DataField]
    public float DisruptStamina = 10f;

    [DataField]
    public TimeSpan ToggleCooldown = TimeSpan.FromSeconds(5);

    [DataField]
    public TimeSpan DisruptCooldown = TimeSpan.FromSeconds(10);

    [DataField]
    public TimeSpan RepairCooldown = TimeSpan.FromSeconds(16);

    [DataField]
    public SoundSpecifier ProjectSound = new SoundPathSpecifier("/Audio/Machines/high_tech_confirm.ogg");

    [DataField]
    public EntProtoId ToggleAction = "ADTActionPaiToggleHoloform";

    [DataField]
    public EntProtoId ChassisAction = "ADTActionPaiChooseChassis";

    [DataField]
    public EntProtoId RestAction = "ADTActionPaiToggleRest";

    [DataField]
    public EntityUid? ToggleActionEntity;

    [DataField]
    public EntityUid? ChassisActionEntity;

    [DataField]
    public EntityUid? RestActionEntity;

    [ViewVariables]
    public bool AddedMover;

    [ViewVariables, AutoNetworkedField]
    public EntityUid? Hologram;
}
