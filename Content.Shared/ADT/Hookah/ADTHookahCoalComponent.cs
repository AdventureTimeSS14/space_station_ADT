using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.ADT.Hookah;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class ADTHookahCoalComponent : Component
{
    [DataField, AutoNetworkedField]
    public ADTHookahCoalState State = ADTHookahCoalState.Unlit;

    [DataField]
    public TimeSpan BurnTime = TimeSpan.FromMinutes(10);

    [DataField, AutoNetworkedField]
    public TimeSpan BurnLeft = TimeSpan.FromMinutes(10);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan BurnEnd;

    [DataField]
    public SoundSpecifier LightSound = new SoundPathSpecifier("/Audio/Effects/cig_light.ogg");

    [DataField]
    public SoundSpecifier ExtinguishSound = new SoundPathSpecifier("/Audio/Effects/extinguish.ogg");
}

[RegisterComponent]
public sealed partial class ADTActiveHookahCoalComponent : Component;

[Serializable, NetSerializable]
public enum ADTHookahCoalVisuals : byte
{
    State,
}
