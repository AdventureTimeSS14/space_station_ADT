namespace Content.Server.ADT.SpaceWhale;

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class ADTSpaceWhaleWoundComponent : Component
{
    [ViewVariables, AutoPausedField]
    public TimeSpan Until;
}
