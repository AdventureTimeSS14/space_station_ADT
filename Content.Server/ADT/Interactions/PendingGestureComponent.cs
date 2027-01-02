using Content.Shared.ADT.Interactions;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server.ADT.Interactions;

[RegisterComponent, AutoGenerateComponentPause, Access(typeof(SocialInteractionSystem))]
public sealed partial class PendingGestureComponent : Component
{
    public uint OfferId;
    public EntityUid Target;
    public ProtoId<SocialInteractionPrototype> Action;
    public bool Hidden;
    public EntityUid? Effect;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan Expires;
}
