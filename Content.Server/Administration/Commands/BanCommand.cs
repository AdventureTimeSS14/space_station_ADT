using System.Linq;
using Content.Server.Administration.Managers;
using Content.Server.ADT.Discord;
using Content.Server.ADT.Discord.Bans;
using Content.Server.ADT.Discord.Bans.PayloadGenerators;
using Content.Server.Database;
using Content.Shared.Administration;
using Content.Shared.CCVar;
using Content.Shared.Database;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Console;

namespace Content.Server.Administration.Commands;

[AdminCommand(AdminFlags.Ban)]
public sealed partial class BanCommand : LocalizedCommands
{

    [Dependency] private IPlayerLocator _locator = default!;
    [Dependency] private IBanManager _bans = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private ILogManager _logManager = default!;
    [Dependency] private IDiscordBanInfoSender _discordBanInfoSender = default!;
    [Dependency] private IServerDbManager _dbManager = default!;
    [Dependency] private IAdminManager _adminManager = default!;

    public override string Command => "ban";

    public override async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        string target;
        string reason;
        uint minutes;
        bool banIp = false;
        bool banHwid = true;

        if (!Enum.TryParse(_cfg.GetCVar(CCVars.ServerBanDefaultSeverity), out NoteSeverity severity))
        {
            _logManager.GetSawmill("admin.server_ban")
                .Warning("Server ban severity could not be parsed from config! Defaulting to high.");
            severity = NoteSeverity.High;
        }

        switch (args.Length)
        {
            case 2:
                target = args[0];
                reason = args[1];
                minutes = 0;
                break;
            case 3:
                target = args[0];
                reason = args[1];

                if (!uint.TryParse(args[2], out minutes))
                {
                    shell.WriteLine(Loc.GetString("cmd-ban-invalid-minutes", ("minutes", args[2])));
                    shell.WriteLine(Help);
                    return;
                }

                break;
            case 4:
                target = args[0];
                reason = args[1];

                if (!uint.TryParse(args[2], out minutes))
                {
                    shell.WriteLine(Loc.GetString("cmd-ban-invalid-minutes", ("minutes", args[2])));
                    shell.WriteLine(Help);
                    return;
                }

                if (!TryParseBoolFlag(args[3], out banIp))
                {
                    shell.WriteLine("Неверный параметр бана по IP. Укажи 0 или 1.");
                    shell.WriteLine(Help);
                    return;
                }

                break;
            case 5:
                target = args[0];
                reason = args[1];

                if (!uint.TryParse(args[2], out minutes))
                {
                    shell.WriteLine(Loc.GetString("cmd-ban-invalid-minutes", ("minutes", args[2])));
                    shell.WriteLine(Help);
                    return;
                }

                if (!TryParseBoolFlag(args[3], out banIp))
                {
                    shell.WriteLine(Loc.GetString("cmd-ban-invalid-banIp"));
                    shell.WriteLine(Help);
                    return;
                }

                if (!TryParseBoolFlag(args[4], out banHwid))
                {
                    shell.WriteLine(Loc.GetString("cmd-ban-invalid-banHwid"));
                    shell.WriteLine(Help);
                    return;
                }

                break;
            case 6:
                target = args[0];
                reason = args[1];

                if (!uint.TryParse(args[2], out minutes))
                {
                    shell.WriteLine(Loc.GetString("cmd-ban-invalid-minutes", ("minutes", args[2])));
                    shell.WriteLine(Help);
                    return;
                }

                if (!TryParseBoolFlag(args[3], out banIp))
                {
                    shell.WriteLine(Loc.GetString("cmd-ban-invalid-banIp"));
                    shell.WriteLine(Help);
                    return;
                }

                if (!TryParseBoolFlag(args[4], out banHwid))
                {
                    shell.WriteLine(Loc.GetString("cmd-ban-invalid-banHwid"));
                    shell.WriteLine(Help);
                    return;
                }

                if (!Enum.TryParse(args[5], ignoreCase: true, out severity))
                {
                    shell.WriteLine(Loc.GetString("cmd-ban-invalid-severity", ("severity", args[5])));
                    shell.WriteLine(Help);
                    return;
                }

                break;
            default:
                shell.WriteLine(Loc.GetString("cmd-ban-invalid-arguments"));
                shell.WriteLine(Help);
                return;
        }

        var located = await _locator.LookupIdByNameOrIdAsync(target);
        var player = shell.Player;

        if (located == null)
        {
            shell.WriteError(Loc.GetString("cmd-ban-player"));
            return;
        }

        var targetUid = located.UserId;
        var targetHWid = located.LastHWId;

