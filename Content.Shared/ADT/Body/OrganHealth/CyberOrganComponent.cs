using Content.Shared.Chemistry.Reagent;
using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Body.OrganHealth;

[RegisterComponent]
public sealed partial class CyberOrganComponent : Component
{
    [DataField]
    public float EmpFailureChance = 1f;

    [DataField]
    public TimeSpan DecayDuration = TimeSpan.FromMinutes(5);

    [DataField]
    public TimeSpan EffectCooldown = TimeSpan.FromSeconds(10);

    [DataField]
    public DamageSpecifier? EmpDamage;

    [DataField]
    public TimeSpan EmpJitter;

    [DataField]
    public bool EmpVomit;

    [DataField]
    public float EmpOrganDamageChance;

    [DataField]
    public float EmpOrganDamage;

    [DataField]
    public float StaminaCooldownMultiplier = 1f;

    [DataField]
    public float SelfRepairRate;

    [DataField]
    public float PoisonHealRate;

    [DataField]
    public float? ColdBreathTemperature;

    [DataField]
    public List<ProtoId<ReagentPrototype>> FilteredReagents = new();

    [DataField]
    public FixedPoint2 FilterRate = FixedPoint2.Zero;

    [ViewVariables]
    public bool Decaying;

    [ViewVariables]
    public TimeSpan NextEffect;

    [ViewVariables]
    public TimeSpan NextDecay;
}
