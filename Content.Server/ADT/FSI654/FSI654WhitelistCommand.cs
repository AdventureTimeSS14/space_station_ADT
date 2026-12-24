using System.Linq;
using Content.Server.Administration;
using Content.Shared.Administration;
using Robust.Shared.Console;

namespace Content.Server.ADT.FSI654;

/// <summary>
/// Admin console command to inspect, unlock, or re-lock FSI-654 WL jobs live during the event.
/// Usage:
///   fsi654_wl list
///   fsi654_wl unlock <jobId>
///   fsi654_wl lock <jobId>
///   fsi654_wl unlockall
///   fsi654_wl lockall
/// </summary>
[AdminCommand(AdminFlags.Admin)]
public sealed class FSI654WhitelistCommand : LocalizedEntityCommands
{
    [Dependency] private FSI654WhitelistSystem _wl = default!;

    public override string Command => "fsi654_wl";
    public override string Description => "Управление вайтлистом ролей ФСИ № 654 (снять/вернуть ВЛ с любой роли).";
    public override string Help => "fsi654_wl <list | unlock <jobId> | lock <jobId> | unlockall | lockall>";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length == 0 || args[0].Equals("list", StringComparison.OrdinalIgnoreCase))
        {
            shell.WriteLine("Статус ВЛ ролей ФСИ № 654:");
            foreach (var jobId in FSI654WhitelistSystem.AllWlJobs)
            {
                var status = FSI654WhitelistSystem.RestrictedJobs.Contains(jobId) ? "LOCKED (только ВЛ)" : "OPEN (для всех)";
                shell.WriteLine($"  {jobId}: {status}");
            }
            return;
        }

        var action = args[0].ToLowerInvariant();
        switch (action)
        {
            case "unlockall":
                _wl.SetAllRestricted(false);
                shell.WriteLine("ВЛ снят со всех ролей ФСИ № 654.");
                return;

            case "lockall":
                _wl.SetAllRestricted(true);
                shell.WriteLine("ВЛ включён обратно на все 10 ролей ФСИ № 654.");
                return;

            case "unlock":
            case "lock":
                if (args.Length < 2)
                {
                    shell.WriteError($"Укажите ID роли. Пример: fsi654_wl {action} FSI654SeniorGuardJob");
                    return;
                }

                var targetJob = args[1];
                var shouldLock = action == "lock";
                _wl.SetJobRestricted(targetJob, shouldLock);
                shell.WriteLine(shouldLock
                    ? $"ВЛ включён для роли {targetJob}."
                    : $"ВЛ снят с роли {targetJob} — теперь доступна всем.");
                return;

            default:
                shell.WriteError(Help);
                return;
        }
    }

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        if (args.Length == 1)
        {
            return CompletionResult.FromHintOptions(
                new[] { "list", "unlock", "lock", "unlockall", "lockall" },
                "действие");
        }

        if (args.Length == 2 &&
            (args[0].Equals("unlock", StringComparison.OrdinalIgnoreCase) ||
             args[0].Equals("lock", StringComparison.OrdinalIgnoreCase)))
        {
            return CompletionResult.FromHintOptions(
                FSI654WhitelistSystem.AllWlJobs.Select(j => j.Id),
                "ID роли");
        }

        return CompletionResult.Empty;
    }
}
