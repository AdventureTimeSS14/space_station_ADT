using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.MimicForm;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class ADTMimicFormComponent : Component
{
    [DataField]
    public TimeSpan TransformDuration = TimeSpan.FromSeconds(0.45);

    [DataField]
    public TimeSpan MaxStartDelay = TimeSpan.FromSeconds(1);

    [DataField]
    public float WalkCycle = 0.64f;

    [DataField]
    public float WalkFrame = 0.08f;

    [ViewVariables, AutoNetworkedField]
    public EntityUid? Source;

    [ViewVariables, AutoNetworkedField]
    public ADTMimicFormPhase Phase = ADTMimicFormPhase.Body;

    [ViewVariables, AutoNetworkedField]
    public TimeSpan PhaseStart;

    [ViewVariables]
    public TimeSpan? RevertTime;

    [ViewVariables]
    public List<EntityUid> Overrides = new();
}

[Serializable, NetSerializable]
public enum ADTMimicFormPhase : byte
{
    Body,
    Transform,
    Revert,
    Walk,
}

[Serializable, NetSerializable]
public enum ADTMimicFormLayers : byte
{
    Source,
    BodyUnder,
    BodyPose,
    BodyOver,
    TransformUnder,
    TransformPose,
    TransformOver,
    RevertUnder,
    RevertPose,
    RevertOver,
    WalkUnder,
    WalkPose,
    WalkOver,
}
