using System.Numerics;
using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Humanoid;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class ADTCharacterHeightComponent : Component
{
    [DataField, AutoNetworkedField]
    public float Height = 1f;

    [ViewVariables]
    public Vector2? BaseScale;
}
