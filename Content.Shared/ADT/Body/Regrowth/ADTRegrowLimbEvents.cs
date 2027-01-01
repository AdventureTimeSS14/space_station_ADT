using Content.Shared.Actions;
using Content.Shared.Body;
using Content.Shared.DoAfter;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Body.Regrowth;

public sealed partial class ADTRegrowLimbActionEvent : InstantActionEvent;

[Serializable, NetSerializable]
public sealed partial class ADTRegrowLimbDoAfterEvent : DoAfterEvent
{
    [DataField(required: true)]
    public ProtoId<OrganCategoryPrototype> Part;

    private ADTRegrowLimbDoAfterEvent()
    {
    }

    public ADTRegrowLimbDoAfterEvent(ProtoId<OrganCategoryPrototype> part)
    {
        Part = part;
    }

    public override DoAfterEvent Clone()
    {
        return this;
    }
}
