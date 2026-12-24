using System.Linq;
using Content.Shared.ADT.BloodTypes;
using Content.Shared.ADT.Virology;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry.Reagent;

namespace Content.Shared.Body.Systems;

public sealed partial class BloodstreamSystem
{
    [Dependency] private readonly SharedADTBloodTypeSystem _bloodType = default!;

    private void AddBloodTypeData(EntityUid uid, List<ReagentData> data)
    {
        if (_bloodType.GetBloodType(uid) is { } bloodType)
            data.Add(bloodType);
    }

    public void RefreshBloodData(Entity<BloodstreamComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp, logMissing: false))
            return;

        var virus = ent.Comp.BloodData?.OfType<ADTVirusData>().FirstOrDefault();
        var data = NewEntityBloodData(ent);
        if (virus != null)
            data.Add(virus.Clone());

        SetBloodDataVirology((ent.Owner, ent.Comp), data, replaceForeign: true);

        if (virus != null)
            return;

        ent.Comp.BloodData = null;
        DirtyField(ent.Owner, ent.Comp, nameof(BloodstreamComponent.BloodData));
    }
}
