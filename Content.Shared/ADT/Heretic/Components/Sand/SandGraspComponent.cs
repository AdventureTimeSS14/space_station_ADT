namespace Content.Shared.ADT.Heretic.Components;

[RegisterComponent]
public sealed partial class SandGraspComponent : Component
{
    [DataField]
    public float MinUseDelay = 0.7f;

    [DataField]
    public float MaxUseDelay = 3f;

    [DataField]
    public string Delay = "sand";
}
