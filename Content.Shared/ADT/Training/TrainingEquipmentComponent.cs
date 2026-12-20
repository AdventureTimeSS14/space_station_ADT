using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Training;

[RegisterComponent, NetworkedComponent]
public sealed partial class TrainingEquipmentComponent : Component
{
    [DataField]
    public float Points = 0.1f;

    [DataField]
    public float StaminaCost;

    [DataField]
    public float HungerCost;
}
