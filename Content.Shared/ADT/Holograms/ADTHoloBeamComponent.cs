using System.Numerics;
using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Holograms;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ADTHoloBeamComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntityUid? Source;

    [DataField, AutoNetworkedField]
    public Color Color = Color.FromHex("#6adaff");

    [DataField, AutoNetworkedField]
    public Vector2 Size = new(0.55f, 0.55f);

    [DataField, AutoNetworkedField]
    public Vector2 Offset;

    [DataField]
    public string Shader = "ADTHoloBeam";
}
