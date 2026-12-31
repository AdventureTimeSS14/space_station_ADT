using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server.ADT.Body.Rejection;

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class ADTOrganRejectionComponent : Component
{
    [DataField]
    public float Progress;

    [DataField]
    public float Adaptation;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextUpdate;
}

[RegisterComponent]
public sealed partial class ADTOrganAcceptedComponent : Component
{
    [ViewVariables]
    public EntityUid? Body;

    [DataField]
    public bool Universal;
}
