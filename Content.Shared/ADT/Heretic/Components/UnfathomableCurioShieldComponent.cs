using Robust.Shared.Audio;
using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.Heretic.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class UnfathomableCurioShieldComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Active = true;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField, AutoNetworkedField]
    public TimeSpan ActivateTime;

    [DataField]
    public TimeSpan ActivateDelay = TimeSpan.FromSeconds(20);

    [DataField]
    public FixedPoint2 MinBlockedDamage = 5;

    [DataField]
    public SoundSpecifier BlockSound = new SoundPathSpecifier("/Audio/ADT/Heretic/repulse.ogg");

    [DataField]
    public SoundSpecifier RechargeSound = new SoundPathSpecifier("/Audio/ADT/Heretic/curse.ogg");
}
