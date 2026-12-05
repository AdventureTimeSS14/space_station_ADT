using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Heretic.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(raiseAfterAutoHandleState: true)]
public sealed partial class SandArmorComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool OldForm;
}
