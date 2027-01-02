using Content.Shared.Damage;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Weapons.Ranged.Prediction;

[Serializable, NetSerializable]
public sealed class ADTShotHitEvent(
    ADTGunShotId shot,
    NetEntity target,
    EntProtoId ammo,
    DamageSpecifier? damage,
    NetCoordinates coordinates) : EntityEventArgs
{
    public readonly ADTGunShotId Shot = shot;
    public readonly NetEntity Target = target;
    public readonly EntProtoId Ammo = ammo;
    public readonly DamageSpecifier? Damage = damage;
    public readonly NetCoordinates Coordinates = coordinates;
}
