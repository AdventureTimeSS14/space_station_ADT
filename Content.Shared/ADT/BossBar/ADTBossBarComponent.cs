using Robust.Shared.Utility;

namespace Content.Shared.ADT.BossBar;

[RegisterComponent]
public sealed partial class ADTBossBarComponent : Component
{
    [DataField(required: true)]
    public ResPath Sprite;

    [DataField]
    public int Segments = 7;

    [DataField]
    public int HeadWidth = 24;

    [DataField]
    public int SegmentWidth = 15;

    [DataField]
    public int Overlap = 3;

    [DataField]
    public float Scale = 2f;

    [DataField]
    public float Range = 250f;
}
