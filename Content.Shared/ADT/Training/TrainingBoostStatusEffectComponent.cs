using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Training;

[RegisterComponent, NetworkedComponent]
public sealed partial class TrainingBoostStatusEffectComponent : Component
{
    [DataField]
    public float Multiplier = 3f;
}
