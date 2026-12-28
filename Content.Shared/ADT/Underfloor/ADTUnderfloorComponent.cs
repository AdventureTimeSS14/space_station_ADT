using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Underfloor;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class ADTUnderfloorComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Below;

    [DataField, AutoNetworkedField]
    public bool Submerged;

    [ViewVariables]
    public bool Hidden;
}
