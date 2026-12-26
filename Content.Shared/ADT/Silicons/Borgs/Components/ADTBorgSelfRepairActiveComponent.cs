namespace Content.Shared.ADT.Silicons.Borgs.Components;

[RegisterComponent]
public sealed partial class ADTBorgSelfRepairActiveComponent : Component
{
    [ViewVariables]
    public TimeSpan NextHealTime;
}
