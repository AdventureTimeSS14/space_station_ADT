using Content.Shared.ADT.Weapons.Ranged.Prediction;
using Content.Shared.Damage;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client.ADT.Weapons.Ranged.Prediction;

public sealed class ADTPredictedHit(ADTGunShotId shot, EntityUid target, EntProtoId ammo, EntityUid? shooter, EntityCoordinates coordinates)
{
    public readonly ADTGunShotId Shot = shot;
    public readonly EntityUid Target = target;
    public readonly EntProtoId Ammo = ammo;
    public readonly EntityUid? Shooter = shooter;
    public readonly EntityCoordinates Coordinates = coordinates;

    public DamageSpecifier Damage = new();
    public bool IgnoreResistances;
    public bool AppliesDamage;
    public GameTick? Tick;
    public GameTick AppliedOver;
}
