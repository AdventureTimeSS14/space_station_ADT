using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Heretic.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SandMireComponent : Component
{
    [AutoNetworkedField]
    public EntityUid Owner;

    public HashSet<EntityUid> Caught = new();

    [DataField]
    public TimeSpan Expiry;

    [DataField]
    public float HoldTime = 1.5f;
}