namespace Content.Shared.ADT.Weapons.Melee.HeldShootBlock;

[RegisterComponent]
public sealed partial class ADTHeldShootBlockComponent : Component
{
    [DataField]
    public LocId Popup = "adt-held-shoot-block";
}

[RegisterComponent, Access(typeof(ADTHeldShootBlockSystem))]
public sealed partial class ADTHeldShootBlockedComponent : Component
{
    [ViewVariables]
    public EntityUid Item;

    [ViewVariables]
    public TimeSpan NextPopup;
}
