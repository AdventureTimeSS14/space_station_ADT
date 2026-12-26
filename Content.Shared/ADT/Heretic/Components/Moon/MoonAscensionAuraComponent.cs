using Content.Shared.Damage;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.ADT.Heretic.Components.Moon;

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class MoonAscensionAuraComponent : Component
{
    [DataField]
    public float Radius = 7f;

    [DataField]
    public float SanityDamage = 20f;

    [DataField]
    public float ConvertThreshold = 10f;

    [DataField]
    public TimeSpan TickInterval = TimeSpan.FromSeconds(2);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextTick;

    [DataField]
    public float HallucinationChance = 0.25f;

    [DataField]
    public TimeSpan ConfusionTime = TimeSpan.FromSeconds(2);

    [DataField]
    public TimeSpan BlindnessTime = TimeSpan.FromSeconds(5);

    [DataField]
    public EntProtoId ConfusionStatus = "MoonConfusedStatusEffect";

    [DataField]
    public float BlastRadius = 1f;

    [DataField]
    public DamageSpecifier MindShieldBlast = new();

    [DataField]
    public EntProtoId AuraEffect = "MoonAscensionAura";
}
