using Content.Shared.Damage;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Training;

[Prototype]
public sealed partial class StrengthLevelPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public int Level;

    [DataField]
    public ProtoId<StrengthLevelPrototype>? Next;

    [DataField]
    public ProtoId<StrengthLevelPrototype>? Previous;

    [DataField]
    public float PointsToNext;

    [DataField]
    public LocId? Examine;

    [DataField]
    public DamageModifierSet? MeleeDamage;

    [DataField]
    public float PullDensityMultiplier = 1f;

    [DataField]
    public float BreakoutTimeMultiplier = 1f;

    [DataField]
    public float HungerMultiplier = 1f;

    [DataField]
    public float StaminaThresholdMultiplier = 1f;

    [DataField]
    public float GrabEscapeMultiplier = 1f;
}
