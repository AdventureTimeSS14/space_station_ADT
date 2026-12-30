namespace Content.Server.ADT.Autopsy;

[RegisterComponent, Access(typeof(ADTAutopsyScannerSystem))]
public sealed partial class ADTAutopsyPrintingComponent : Component
{
    [ViewVariables]
    public TimeSpan EndTime;

    [ViewVariables]
    public EntityUid User;

    [ViewVariables]
    public string Title = string.Empty;

    [ViewVariables]
    public string Content = string.Empty;
}
