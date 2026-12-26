namespace Content.Shared.ADT.Conjurer;

[RegisterComponent]
public sealed partial class ConjuredComponent : Component
{
    [DataField]
    public EntityUid? Conjurer;

    [DataField]
    public bool Worthless;
}
