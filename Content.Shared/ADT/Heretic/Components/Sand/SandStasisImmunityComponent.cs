namespace Content.Shared.ADT.Heretic.Components;

[RegisterComponent]
public sealed partial class SandStasisImmunityComponent : Component
{
    [DataField]
    public TimeSpan Expires;
}
