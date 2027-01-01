using Robust.Shared.Timing;

namespace Content.Client.ADT.Weapons.Ranged.Prediction;

[RegisterComponent]
public sealed partial class ADTPredictedFireComponent : Component
{
    [ViewVariables]
    public GameTick Tick;
}
