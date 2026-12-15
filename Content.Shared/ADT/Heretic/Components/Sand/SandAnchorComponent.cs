using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Heretic.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SandAnchorComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntityUid? Heretic;

    [DataField, AutoNetworkedField]
    public bool Temporary;
}
