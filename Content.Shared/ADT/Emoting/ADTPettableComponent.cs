using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.ADT.Emoting;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
[Access(typeof(HandEmotesSystem))]
public sealed partial class ADTPettableComponent : Component
{
    [DataField]
    public LocId SelfMessage = "petting-success-generic";

    [DataField]
    public LocId OthersMessage = "adt-hand-emotes-pet-others";

    [DataField]
    public LocId TargetMessage = "adt-hand-emotes-pet-target";

    [DataField]
    public SoundSpecifier? Sound = new SoundPathSpecifier("/Audio/Effects/thudswoosh.ogg");

    [DataField]
    public EntProtoId? Effect;

    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(1);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan NextPet;
}
