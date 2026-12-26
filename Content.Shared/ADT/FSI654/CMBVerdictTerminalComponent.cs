using Robust.Shared.GameStates;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.FSI654;

[DataDefinition]
[Serializable, NetSerializable]
public sealed partial class FSI654VerdictEntry
{
    [DataField(required: true)]
    public string Article = string.Empty;

    [DataField(required: true)]
    public string Punishment = string.Empty;
}

/// <summary>
/// Terminal that prints one official CMB verdict paper per player with a random U.A.C. article
/// and the player's actual character name (no station name or round time).
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CMBVerdictTerminalComponent : Component
{
    [DataField]
    public EntProtoId PaperPrototype = "CMUPaperCMB";

    [DataField]
    public List<FSI654VerdictEntry> Articles = new();

    /// <summary>
    /// Optional per-player (ckey, case-insensitive) verdict overrides.
    /// Players listed here receive their requested article instead of a random one.
    /// </summary>
    [DataField]
    public Dictionary<string, FSI654VerdictEntry> PlayerOverrides = new();

    /// <summary>
    /// Players who have already received their verdict from this terminal.
    /// </summary>
    [ViewVariables]
    public HashSet<NetUserId> IssuedUsers = new();

    /// <summary>
    /// Fallback guard for entities without a player session.
    /// </summary>
    [ViewVariables]
    public HashSet<EntityUid> IssuedEntities = new();
}
