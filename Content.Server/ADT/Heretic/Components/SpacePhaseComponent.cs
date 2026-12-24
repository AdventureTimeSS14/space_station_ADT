namespace Content.Server.ADT.Heretic.Components;

[RegisterComponent]
public sealed partial class SpacePhaseComponent : Component
{
    [DataField]
    public int ActionsRemaining = 4;
}
