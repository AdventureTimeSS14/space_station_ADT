using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Heretic.Components.Moon;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class MoonConfusedComponent : Component
{
    [DataField, AutoNetworkedField]
    public TimeSpan ShakeInterval = TimeSpan.FromSeconds(0.2);

    [DataField, AutoNetworkedField]
    public float ShakeStrength = 0.6f;
}
