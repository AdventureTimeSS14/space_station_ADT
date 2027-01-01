using System.Linq;
using Content.Shared.Roles;
using Content.Shared.StationRecords;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Security.SecApartment;

public sealed partial class SecuritySquadsSystem
{
    private sealed record SquadPlan(LocId Name, List<uint> Members);

    private static List<SquadPlan> PlanSquads(SecuritySquadsComponent squads, List<(uint Id, GeneralStationRecord Record)> crew)
    {
        var brig = GetMembers(crew, squads.BrigRoles);
        var detectives = GetMembers(crew, squads.DetectiveRoles);
        var instructors = GetMembers(crew, squads.InstructorRoles);
        var cadets = new Queue<uint>(GetMembers(crew, squads.CadetRoles));
        var officers = new Queue<uint>(crew.Select(c => c.Id)
            .Except(brig)
            .Except(detectives)
            .Except(instructors)
            .Except(cadets)
            .Order());

        var result = new List<SquadPlan>();
        if (brig.Count > 0)
            result.Add(new SquadPlan("security-squads-auto-brig", brig));

        if (detectives.Count > 0)
            result.Add(new SquadPlan("security-squads-auto-detective", detectives));

        var training = instructors.Select(i => CreatePlan("security-squads-auto-training", i)).ToList();
        SpreadMembers(cadets, training);
        result.AddRange(training);

        var patrols = new List<SquadPlan>();
        while (officers.TryDequeue(out var officer))
        {
            var patrol = CreatePlan("security-squads-auto-patrol", officer);
            if (cadets.TryDequeue(out var partner) || officers.TryDequeue(out partner))
                patrol.Members.Add(partner);

            patrols.Add(patrol);
        }

        SpreadMembers(cadets, patrols);
        result.AddRange(patrols);

        while (cadets.TryDequeue(out var cadet))
        {
            var pair = CreatePlan("security-squads-auto-cadets", cadet);
            if (cadets.TryDequeue(out var partner))
                pair.Members.Add(partner);

            result.Add(pair);
        }

        MergeExcessSquads(result, squads.NumberIcons.Count);
        return result;
    }

    private static List<uint> GetMembers(List<(uint Id, GeneralStationRecord Record)> crew, List<ProtoId<JobPrototype>> roles)
    {
        return crew.Where(c => roles.Contains(c.Record.JobPrototype))
            .OrderBy(c => roles.IndexOf(c.Record.JobPrototype))
            .ThenBy(c => c.Id)
            .Select(c => c.Id)
            .ToList();
    }

    private static SquadPlan CreatePlan(LocId name, uint commander)
    {
        return new SquadPlan(name, new List<uint> { commander });
    }

    private static void SpreadMembers(Queue<uint> members, List<SquadPlan> plans)
    {
        if (plans.Count == 0)
            return;

        for (var i = 0; members.TryDequeue(out var member); i++)
        {
            plans[i % plans.Count].Members.Add(member);
        }
    }

    private static void MergeExcessSquads(List<SquadPlan> plans, int limit)
    {
        while (plans.Count > limit)
        {
            var excess = plans[^1];
            plans.RemoveAt(plans.Count - 1);
            var target = plans.Where(p => p.Name == excess.Name).MinBy(p => p.Members.Count)
                ?? plans.MinBy(p => p.Members.Count);
            target?.Members.AddRange(excess.Members);
        }
    }
}
