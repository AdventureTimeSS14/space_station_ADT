using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Polymorph;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class PolymorphAnimationComponent : Component
{
    [DataField(required: true)]
    public string AnimationLayer = string.Empty;

    [DataField(required: true)]
    public string BaseLayer = string.Empty;

    [DataField(required: true)]
    public TimeSpan Duration;

    [DataField]
    public TimeSpan MaxStartDelay = TimeSpan.FromSeconds(1);

    [ViewVariables, AutoNetworkedField]
    public TimeSpan? StartTime;

    [ViewVariables]
    public TimeSpan? PlayedStartTime;

    [ViewVariables]
    public TimeSpan? EndTime;
}
