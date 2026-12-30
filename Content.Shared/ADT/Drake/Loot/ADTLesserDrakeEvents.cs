using Content.Shared.Actions;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Drake.Loot;

public sealed partial class ADTLesserDrakeFireConeActionEvent : WorldTargetActionEvent;

public sealed partial class ADTLesserDrakeSwoopActionEvent : WorldTargetActionEvent
{
    [DataField]
    public TimeSpan Recovery = TimeSpan.FromSeconds(3);

    [DataField]
    public EntProtoId TargetMarker = "ADTLesserDrakeSwoopTarget";
}
