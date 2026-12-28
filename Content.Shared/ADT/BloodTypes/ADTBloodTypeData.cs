using Content.Shared.Chemistry.Reagent;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.BloodTypes;

[ImplicitDataDefinitionForInheritors, Serializable, NetSerializable]
public sealed partial class ADTBloodTypeData : ReagentData
{
    [DataField(required: true)]
    public ProtoId<ADTBloodTypePrototype> BloodType;

    [DataField(required: true)]
    public ProtoId<ADTBloodSpeciesPrototype> Species;

    public override ReagentData Clone()
    {
        return new ADTBloodTypeData
        {
            BloodType = BloodType,
            Species = Species,
        };
    }

    public override bool Equals(ReagentData? other)
    {
        return other is ADTBloodTypeData data && data.BloodType == BloodType && data.Species == Species;
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(BloodType, Species);
    }
}
