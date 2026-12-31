using Content.Shared.Damage;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.SpaceWhale;

[RegisterComponent]
public sealed partial class ADTSpaceWhaleSpitComponent : Component
{
    [DataField]
    public float Radius = 1.6f;

    [DataField]
    public DamageSpecifier Damage = new();

    [DataField]
    public float WallDamageFraction = 0.15f;

    [DataField]
    public float StructureDamageFraction = 0.3f;

    [DataField]
    public EntProtoId? SplashPrototype;

    [DataField]
    public EntProtoId? PoolPrototype;

    [DataField]
    public SoundSpecifier? SplashSound;

    [ViewVariables]
    public EntityUid? Whale;
}
