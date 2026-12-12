using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Vampire.Components;

[Access(typeof(SharedVampireSystem))]
[RegisterComponent, NetworkedComponent]
public sealed partial class VampireNightVisionComponent : Component
{
    [DataField]
    public int RequiredVitae = 100;

    [DataField]
    public string Shader = "ADTVampireNightVisionShader";

    [DataField]
    public EntProtoId ToggleAction = "ADTActionToggleNightVision";

    [DataField]
    public EntProtoId Effect = "ADTEffectNightVisionVampire";

    [DataField]
    public EntProtoId SupremeEffect = "ADTEffectNightVisionVampireSupreme";

    [DataField]
    public Color Color = Color.FromHex("#adadad");

    [ViewVariables]
    public bool? OriginalDrawFov;
}
