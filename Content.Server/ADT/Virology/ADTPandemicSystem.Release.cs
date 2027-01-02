using System.Linq;
using Content.Server.Station.Systems;
using Content.Shared.ADT.Virology.Components;
using Content.Shared.ADT.Virology.Pandemic;
using Content.Shared.ADT.Virology.Prototypes;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Popups;
using Content.Shared.Zombies;

namespace Content.Server.ADT.Virology;

public sealed partial class ADTPandemicSystem
{
    [Dependency] private BloodstreamSystem _bloodstream = default!;
    [Dependency] private StationSystem _station = default!;

    private bool StartRelease(Entity<ADTPandemicComponent> ent, EntityUid smoke, ADTDiseaseSerum serum)
    {
        if (_station.GetOwningStation(ent.Owner) is not { } station)
            return false;

        var disease = _proto.EnumeratePrototypes<ADTDiseasePrototype>().First(p => p.Serums.Contains(serum));

        var release = EnsureComp<ADTSerumReleaseComponent>(smoke);
        release.Station = station;
        release.Disease = disease.ID;
        release.Reagent = serum.Reagent;
        release.Dose = ent.Comp.DispersalDose / ent.Comp.DispersalDuration;
        release.NextDose = _timing.CurTime + release.Interval;

        foreach (var (uid, _) in GetReleaseTargets(release))
        {
            _popup.PopupEntity(Loc.GetString(ent.Comp.ReleaseMessage), uid, uid, PopupType.Medium);
        }

        return true;
    }

    private void UpdateReleases()
    {
        var query = EntityQueryEnumerator<ADTSerumReleaseComponent>();
        while (query.MoveNext(out _, out var release))
        {
            if (_timing.CurTime < release.NextDose)
                continue;

            release.NextDose += release.Interval;

            foreach (var target in GetReleaseTargets(release))
            {
                _bloodstream.TryAddToBloodstream(target.AsNullable(), new Solution(release.Reagent, release.Dose));
            }
        }
    }

    private List<Entity<BloodstreamComponent>> GetReleaseTargets(ADTSerumReleaseComponent release)
    {
        var targets = new List<Entity<BloodstreamComponent>>();
        var query = EntityQueryEnumerator<ADTDiseaseCarrierComponent, BloodstreamComponent>();
        while (query.MoveNext(out var uid, out _, out var bloodstream))
        {
            if (HasComp<IncurableZombieComponent>(uid) || !_disease.HasDisease(uid, release.Disease))
                continue;

            if (_station.GetOwningStation(uid) == release.Station)
                targets.Add((uid, bloodstream));
        }

        return targets;
    }
}
