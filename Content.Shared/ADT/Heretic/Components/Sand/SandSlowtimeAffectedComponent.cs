using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Heretic.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SandSlowtimeAffectedComponent : Component
{
    [DataField, AutoNetworkedField]
    public float Multiplier = 1f;
}
