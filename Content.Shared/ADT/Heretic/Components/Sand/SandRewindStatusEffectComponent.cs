using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Heretic.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class SandRewindStatusEffectComponent : Component
{
    [DataField]
    public TimeSpan CompleteTime;
}