namespace Content.Server.ADT.Telecommunications;

[RegisterComponent]
public sealed partial class TelecomRelayComponent : Component
{
    [DataField] public string NetworkId = "STATION-RELAY";
    [DataField] public bool Enabled = true;
    [DataField] public EntityUid? LinkedCore;
    [DataField] public bool HiddenLink;
    /// <summary>Optional map preset only; newly constructed relays require a password.</summary>
    [DataField] public string? AutolinkId;
}
