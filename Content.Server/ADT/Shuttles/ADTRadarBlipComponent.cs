using Robust.Shared.Utility;

namespace Content.Server.ADT.Shuttles;

[RegisterComponent]
public sealed partial class ADTRadarBlipComponent : Component
{
    [DataField]
    public Color Color = Color.White;

    [DataField]
    public float Size = 1f;

    [DataField]
    public float Range = 400f;

    [DataField]
    public int SegmentStep = 4;

    [DataField]
    public ResPath? Sprite;

    [DataField]
    public float SubmergedAlpha = 0.4f;
}
