namespace Content.Shared.Humanoid.Prototypes;

public sealed partial class SpeciesPrototype
{
    [DataField]
    public float MinHeight = 1f;

    [DataField]
    public float MaxHeight = 1f;

    [DataField]
    public int BaseHeight = 170;

    public float ClampHeight(float height)
    {
        if (!float.IsFinite(height))
            height = 1f;

        return MathF.Min(MathF.Max(height, MinHeight), MathF.Max(MinHeight, MaxHeight));
    }
}
