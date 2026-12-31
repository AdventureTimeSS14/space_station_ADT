using Content.Shared.Whitelist;

namespace Content.Shared.ADT.ImpactShield;

[RegisterComponent]
public sealed partial class ADTImpactShieldComponent : Component
{
    [DataField]
    public float Radius = 1f;

    [DataField]
    public float Depth = 3f;

    [DataField]
    public float DamageFactor = 0.5f;

    [DataField]
    public EntityWhitelist? PassProjectiles;
}
