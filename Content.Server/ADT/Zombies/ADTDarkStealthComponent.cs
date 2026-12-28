namespace Content.Server.ADT.Zombies;

[RegisterComponent]
public sealed partial class ADTDarkStealthComponent : Component
{
    [DataField]
    public float LitVisibility = 0.4f;

    [DataField]
    public float DarkVisibility = 0.2f;

    [DataField]
    public TimeSpan CheckInterval = TimeSpan.FromSeconds(1);

    [ViewVariables]
    public TimeSpan NextCheck;
}
