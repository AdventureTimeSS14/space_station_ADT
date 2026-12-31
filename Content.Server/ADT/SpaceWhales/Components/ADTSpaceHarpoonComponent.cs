using Content.Shared.Damage;

namespace Content.Server.ADT.SpaceWhale;

[RegisterComponent]
public sealed partial class ADTSpaceHarpoonComponent : Component
{
    [DataField]
    public DamageSpecifier WhaleDamage = new();
}
