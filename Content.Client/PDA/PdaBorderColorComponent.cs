namespace Content.Client.PDA;

/// <summary>
/// Used for specifying the pda windows border colors
/// </summary>
[RegisterComponent]
public sealed partial class PdaBorderColorComponent : Component
{
    [DataField("borderColor", required: true)]
    public string? BorderColor;


    [DataField("accentHColor")]
    public string? AccentHColor;


    [DataField("accentVColor")]
    public string? AccentVColor;

    [DataField("accentEdgeColor")]
    public string? AccentEdgeColor;

    /// <summary>
    /// Screen theme. When set, it is used instead of the body and stripe colors.
    /// </summary>
    [DataField("interfaceColor")]
    public string? InterfaceColor;

    /// <summary>
    /// Optional label color. When set, the screen background stays interfaceColor
    /// and labels use this color instead of the automatic ink.
    /// </summary>
    [DataField("textColor")]
    public string? TextColor;
}
