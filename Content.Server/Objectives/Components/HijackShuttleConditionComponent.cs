using Content.Server.Objectives.Systems;
using Content.Shared.FixedPoint; // ADT-Hijack

namespace Content.Server.Objectives.Components;

/// <summary>
/// Requires the stolen emergency shuttle to arrive at the Syndicate base. 
/// </summary>
[RegisterComponent, Access(typeof(HijackShuttleConditionSystem))]
public sealed partial class HijackShuttleConditionComponent : Component
{
    // ADT-Tweak start
    [DataField]
    public FixedPoint2 UplinkBalance;

    [DataField]
    public bool UplinkBalanceGranted;
    // ADT-Tweak end
}
