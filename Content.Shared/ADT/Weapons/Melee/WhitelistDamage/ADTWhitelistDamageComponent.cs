using Content.Shared.Damage;
using Content.Shared.Whitelist;

namespace Content.Shared.ADT.Weapons.Melee.WhitelistDamage;

[RegisterComponent]
public sealed partial class ADTWhitelistDamageComponent : Component
{
    [DataField(required: true)]
    public EntityWhitelist Whitelist = new();

    [DataField(required: true)]
    public DamageSpecifier Damage = new();

    [DataField]
    public LocId? Examine;
}
