using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Heretic.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SandAnchorComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntityUid Owner;

    [DataField, AutoNetworkedField]
    public bool Temporary;

    [DataField]
    public TimeSpan Expiry;
}