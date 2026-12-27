using Content.Shared.Polymorph;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.MimicForm;

[RegisterComponent]
public sealed partial class ADTMimicComponent : Component
{
    [DataField]
    public EntProtoId Action = "ADTActionMimicTransform";

    [DataField]
    public ProtoId<PolymorphPrototype> Polymorph = "ADTMimicForm";

    [ViewVariables]
    public EntityUid? ActionEntity;
}
