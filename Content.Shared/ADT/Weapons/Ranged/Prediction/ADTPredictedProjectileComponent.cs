using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Timing;

namespace Content.Shared.ADT.Weapons.Ranged.Prediction;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ADTPredictedProjectileComponent : Component
{
    [ViewVariables, AutoNetworkedField]
    public EntityUid Gun;

    [ViewVariables, AutoNetworkedField]
    public GameTick Tick;

    [ViewVariables, AutoNetworkedField]
    public int Number;

    [ViewVariables, AutoNetworkedField]
    public int Index;

    [ViewVariables, AutoNetworkedField]
    public EntityCoordinates Origin;

    [ViewVariables]
    public bool Claimed;

    [ViewVariables]
    public EntityUid? Shooter;
}
