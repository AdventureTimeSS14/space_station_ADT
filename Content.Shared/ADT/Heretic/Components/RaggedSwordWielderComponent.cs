using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Heretic.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class RaggedSwordWielderComponent : Component
{
    [DataField, AutoNetworkedField]
    public float SpeedBonus;
}