using Content.Shared.Damage;
using Content.Shared.FixedPoint;

namespace Content.Server.ADT.Body;

[RegisterComponent]
public sealed partial class OrganTraitsComponent : Component
{
    [DataField]
    public DamageSpecifier? BreathDamage;

    [DataField]
    public DamageSpecifier? BreathRecovery;

    [DataField]
    public float? MaxSaturation;

    [DataField]
    public FixedPoint2? BloodRefresh;
}
