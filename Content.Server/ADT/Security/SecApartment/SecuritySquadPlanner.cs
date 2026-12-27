using System.Linq;

namespace Content.Server.ADT.Security.SecApartment;

internal static class SecuritySquadPlanner
{
    internal sealed record Crew(uint Id, string Role, string Species);
    internal sealed record Squad(string NameKey, List<Crew> Members)
    {
        public uint Commander => Members[0].Id;
    }

    private const string Cadet = "SecurityCadet";
    private const string Officer = "SecurityOfficer";
    private const string Instructor = "ADTSeniorOfficer";
    private const string Detective = "Detective";

    private static int BrigPriority(string role) => role switch
    {
        "HeadOfSecurity" => 0,
        "Warden" => 1,
        "ADTCorrectionsOfficer" => 2,
        "Brigmedic" => 3,
        _ => 4,
    };

    public static List<Squad> Plan(IEnumerable<Crew> crew)
    {
        var ordered = crew.OrderBy(c => c.Id).ToList();
        var result = new List<Squad>();
        var brig = ordered.Where(c => BrigPriority(c.Role) < 4)
            .OrderBy(c => BrigPriority(c.Role)).ToList();
        if (brig.Count > 0)
            result.Add(new("security-squads-auto-brig", brig));

        var detectives = ordered.Where(c => c.Role == Detective).ToList();
        Squad? investigation = null;
        if (detectives.Count > 0)
        {
            investigation = new("security-squads-auto-detective", detectives.ToList());
            result.Add(investigation);
        }

        var instructors = ordered.Where(c => c.Role == Instructor).ToList();
        var cadets = ordered.Where(c => c.Role == Cadet).ToList();
        var officers = ordered.Where(c => c.Role == Officer).ToList();

        officers.AddRange(ordered.Where(c => BrigPriority(c.Role) == 4
            && c.Role != Detective && c.Role != Instructor && c.Role != Cadet && c.Role != Officer));

        if (instructors.Count > 0)
        {
            var training = instructors.Select(instructor =>
                new Squad("security-squads-auto-training", new() { instructor })).ToList();
            while (cadets.Count > 0)
            {
                var group = training.OrderBy(s => s.Members.Count)
                    .ThenByDescending(s => cadets.Any(c => SameSpecies(s.Members[0], c)))
                    .First();
                var index = cadets.FindIndex(c => SameSpecies(group.Members[0], c));
                if (index < 0)
                    index = 0;
                group.Members.Add(cadets[index]);
                cadets.RemoveAt(index);
            }

            result.AddRange(training);
        }

        var patrols = new List<Squad>();
        if (cadets.Count > 0)
        {
            var pairs = MatchCadets(officers, cadets, true);

            foreach (var officer in officers.ToArray())
            {
                if (!pairs.TryGetValue(officer.Id, out var partner))
                    continue;

                patrols.Add(new("security-squads-auto-patrol", new() { officer, partner }));
                officers.Remove(officer);
            }

            if (investigation != null)
            {
                pairs = MatchCadets(detectives, cadets, false);
                foreach (var detective in detectives)
                {
                    if (pairs.TryGetValue(detective.Id, out var partner))
                        investigation.Members.Add(partner);
                }
            }

            while (cadets.Count > 0 && patrols.Count > 0)
            {
                var cadet = cadets[0];
                cadets.RemoveAt(0);
                var squad = patrols.OrderBy(s => s.Members.Count)
                    .ThenByDescending(s => SameSpecies(s.Members[0], cadet))
                    .First();
                squad.Members.Add(cadet);
            }
        }

        Pair(officers, patrols, "security-squads-auto-patrol");
        result.AddRange(patrols);
        Pair(cadets, result, "security-squads-auto-cadets");
        return result;
    }

    private static bool SameSpecies(Crew first, Crew second)
        => first.Species.Length > 0 && first.Species == second.Species;

    private static Dictionary<uint, Crew> MatchCadets(List<Crew> mentors, List<Crew> cadets, bool preserveOfficerPairs)
    {
        var pairs = new Dictionary<uint, Crew>();
        foreach (var mentor in mentors)
        {
            var index = cadets.FindIndex(c => SameSpecies(mentor, c));
            if (index < 0)
                continue;

            pairs.Add(mentor.Id, cadets[index]);
            cadets.RemoveAt(index);
        }

        while (cadets.Count > 0 && pairs.Count < mentors.Count)
        {
            var available = mentors.Where(m => !pairs.ContainsKey(m.Id)).ToList();
            // Prefer an otherwise unpaired officer when no cadet has the same species.
            var mentor = preserveOfficerPairs
                ? available.GroupBy(m => m.Species).OrderByDescending(g => g.Key.Length == 0 || g.Count() % 2 != 0).First().First()
                : available[0];

            pairs.Add(mentor.Id, cadets[0]);
            cadets.RemoveAt(0);
        }

        return pairs;
    }

    private static void Pair(List<Crew> crew, List<Squad> result, string nameKey)
    {
        for (var i = 0; i < crew.Count; i++)
        {
            var first = crew[i];
            var index = crew.FindIndex(i + 1, c => SameSpecies(first, c));
            if (index < 0)
                continue;

            result.Add(new(nameKey, new() { first, crew[index] }));
            crew.RemoveAt(index);
            crew.RemoveAt(i);
            i--;
        }

        for (var i = 0; i < crew.Count; i += 2)
        {
            var members = new List<Crew> { crew[i] };
            if (i + 1 < crew.Count)
                members.Add(crew[i + 1]);

            result.Add(new(nameKey, members));
        }
    }
}
