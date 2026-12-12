using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Training;

[RegisterComponent, NetworkedComponent]
public sealed partial class TrainingEquipmentComponent : Component
{
    [DataField]
    public TimeSpan MaxCreditPerAction = TimeSpan.FromSeconds(10);

    [DataField]
    public TimeSpan FirstActionCredit = TimeSpan.FromSeconds(3);
}
