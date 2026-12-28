using Content.Shared.ADT.MimicForm;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;

namespace Content.Client.ADT.MimicForm;

[RegisterComponent]
public sealed partial class ADTMimicFormVisualsComponent : Component
{
    [DataField]
    public ProtoId<ShaderPrototype> PoseShader = "ADTMimicPose";

    [DataField]
    public TimeSpan SnapshotDuration = TimeSpan.FromSeconds(1);

    [ViewVariables]
    public IRenderTexture? Snapshot;

    [ViewVariables]
    public ShaderInstance? Shader;

    [ViewVariables]
    public TimeSpan SnapshotEnd;

    [ViewVariables]
    public TimeSpan? PlayedPhaseStart;

    [ViewVariables]
    public TimeSpan? TransformEnd;

    [ViewVariables]
    public ADTMimicFormPhase Phase = ADTMimicFormPhase.Body;

    [ViewVariables]
    public float? WalkStart;

    [ViewVariables]
    public TimeSpan? WalkEnd;
}
