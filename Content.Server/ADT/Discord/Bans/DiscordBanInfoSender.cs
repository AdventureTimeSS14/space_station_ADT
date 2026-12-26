using System.Linq;
using System.Threading.Tasks;
using Content.Server.Discord;
using Content.Server.GameTicking;
using Content.Shared.CCVar;
using Content.Shared.ADT.CCVar;
using Content.Shared.Roles;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Discord.Bans;

public sealed class DiscordBanInfoSender : IDiscordBanInfoSender
{
    [Dependency] private IEntitySystemManager _entitySystemManager = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IPrototypeManager _protoManager = default!;
    [Dependency] private DiscordWebhook _discord = default!;

    public async Task SendBanInfoAsync<TGenerator>(BanInfo info)
        where TGenerator : IDiscordBanPayloadGenerator, new()
    {
        var webhookUrl = _cfg.GetCVar(ADTCCVars.DiscordBansWebhook);

        if (string.IsNullOrEmpty(webhookUrl))
            return;

        if (await _discord.GetWebhook(webhookUrl) is not { } webhookData)
            return;

        if (await info.Source.GetSavedId() is not { } banId)
            return;

        info.BanId = banId.ToString();
        info.ServerName = _cfg.GetCVar(CCVars.GameHostName);
        info.Round = GetRoundName();
        FillJobs(info);
        FillAntags(info);

        var identifier = webhookData.ToIdentifier();

        var payload = new TGenerator().Generate(info);

        await _discord.CreateMessage(identifier, payload);
    }

    private string GetRoundName()
    {
        var gameTicker = _entitySystemManager.GetEntitySystem<GameTicker>();

        return gameTicker.RunLevel switch
        {
            GameRunLevel.PreRoundLobby => gameTicker.RoundId == 0
                ? Loc.GetString("discord-ban-round-lobby-restart")
                : Loc.GetString("discord-ban-round-lobby", ("round", (gameTicker.RoundId + 1).ToString())),
            GameRunLevel.InRound => Loc.GetString("discord-ban-round-in-round", ("round", gameTicker.RoundId.ToString())),
            GameRunLevel.PostRound => Loc.GetString("discord-ban-round-post-round", ("round", gameTicker.RoundId.ToString())),
            _ => throw new ArgumentOutOfRangeException(nameof(gameTicker.RunLevel),
                $"{gameTicker.RunLevel} was not matched."),
        };
    }

    private void FillJobs(BanInfo info)
    {
        var jobs = info.Roles
            .Where(role => _protoManager.HasIndex<JobPrototype>(role))
            .ToHashSet();

        if (jobs.Count == 0)
            return;

        var remaining = new HashSet<string>(jobs);
        var departments = _protoManager.EnumeratePrototypes<DepartmentPrototype>()
            .OrderByDescending(department => department.Primary)
            .ThenByDescending(department => department.Roles.Count)
            .ThenBy(department => department.ID);

        foreach (var department in departments)
        {
            if (!department.Roles.All(role => jobs.Contains(role.Id)))
                continue;

            if (!department.Roles.Any(role => remaining.Contains(role.Id)))
                continue;

            remaining.ExceptWith(department.Roles.Select(role => role.Id));
            info.Departments.Add(Loc.GetString(department.Name));
        }

        info.Jobs = remaining
            .Select(role => _protoManager.Index<JobPrototype>(role).LocalizedName)
            .Distinct()
            .Order()
            .ToList();
    }

    private void FillAntags(BanInfo info)
    {
        var antags = info.Roles
            .Where(role => _protoManager.HasIndex<AntagPrototype>(role))
            .ToHashSet();

        if (antags.Count == 0)
            return;

        info.AllAntags = _protoManager.EnumeratePrototypes<AntagPrototype>()
            .All(antag => antags.Contains(antag.ID));

        info.Antags = antags
            .Select(role => Loc.GetString(_protoManager.Index<AntagPrototype>(role).Name))
            .Distinct()
            .Order()
            .ToList();
    }
}