        // ADT-Tweak-Start: Пользователя с флагом Permission не забанить
        var dbData = await _dbManager.GetAdminDataForAsync(targetUid);
        if (dbData != null && dbData.AdminRank != null)
        {
            var targetPermissionsFlag = AdminFlagsHelper.NamesToFlags(dbData.AdminRank.Flags.Select(p => p.Flag));
            if ((targetPermissionsFlag & AdminFlags.Permissions) == AdminFlags.Permissions)
                return;
        }
        // ADT-Tweak-End

        var banInfo = new CreateServerBanInfo(reason);
        banInfo.WithBanningAdmin(player?.UserId);
        banInfo.AddUser(targetUid, target);

        // ADT-Tweak-Start: Бан по Ip или Hwid
        if (banHwid && targetHWid != null)
            banInfo.AddHWId(targetHWid);
        if (banIp && located.LastAddress != null)
        {
            var address = located.LastAddress;
            if (address.IsIPv4MappedToIPv6)
                address = address.MapToIPv4();

            var mask = address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6 ? 64 : 32;
            banInfo.AddAddressRange((address, mask));
        }
        // ADT-Tweak-End

        if (minutes > 0)
            banInfo.WithMinutes(minutes);
        banInfo.WithSeverity(severity);

        _bans.CreateServerBan(banInfo);

        //Start-ADT-Tweak: логи банов для диса
        var discordBanInfo = new BanInfo
        {
            Source = banInfo,
            Target = located.Username,
            Player = player,
            Minutes = minutes,
            Reason = reason,
            Severity = severity,
            Expires = minutes > 0 ? DateTimeOffset.Now + TimeSpan.FromMinutes(minutes) : null
        };

        await _discordBanInfoSender.SendBanInfoAsync<ServerBanPayloadGenerator>(discordBanInfo);
        //End-ADT-Tweak
    }

    //Start-ADT-Tweak: парсер для 0 или 1 из консоли
    private static bool TryParseBoolFlag(string arg, out bool value)
    {
        if (arg == "1")
        {
            value = true;
            return true;
        }

        if (arg == "0")
        {
            value = false;
            return true;
        }

        value = false;
        return false;
    }
    //End-ADT-Tweak

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        if (args.Length == 1)
        {
            var options = _playerManager.Sessions.Select(c => c.Name).OrderBy(c => c).ToArray();
            return CompletionResult.FromHintOptions(options, LocalizationManager.GetString("cmd-ban-hint"));
        }

        if (args.Length == 2)
            return CompletionResult.FromHint(LocalizationManager.GetString("cmd-ban-hint-reason"));

        if (args.Length == 3)
        {
            var durations = new CompletionOption[]
            {
                new("0", LocalizationManager.GetString("cmd-ban-hint-duration-1")),
                new("1440", LocalizationManager.GetString("cmd-ban-hint-duration-2")),
                new("4320", LocalizationManager.GetString("cmd-ban-hint-duration-3")),
                new("10080", LocalizationManager.GetString("cmd-ban-hint-duration-4")),
                new("20160", LocalizationManager.GetString("cmd-ban-hint-duration-5")),
                new("43800", LocalizationManager.GetString("cmd-ban-hint-duration-6")),
            };

            return CompletionResult.FromHintOptions(durations, LocalizationManager.GetString("cmd-ban-hint-duration"));
        }

        if (args.Length == 4)
        {
            var ipOptions = new CompletionOption[]
            {
                new("0", LocalizationManager.GetString("cmd-ban-hint-banIp-0")),
                new("1", LocalizationManager.GetString("cmd-ban-hint-banIp-1"))
            };

            return CompletionResult.FromHintOptions(ipOptions, LocalizationManager.GetString("cmd-ban-hint-hwidOption"));
        }

        if (args.Length == 5)
        {
            var hwidOptions = new CompletionOption[]
            {
                new("0", LocalizationManager.GetString("cmd-ban-hint-banHwid-0")),
                new("1", LocalizationManager.GetString("cmd-ban-hint-banHwid-1")),
            };

            return CompletionResult.FromHintOptions(hwidOptions, LocalizationManager.GetString("cmd-ban-hint-ipOption"));
        }

        if (args.Length == 6)
        {
            var severities = new CompletionOption[]
            {
                new("none", Loc.GetString("admin-note-editor-severity-none")),
                new("minor", Loc.GetString("admin-note-editor-severity-low")),
                new("medium", Loc.GetString("admin-note-editor-severity-medium")),
                new("high", Loc.GetString("admin-note-editor-severity-high")),
            };

            return CompletionResult.FromHintOptions(severities, Loc.GetString("cmd-ban-hint-severity"));
        }

        return CompletionResult.Empty;
    }
}