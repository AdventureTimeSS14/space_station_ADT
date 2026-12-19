using System.Text;
using Content.Server.Discord;

namespace Content.Server.ADT.Discord.Bans.PayloadGenerators;

public abstract class BanPayloadGenerator : IDiscordBanPayloadGenerator
{
    private const int MaxReasonLength = 1024;

    protected abstract int Color { get; }

    protected abstract string GetUsername(BanInfo info);

    protected abstract string GetHeader(BanInfo info);

    public WebhookPayload Generate(BanInfo info)
    {
        var embed = new WebhookEmbed
        {
            Color = Color,
            Description = GenerateBanDescription(info),
            Footer = new WebhookEmbedFooter
            {
                Text = $"{info.ServerName} ({info.Round})",
            },
        };

        return new WebhookPayload
        {
            Username = GetUsername(info),
            Embeds = new List<WebhookEmbed>
            {
                embed,
            },
        };
    }

    private string GenerateBanDescription(BanInfo info)
    {
        var builder = new StringBuilder();

        builder.AppendLine(GetHeader(info));
        builder.AppendLine(string.IsNullOrEmpty(info.Target)
            ? Loc.GetString("discord-ban-target-unknown")
            : Loc.GetString("discord-ban-target", ("target", info.Target)));

        var reason = info.Reason.Length > MaxReasonLength
            ? info.Reason[..MaxReasonLength] + "..."
            : info.Reason;
        builder.AppendLine(Loc.GetString("discord-ban-reason", ("reason", reason)));

        AppendRoles(builder, info);

        builder.AppendLine(Loc.GetString("discord-ban-severity", ("severity", info.Severity.ToString())));
        AppendTime(builder, info);

        var adminName = info.AdminName ?? info.Player?.Name;
        builder.AppendLine(string.IsNullOrEmpty(adminName)
            ? Loc.GetString("discord-ban-submitted-by-system")
            : Loc.GetString("discord-ban-submitted-by", ("name", adminName)));

        return builder.ToString();
    }

    private static void AppendRoles(StringBuilder builder, BanInfo info)
    {
        if (info.Departments.Count > 0)
        {
            builder.AppendLine(Loc.GetString("discord-ban-departments",
                ("count", info.Departments.Count),
                ("list", string.Join(", ", info.Departments))));
        }

        if (info.Jobs.Count > 0)
        {
            builder.AppendLine(Loc.GetString("discord-ban-jobs",
                ("count", info.Jobs.Count),
                ("list", string.Join(", ", info.Jobs))));
        }

        if (info.AllAntags)
            builder.AppendLine(Loc.GetString("discord-ban-antags-all"));
        else if (info.Antags.Count > 0)
            builder.AppendLine(Loc.GetString("discord-ban-antags", ("list", string.Join(", ", info.Antags))));
    }

    private static void AppendTime(StringBuilder builder, BanInfo info)
    {
        var banTime = info.BanTime.ToUnixTimeSeconds();

        if (info.Minutes == 0 || info.Expires is not { } expires)
        {
            builder.AppendLine(Loc.GetString("discord-ban-permanent"));
            builder.AppendLine(Loc.GetString("discord-ban-date", ("date", $"<t:{banTime}:f>")));
            return;
        }

        var duration = TimeSpan.FromMinutes(info.Minutes);
        var expireTime = expires.ToUnixTimeSeconds();

        builder.AppendLine(Loc.GetString("discord-ban-duration",
            ("days", duration.Days.ToString()),
            ("hours", duration.Hours.ToString()),
            ("minutes", duration.Minutes.ToString())));
        builder.AppendLine(Loc.GetString("discord-ban-date", ("date", $"<t:{banTime}:f>")));
        builder.AppendLine(Loc.GetString("discord-ban-unban-date",
            ("expires", $"<t:{expireTime}:f> (<t:{expireTime}:R>)")));
    }
}
