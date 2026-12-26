using Content.Shared.ADT.Arena;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Arena;

[RegisterComponent]
public sealed partial class ADTArenaSessionComponent : Component
{
    [ViewVariables]
    public ProtoId<ADTArenaGamePrototype> Game;

    [ViewVariables]
    public int Mode;

    [ViewVariables]
    public EntityUid? Map;

    [ViewVariables]
    public EntityUid? Camera;

    [ViewVariables]
    public readonly Dictionary<ADTArenaTeam, EntityUid> Players = new();

    [ViewVariables]
    public readonly Dictionary<ADTArenaTeam, EntityUid> Avatars = new();

    [ViewVariables]
    public readonly Dictionary<ADTArenaTeam, int> Scores = new();

    [ViewVariables]
    public bool RoundOver;

    [ViewVariables]
    public TimeSpan? StartAt;

    [ViewVariables]
    public TimeSpan? RegenAt;

    [ViewVariables]
    public TimeSpan? EndAt;

    [ViewVariables]
    public string Banner = string.Empty;

    [ViewVariables]
    public readonly HashSet<ICommonSession> Viewers = new();
}

[RegisterComponent]
public sealed partial class ADTArenaPlayerComponent : Component
{
    [ViewVariables]
    public EntityUid? Console;

    [ViewVariables]
    public EntityUid? Avatar;

    [ViewVariables]
    public EntityUid? Pad;

    [ViewVariables]
    public ADTArenaTeam Team;

    [ViewVariables]
    public TimeSpan NextStripAlert;
}
