using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Arena.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ADTArenaGamepadComponent : Component
{
    [DataField(required: true), AutoNetworkedField]
    public ADTArenaTeam Team;

    [ViewVariables, AutoNetworkedField]
    public EntityUid? Console;
}
