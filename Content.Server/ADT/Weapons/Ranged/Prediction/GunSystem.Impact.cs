using Content.Server.ADT.Weapons.Ranged.Prediction;

namespace Content.Server.Weapons.Ranged.Systems;

public sealed partial class GunSystem
{
    [Dependency] private ADTGunLagCompensationSystem _lagCompensation = default!;

    [ViewVariables]
    public EntityUid? ImpactSoundExcluded;
}
