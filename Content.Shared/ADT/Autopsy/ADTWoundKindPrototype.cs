using Content.Shared.Damage.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Autopsy;

[Prototype("adtWoundKind")]
public sealed partial class ADTWoundKindPrototype : IPrototype
{
    [ViewVariables]
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public ADTWoundSource Source;

    [DataField]
    public List<ProtoId<DamageTypePrototype>> DamageTypes = new();

    [DataField]
    public int Priority;

    [DataField]
    public bool ShowHits = true;

    [DataField]
    public int VariantCount;

    [DataField]
    public LocId VariantsLabel = "adt-autopsy-variants-weapon";

    [DataField]
    public List<EntProtoId> Variants = new();

    [DataField]
    public bool SpeciesVariants;

    [DataField]
    public Dictionary<EntProtoId, LocId> NameOverrides = new();
}

public enum ADTWoundSource : byte
{
    Melee,
    Ranged,
    Unarmed,
    Creature,
    Explosion,
    Environment,
}
