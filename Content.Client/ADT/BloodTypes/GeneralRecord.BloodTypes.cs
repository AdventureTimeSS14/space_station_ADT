using Content.Shared.ADT.BloodTypes;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.StationRecords;
using Robust.Shared.Prototypes;

namespace Content.Client.StationRecords;

public sealed partial class GeneralRecord
{
    private void SetBloodType(GeneralStationRecord record, IPrototypeManager prototypes)
    {
        if (record.Profile.GetBloodType(prototypes) is not { } bloodType || !prototypes.TryIndex(bloodType, out var type))
            return;

        if (!prototypes.TryIndex<SpeciesPrototype>(record.Species, out var species) ||
            !prototypes.TryIndex(species.Prototype, out var mob) ||
            !mob.HasComp<ADTBloodTypeComponent>(_ent.ComponentFactory))
            return;

        BloodType.Visible = true;
        BloodType.SetMessage(
            Loc.GetString("general-station-record-console-record-blood-type", ("type", type.Name)),
            defaultColor: Color.White);
    }
}
