namespace Content.Shared.ADT.Heretic.Components;

[RegisterComponent]
public sealed partial class SandSlowtimeAffectedComponent : Component
{
    [DataField]
    public float Multiplier = 1f;
}
