namespace Content.Shared.ADT.Wendigo;

[RegisterComponent]
public sealed partial class ADTWendigoArenaPortalComponent : Component
{
    [ViewVariables]
    public bool Linked;
}

[RegisterComponent]
public sealed partial class ADTWendigoArenaEntranceMarkerComponent : Component;

[RegisterComponent]
public sealed partial class ADTWendigoArenaExitMarkerComponent : Component;
