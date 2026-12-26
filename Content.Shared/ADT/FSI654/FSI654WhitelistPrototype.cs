using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.FSI654;

[DataDefinition]
[Serializable, NetSerializable]
public sealed partial class FSI654WhitelistEntry
{
    [DataField(required: true)]
    public string Ckey = string.Empty;

    [DataField]
    public string? RoleName;

    [DataField]
    public string? JobId;

    [DataField]
    public string? CharacterName;

    [DataField]
    public string? Race;

    [DataField]
    public string? GangId;

    [DataField]
    public string? GangName;

    [DataField]
    public string? TattooDescription;

    [DataField]
    public string? Briefing;

    [DataField]
    public string ColorHex = "#CC4444";

    [DataField]
    public bool GiveTattooGun;

    [DataField]
    public bool IsLeader;

    [DataField]
    public EntProtoId? TattooGunPrototype;

    [DataField]
    public string? Notes;
}

/// <summary>
/// Configurable ckey whitelist for the FSI-654 event.
/// Automatically assigns starting gang tattoos (and optional leader tattoo guns) on spawn.
/// </summary>
[Prototype("fsi654Whitelist")]
public sealed partial class FSI654WhitelistPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField]
    public List<FSI654WhitelistEntry> Entries = new();
}
