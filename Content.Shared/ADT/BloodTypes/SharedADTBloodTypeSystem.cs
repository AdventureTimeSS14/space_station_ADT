using System.Linq;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Preferences;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.BloodTypes;

public abstract class SharedADTBloodTypeSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _proto = default!;

    public virtual void ApplyProfile(EntityUid uid, HumanoidCharacterProfile profile)
    {
    }

    public static ADTBloodTypeData? GetData(ReagentId reagent)
    {
        return reagent.Data?.OfType<ADTBloodTypeData>().FirstOrDefault();
    }

    public ADTBloodTypeData? GetBloodType(EntityUid uid)
    {
        if (!TryComp<ADTBloodTypeComponent>(uid, out var comp) || comp.BloodType is not { } bloodType)
            return null;

        return new ADTBloodTypeData
        {
            BloodType = bloodType,
            Species = comp.Species,
        };
    }

    public bool IsCompatible(ADTBloodTypeComponent recipient, ADTBloodTypeData donor)
    {
        if (donor.Species != recipient.Species || recipient.BloodType is not { } own)
            return false;

        return _proto.TryIndex(own, out var type) && type.Accepts.Contains(donor.BloodType);
    }

    public string GetDescription(ADTBloodTypeData data)
    {
        if (!_proto.TryIndex(data.BloodType, out var type) || !_proto.TryIndex(data.Species, out var species))
            return Loc.GetString("adt-blood-type-unknown");

        return Loc.GetString("adt-blood-type-description",
            ("type", type.Name),
            ("species", Loc.GetString(species.Name)));
    }
}
