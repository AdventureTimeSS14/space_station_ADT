using Content.Shared.Whitelist;
using Robust.Shared.GameStates;

namespace Content.Shared.Lock;

/// <summary>
/// Adds whitelist and blacklist for this mob to lock things.
/// The whitelist and blacklist are checked against the object being locked, not the mob.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, Access(typeof(LockingWhitelistSystem))] // ADT-Tweak
public sealed partial class LockingWhitelistComponent : Component
{
    [DataField, AutoNetworkedField] // ADT-Tweak
    public EntityWhitelist? Whitelist;

    [DataField, AutoNetworkedField] // ADT-Tweak
    public EntityWhitelist? Blacklist;
}
