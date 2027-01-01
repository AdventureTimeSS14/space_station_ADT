using System.Numerics;
using Content.Shared.Actions;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Leap;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, Access(typeof(ADTTargetedLeapSystem))]
public sealed partial class ADTTargetedLeapComponent : Component
{
    [DataField]
    public EntProtoId Action = "ADTActionVulpkaninLeap";

    [DataField, AutoNetworkedField]
    public EntityUid? ActionEntity;

    [DataField, AutoNetworkedField]
    public float MaxDistance = 3f;

    [DataField, AutoNetworkedField]
    public float Speed = 10f;

    [DataField, AutoNetworkedField]
    public float InertiaSpeed = 2.5f;

    [DataField, AutoNetworkedField]
    public float MinCollideMass = 30f;

    [DataField, AutoNetworkedField]
    public TimeSpan CollideKnockdown = TimeSpan.FromSeconds(2);

    [DataField, AutoNetworkedField]
    public SoundSpecifier? Sound;

    [DataField, AutoNetworkedField]
    public LocId? FailedPopup = "jump-ability-failure";
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, Access(typeof(ADTTargetedLeapSystem))]
public sealed partial class ADTActiveLeaperComponent : Component
{
    [DataField, AutoNetworkedField]
    public Vector2 Direction;

    [DataField, AutoNetworkedField]
    public bool Collided;
}

public sealed partial class ADTTargetedLeapEvent : WorldTargetActionEvent;
