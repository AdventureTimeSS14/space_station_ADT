using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.ADT.Heretic.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class SandDroughtComponent : Component
{
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan TripReady;

    [DataField]
    public TimeSpan TripCooldown = TimeSpan.FromSeconds(4);

    [DataField]
    public TimeSpan TripTime = TimeSpan.FromSeconds(1.5);

    [DataField]
    public float DoAfterMultiplier = 1.5f;
}
