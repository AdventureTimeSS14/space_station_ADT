namespace Content.Shared.ADT.Heretic.Components.Moon;

[RegisterComponent]
public sealed partial class MoonParadeStatusComponent : BaseMoonReleaseOnDamageComponent
{
    [DataField]
    public EntityUid? Parade;
}
