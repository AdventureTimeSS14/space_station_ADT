using Content.Server.StationEvents.Events;
using Content.Shared.Whitelist;

namespace Content.Server.StationEvents.Components;

[RegisterComponent, Access(typeof(BreakerFlipRule))]
public sealed partial class BreakerFlipRuleComponent : Component
{
    /// <summary>
    /// Blacklist of structures not eligible to trigger this game rule.
    /// </summary>
    [DataField]
    public EntityWhitelist? Blacklist;

    // ADT-Tweak-Start
    /// <summary>
    /// APCs excluded from this event
    /// </summary>
    [DataField]
    public EntityWhitelist? ApcBlacklist;
    // ADT-Tweak-End
}
