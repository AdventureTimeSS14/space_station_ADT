using Content.Shared.Chemistry.Reagent;
using Content.Shared.Damage.Prototypes;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared.ADT.Autopsy;

[RegisterComponent]
public sealed partial class ADTWoundRecordComponent : Component
{
    [ViewVariables]
    public Dictionary<string, ADTWoundRecord> Wounds = new();

    [ViewVariables]
    public Dictionary<ProtoId<ReagentPrototype>, TimeSpan> ReagentTraces = new();

    [ViewVariables]
    public TimeSpan? TimeOfDeath;

    [ViewVariables]
    public ADTPendingHit? PendingHit;
}

public sealed class ADTWoundRecord
{
    [ViewVariables]
    public ProtoId<ADTWoundKindPrototype> Kind;

    [ViewVariables]
    public string Weapon = string.Empty;

    [ViewVariables]
    public int Hits;

    [ViewVariables]
    public FixedPoint2 TotalDamage;

    [ViewVariables]
    public TimeSpan LastHit;

    [ViewVariables]
    public Dictionary<ProtoId<DamageTypePrototype>, FixedPoint2> DamageByType = new();

    [ViewVariables]
    public List<string>? Variants;
}

public readonly record struct ADTPendingHit(ADTWoundSource Source, EntityUid? Weapon, EntityUid? Origin, GameTick Tick);
