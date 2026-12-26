using Content.Server.ADT.Objectives.Systems;
using Content.Shared.FixedPoint;

namespace Content.Server.ADT.Objectives.Components;

[RegisterComponent, Access(typeof(ADTHijackShuttleConditionSystem))]
public sealed partial class ADTHijackShuttleConditionComponent : Component
{
    [DataField]
    public FixedPoint2 UplinkBalance;

    [DataField]
    public bool UplinkBalanceGranted;
}
