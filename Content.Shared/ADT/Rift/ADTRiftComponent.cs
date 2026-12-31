using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Rift;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ADTRiftComponent : Component
{
    [DataField, AutoNetworkedField]
    public float Lifetime = 6f;

    [DataField]
    public float GrowTime = 0.6f;

    [DataField]
    public float ShrinkTime = 0.5f;
}
