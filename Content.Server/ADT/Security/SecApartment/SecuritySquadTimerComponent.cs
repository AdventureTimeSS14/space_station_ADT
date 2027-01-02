namespace Content.Server.ADT.Security.SecApartment;

[RegisterComponent]
public sealed partial class SecuritySquadTimerComponent : Component
{
    [ViewVariables]
    public TimeSpan Duration;

    [ViewVariables]
    public TimeSpan? StoppedAt;
}
