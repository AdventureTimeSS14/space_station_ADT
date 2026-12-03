using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Heretic.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class SandRecallStatusEffectComponent : Component
{
    [DataField]
    public EntityUid Hourglass;
}