using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Arena.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ADTArenaAvatarComponent : Component
{
    [DataField]
    public EntProtoId ExitAction = "ADTActionArenaExit";

    [ViewVariables]
    public EntityUid? Console;

    [ViewVariables]
    public EntityUid? Player;

    [DataField, AutoNetworkedField]
    public ADTArenaTeam Team;

    [DataField, AutoNetworkedField]
    public Dictionary<ADTArenaTeam, int> Scores = new();

    [DataField, AutoNetworkedField]
    public bool Teamplay;

    [DataField, AutoNetworkedField]
    public int WinScore;

    [DataField, AutoNetworkedField]
    public string Info = string.Empty;

    [DataField, AutoNetworkedField]
    public string Banner = string.Empty;
}
