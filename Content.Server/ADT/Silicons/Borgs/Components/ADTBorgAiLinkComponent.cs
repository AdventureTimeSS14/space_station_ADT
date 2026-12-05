namespace Content.Server.ADT.Silicons.Borgs.Components;

[RegisterComponent]
public sealed partial class ADTBorgAiLinkComponent : Component
{
    [DataField]
    public bool AiLinkEnabled = true;

    [DataField]
    public bool LawSyncEnabled = true;
}
