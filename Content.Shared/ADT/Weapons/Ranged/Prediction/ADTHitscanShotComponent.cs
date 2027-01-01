using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Weapons.Ranged.Prediction;

[RegisterComponent]
public sealed partial class ADTHitscanShotComponent : Component
{
    [ViewVariables]
    public ADTGunShotId? Shot;

    [ViewVariables]
    public EntityUid? Shooter;
}

[Serializable, NetSerializable]
public readonly record struct ADTGunShotId(NetEntity Gun, int Number, int Index);
