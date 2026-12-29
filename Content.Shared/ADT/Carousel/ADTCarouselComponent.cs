using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Carousel;

[RegisterComponent]
public sealed partial class ADTCarouselComponent : Component
{
    [DataField(required: true)]
    public EntProtoId Deck;

    [DataField(required: true)]
    public EntProtoId Center;

    [DataField(required: true)]
    public List<EntProtoId> Seats = new();

    [DataField]
    public float SeatRadius = 3.25f;

    [DataField]
    public Angle StartAngle = Angle.FromDegrees(15);

    [DataField]
    public Angle MaxSpeed = Angle.FromDegrees(22);

    [DataField]
    public Angle Acceleration = Angle.FromDegrees(5);

    [DataField]
    public TimeSpan RideTime = TimeSpan.FromSeconds(60);

    [DataField]
    public TimeSpan ToggleDelay = TimeSpan.FromSeconds(3);

    [DataField]
    public SoundSpecifier? Music;

    [DataField]
    public SoundSpecifier? StartSound;

    [DataField]
    public SoundSpecifier? StopSound;

    [DataField]
    public SoundSpecifier? LeverSound;

    [ViewVariables]
    public EntityUid? DeckEntity;

    [ViewVariables]
    public EntityUid? CenterEntity;

    [ViewVariables]
    public EntityUid? MusicStream;

    [ViewVariables]
    public ADTCarouselPhase Phase = ADTCarouselPhase.Idle;

    [ViewVariables]
    public Angle Speed;

    [ViewVariables]
    public TimeSpan RideEnd;

    [ViewVariables]
    public TimeSpan NextToggle;
}

public enum ADTCarouselPhase : byte
{
    Idle,
    Riding,
    Braking,
}

[Serializable, NetSerializable]
public enum ADTCarouselVisuals : byte
{
    Riding,
}
