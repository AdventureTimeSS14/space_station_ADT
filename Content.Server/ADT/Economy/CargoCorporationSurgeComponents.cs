using Content.Shared.ADT.Cargo.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Economy;

[RegisterComponent]
public sealed partial class StationCorporationSurgeComponent : Component
{
    public Dictionary<ProtoId<CargoCorporationPrototype>, float> Multipliers = new();
}

[RegisterComponent]
public sealed partial class CargoCorporationSurgeRuleComponent : Component
{
    public EntityUid? Station;

    public ProtoId<CargoCorporationPrototype>? Corporation;

    public int Percent;

    public bool Expensive;

    [DataField]
    public float ExpensiveProbability = 0.5f;

    [DataField]
    public int ExpensiveMinPercent = 50;

    [DataField]
    public int ExpensiveMaxPercent = 100;

    [DataField]
    public int CheapMinPercent = 25;

    [DataField]
    public int CheapMaxPercent = 50;
}
