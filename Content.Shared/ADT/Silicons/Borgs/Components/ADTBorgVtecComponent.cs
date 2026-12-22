namespace Content.Shared.ADT.Silicons.Borgs.Components;

[RegisterComponent]
public sealed partial class ADTBorgVtecComponent : Component
{
    [DataField]
    public float SpeedMultiplier = 1.15f;

    [DataField]
    public float EnergyCost = 1f;

    public bool Powered;
}
