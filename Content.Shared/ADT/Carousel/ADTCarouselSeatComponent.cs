using System.Numerics;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Carousel;

[RegisterComponent]
public sealed partial class ADTCarouselSeatComponent : Component
{
    [DataField]
    public EntProtoId? Pole;

    [DataField]
    public float BobHeight = 0.156f;

    [DataField]
    public int BobsPerTurn = 4;

    [DataField]
    public Vector2 SpriteOffset = new(0f, 0.656f);

    [DataField]
    public Vector2 RiderOffset = new(-0.094f, 1f);
}
