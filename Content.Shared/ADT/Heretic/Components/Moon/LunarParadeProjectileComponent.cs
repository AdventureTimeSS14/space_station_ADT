using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Heretic.Components.Moon;

[RegisterComponent]
public sealed partial class LunarParadeProjectileComponent : Component
{
    [DataField]
    public int Bounces;

    [DataField]
    public int MaxBounces = 40;

    [DataField]
    public HashSet<EntityUid> Hit = new();

    [DataField]
    public EntProtoId Status = "MoonParadeStatusEffect";

    [DataField]
    public TimeSpan StatusTime = TimeSpan.FromSeconds(20);

    [DataField]
    public float SanityDamage = 20f;

    [DataField]
    public float LeashDistance = 1f;

    [DataField]
    public float PullSpeedPerTile = 4f;

    [DataField]
    public float MaxPullSpeed = 6f;
}
