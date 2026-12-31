namespace Content.Server.ADT.Holopad;

[RegisterComponent]
public sealed partial class ADTRoamingHologramComponent : Component
{
    [ViewVariables]
    public EntityUid Holopad;

    [ViewVariables]
    public float PreviousVisionRange;
}
