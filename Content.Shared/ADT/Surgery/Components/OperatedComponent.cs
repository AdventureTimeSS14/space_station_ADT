using Content.Shared.ADT.Surgery.Prototypes;
using Content.Shared.DoAfter;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.ADT.Surgery.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class OperatedComponent : Component
{
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextMoveBleed;

    [DataField, AutoNetworkedField]
    public ProtoId<SurgeryGraphPrototype>? GraphId;

    [DataField]
    public string CurrentNode = string.Empty;

    [DataField]
    public string? ActiveEdgeId;

    [DataField]
    public int CompletedSteps;

    [ViewVariables]
    public bool IsOperating;

    [ViewVariables]
    public DoAfterId? DoAfter;
}
