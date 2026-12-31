using Robust.Client.Graphics;

namespace Content.Client.ADT.Holograms;

[RegisterComponent]
public sealed partial class ADTHoloBeamVisualsComponent : Component
{
    [ViewVariables]
    public ShaderInstance? Shader;
}
