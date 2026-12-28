using Robust.Shared.Audio;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.DeliveryPortal;

[RegisterComponent, AutoGenerateComponentPause, Access(typeof(ADTDeliveryPortalSystem))]
public sealed partial class ADTDeliveryPortalComponent : Component
{
    [DataField]
    public List<EntProtoId> Items = new();

    [DataField]
    public TimeSpan OpenDelay = TimeSpan.FromSeconds(1);

    [DataField]
    public TimeSpan EjectInterval = TimeSpan.FromSeconds(0.4);

    [DataField]
    public TimeSpan CloseDelay = TimeSpan.FromSeconds(1);

    [DataField]
    public float ThrowSpeed = 4f;

    [DataField]
    public float MaxThrowDistance = 2.5f;

    [DataField]
    public float StopDistance = 0.8f;

    [DataField]
    public float ScatterDistance = 0.75f;

    [DataField]
    public SoundSpecifier? EjectSound;

    [ViewVariables]
    public EntityUid? Target;

    [ViewVariables]
    public EntityCoordinates Destination;

    [ViewVariables, AutoPausedField]
    public TimeSpan NextEject;
}

[ByRefEvent]
public readonly record struct ADTDeliveryPortalEjectEvent(EntityUid Item);
