namespace Content.Client.PDA;

public sealed partial class PdaBorderColorComponent
{
    [DataField]
    public List<PdaAccentOverlay> AccentOverlays = new();
}

[DataDefinition]
public sealed partial class PdaAccentOverlay
{
    [DataField(required: true)]
    public Color Color;

    [DataField]
    public PdaAccentAxis Axis = PdaAccentAxis.Horizontal;

    [DataField]
    public float Start;

    [DataField]
    public float End = 1f;

    [DataField]
    public float? BandInset;
}

public enum PdaAccentAxis : byte
{
    Horizontal,
    Vertical,
}
