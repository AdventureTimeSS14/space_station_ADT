namespace Content.Shared.ADT.Virology.Components;

[RegisterComponent]
public sealed partial class ADTImmunosuppressionStatusEffectComponent : Component
{
    [DataField]
    public int ProtectionChecks = 2;

    [DataField]
    public float StageMultiplier = 2f;

    [DataField]
    public float RottenOrganMultiplier = 3f;
}
