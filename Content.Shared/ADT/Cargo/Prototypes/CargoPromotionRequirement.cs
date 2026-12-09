using Content.Shared.Body;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Contraband;
using Content.Shared.FixedPoint;
using Content.Shared.Whitelist;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Cargo.Prototypes;

[ImplicitDataDefinitionForInheritors]
public abstract partial class CargoPromotionRequirement;

public sealed partial class CargoPromotionAll : CargoPromotionRequirement
{
    [DataField(required: true)]
    public List<CargoPromotionRequirement> Requirements = new();
}

public sealed partial class CargoPromotionAny : CargoPromotionRequirement
{
    [DataField(required: true)]
    public List<CargoPromotionRequirement> Requirements = new();
}

public sealed partial class CargoPromotionItems : CargoPromotionRequirement
{
    [DataField]
    public int Amount = 1;

    [DataField]
    public HashSet<EntProtoId> Prototypes = new();

    [DataField]
    public EntityWhitelist? Whitelist;

    [DataField]
    public EntityWhitelist? Blacklist;
}

public sealed partial class CargoPromotionReagent : CargoPromotionRequirement
{
    [DataField(required: true)]
    public ProtoId<ReagentPrototype> Reagent;

    [DataField(required: true)]
    public FixedPoint2 Amount;
}

public sealed partial class CargoPromotionContraband : CargoPromotionRequirement
{
    [DataField]
    public int Amount = 1;

    [DataField(required: true)]
    public HashSet<ProtoId<ContrabandSeverityPrototype>> Severities = new();
}

public sealed partial class CargoPromotionOrgans : CargoPromotionRequirement
{
    [DataField(required: true)]
    public HashSet<ProtoId<OrganCategoryPrototype>> Categories = new();

    [DataField]
    public int Amount = 5;

    [DataField]
    public EntProtoId OrganicPrototype = "OrganBaseOrganic";

    [DataField]
    public HashSet<EntProtoId> ExcludedPrototypes = new();
}

public sealed partial class CargoPromotionContracts : CargoPromotionRequirement
{
    [DataField(required: true)]
    public int Amount;

    [DataField]
    public HashSet<ProtoId<CargoCorporationPrototype>> ExcludedCorporations = new();
}
