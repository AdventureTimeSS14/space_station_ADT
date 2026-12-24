using Content.Server.Antag;
using Content.Shared.ADT.FSI654;
using Content.Shared.GameTicking;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Robust.Server.Player;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.FSI654;

/// <summary>
/// Enforces strict ckey-only whitelist for FSI-654 WL jobs (no localhost/admin bypass)
/// and applies starting gang tattoos, briefings, and optional tattoo guns on spawn.
/// </summary>
public sealed class FSI654WhitelistSystem : EntitySystem
{
    [Dependency] private AntagSelectionSystem _antag = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedHandsSystem _hands = default!;

    public static readonly HashSet<ProtoId<JobPrototype>> AllWlJobs = new()
    {
        "FSI654WardenChiefJob",
        "FSI654DeputyChiefJob",
        "FSI654InvestigatorJob",
        "FSI654SeniorGuardJob",
        "FSI654ElysiumJob",
        "FSI654ElysiumLeaderJob",
        "FSI654SyndicateJob",
        "FSI654SyndicateLeaderJob",
        "FSI654LogistsJob",
        "FSI654LogistsLeaderJob",
    };

    /// <summary>
    /// Jobs currently locked to ckeys listed in fsi654_whitelist.yml.
    /// Can be toggled live via the fsi654_wl admin command.
    /// </summary>
    public static readonly HashSet<ProtoId<JobPrototype>> RestrictedJobs = new(AllWlJobs);

    public bool SetJobRestricted(ProtoId<JobPrototype> jobId, bool restricted)
    {
        if (!AllWlJobs.Contains(jobId))
            return false;

        if (restricted)
            return RestrictedJobs.Add(jobId);
        return RestrictedJobs.Remove(jobId);
    }

    /// <summary>
    /// Removes WL-locked FSI-654 jobs from players' priority copies before roundstart assignment
    /// so non-whitelisted players fall back cleanly to open roles instead of failing to spawn.
    /// </summary>
    public Dictionary<NetUserId, HumanoidCharacterProfile> FilterRoundstartProfiles(
        Dictionary<NetUserId, HumanoidCharacterProfile> profiles)
    {
        var result = new Dictionary<NetUserId, HumanoidCharacterProfile>(profiles.Count);
        foreach (var (userId, profile) in profiles)
        {
            if (!_player.TryGetSessionById(userId, out var session))
            {
                result[userId] = profile;
                continue;
            }

            var filteredPriorities = new Dictionary<ProtoId<JobPrototype>, JobPriority>(profile.JobPriorities.Count);
            var changed = false;
            foreach (var (jobId, priority) in profile.JobPriorities)
            {
                if (!IsAllowedForJob(session.Name, jobId))
                {
                    changed = true;
                    continue;
                }
                filteredPriorities[jobId] = priority;
            }

            result[userId] = changed ? profile.WithJobPriorities(filteredPriorities) : profile;
        }

        return result;
    }

    public void SetAllRestricted(bool restricted)
    {
        RestrictedJobs.Clear();
        if (restricted)
            RestrictedJobs.UnionWith(AllWlJobs);
    }

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnPlayerSpawnComplete);
    }

    public FSI654WhitelistEntry? FindEntry(string? ckey)
    {
        if (string.IsNullOrWhiteSpace(ckey))
            return null;

        foreach (var wl in _proto.EnumeratePrototypes<FSI654WhitelistPrototype>())
        {
            foreach (var entry in wl.Entries)
            {
                if (string.Equals(entry.Ckey, ckey, StringComparison.OrdinalIgnoreCase))
                    return entry;
            }
        }

        return null;
    }

    public bool IsJobRestricted(ProtoId<JobPrototype> jobId)
    {
        return RestrictedJobs.Contains(jobId);
    }

    public bool IsAllowedForJob(string? ckey, ProtoId<JobPrototype> jobId)
    {
        if (!RestrictedJobs.Contains(jobId))
            return true;

        if (string.IsNullOrWhiteSpace(ckey))
            return false;

        foreach (var wl in _proto.EnumeratePrototypes<FSI654WhitelistPrototype>())
        {
            foreach (var entry in wl.Entries)
            {
                if (string.Equals(entry.Ckey, ckey, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(entry.JobId, jobId.Id, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public void AddDisallowedJobs(string? ckey, HashSet<ProtoId<JobPrototype>> restrictedRoles)
    {
        foreach (var jobId in RestrictedJobs)
        {
            if (!IsAllowedForJob(ckey, jobId))
                restrictedRoles.Add(jobId);
        }
    }

    public string GetDeniedMessage(ProtoId<JobPrototype> jobId)
    {
        var deniedJobName = _proto.TryIndex(jobId, out var deniedJob)
            ? Loc.GetString(deniedJob.Name)
            : jobId.Id;
        return Loc.GetString("fsi654-whitelist-denied", ("job", deniedJobName));
    }

    private void OnPlayerSpawnComplete(PlayerSpawnCompleteEvent args)
    {
        var matched = FindEntry(args.Player.Name);
        if (matched == null)
            return;

        // Only apply FSI-654 perks when the player actually spawned on their assigned event job.
        if (!string.IsNullOrWhiteSpace(matched.JobId) &&
            !string.Equals(args.JobId, matched.JobId, StringComparison.OrdinalIgnoreCase))
            return;

        var mob = args.Mob;

        if (!string.IsNullOrWhiteSpace(matched.GangId))
        {
            var gangComp = EnsureComp<FSI654GangMemberComponent>(mob);
            gangComp.GangId = matched.GangId;
            gangComp.GangName = matched.GangName ?? matched.GangId;
            gangComp.IsLeader = matched.IsLeader;
            if (!string.IsNullOrWhiteSpace(matched.TattooDescription))
                gangComp.TattooDescription = matched.TattooDescription;
            Dirty(mob, gangComp);
        }

        if (!string.IsNullOrWhiteSpace(matched.Briefing))
        {
            var col = Color.TryFromHex(matched.ColorHex, out var parsed) ? parsed : Color.Red;
            _antag.SendBriefing(args.Player, matched.Briefing, col, null);
        }

        if (matched.GiveTattooGun && matched.TattooGunPrototype is { } gunProto)
        {
            var gun = Spawn(gunProto, Transform(mob).Coordinates);
            _hands.TryPickupAnyHand(mob, gun);
        }
    }
}
