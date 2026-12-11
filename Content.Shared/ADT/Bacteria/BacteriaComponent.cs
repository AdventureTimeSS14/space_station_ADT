using Content.Shared.Chat.Prototypes;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Bacteria;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class BacteriaComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Transformed;

    [DataField, AutoNetworkedField]
    public bool IsMoving;

    [DataField]
    public EntProtoId TransformAction = "ADTActionBacteriaTransform";

    [DataField, AutoNetworkedField]
    public EntityUid? TransformActionEntity;

    [DataField]
    public List<EntProtoId> MonsterActions = new()
    {
        "ADTActionBacteriaJump",
        "ADTActionBacteriaStun",
    };

    [DataField, AutoNetworkedField]
    public List<EntityUid> StoredMonsterActions = new();

    [DataField]
    public SoundSpecifier? TransformSound = new SoundPathSpecifier("/Audio/ADT/Mobs/Bacteria/scream.ogg");

    [DataField]
    public ProtoId<EmotePrototype> TransformEmote = "ADTBacteriaScream";

    [DataField]
    public string AssistantState = "assistant";

    [DataField]
    public string TransformStage1State = "transform_1";

    [DataField]
    public string TransformStage2State = "transform_2";

    [DataField]
    public string MonsterIdleState = "monster_idle";

    [DataField]
    public string MonsterWalkState = "monster_walk";

    [DataField]
    public float TransformAnimationDuration = 0.45f;

    [DataField]
    public float AssistantWalkSpeed = 2.5f;

    [DataField]
    public float AssistantSprintSpeed = 4.5f;

    [DataField]
    public float MonsterWalkSpeed = 3.2f;

    [DataField]
    public float MonsterSprintSpeed = 5.2f;

    [ViewVariables]
    public bool LastTransformed;
}
