namespace Content.Server.ADT.Heretic.Components;

[RegisterComponent]
public sealed partial class HereticTrackBeamComponent : Component
{
    [DataField]
    public EntityUid? Target;
}
