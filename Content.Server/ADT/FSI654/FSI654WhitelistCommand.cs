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
    public override string Description => Loc.GetString("fsi654-cmd-wl-desc");
    public override string Help => Loc.GetString("fsi654-cmd-wl-help");

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length == 0 || args[0].Equals("list", StringComparison.OrdinalIgnoreCase))
        {
            shell.WriteLine(Loc.GetString("fsi654-cmd-wl-header"));
            foreach (var jobId in FSI654WhitelistSystem.AllWlJobs)
            {
                var status = FSI654WhitelistSystem.RestrictedJobs.Contains(jobId)
                    ? Loc.GetString("fsi654-cmd-wl-status-locked")
                    : Loc.GetString("fsi654-cmd-wl-status-open");
                shell.WriteLine($"  {jobId}: {status}");
            }
            return;
        }

        var action = args[0].ToLowerInvariant();
        switch (action)
        {
            case "unlockall":
                _wl.SetAllRestricted(false);
                shell.WriteLine(Loc.GetString("fsi654-cmd-wl-unlocked-all"));
                return;

            case "lockall":
                _wl.SetAllRestricted(true);
                shell.WriteLine(Loc.GetString("fsi654-cmd-wl-locked-all"));
                return;

            case "unlock":
            case "lock":
                if (args.Length < 2)
                {
                    shell.WriteError(Loc.GetString("fsi654-cmd-wl-missing-job", ("action", action)));
                    return;
                }

                var targetJob = args[1];
                if (!FSI654WhitelistSystem.AllWlJobs.Contains(targetJob))
                {
                    shell.WriteError(Loc.GetString("fsi654-cmd-wl-unknown-job", ("job", targetJob)));
                    return;
                }

                var shouldLock = action == "lock";
                _wl.SetJobRestricted(targetJob, shouldLock);
                shell.WriteLine(Loc.GetString(
                    shouldLock ? "fsi654-cmd-wl-locked" : "fsi654-cmd-wl-unlocked",
                    ("job", targetJob)));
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
                Loc.GetString("fsi654-cmd-wl-hint-action"));
        }

        if (args.Length == 2 &&
            (args[0].Equals("unlock", StringComparison.OrdinalIgnoreCase) ||
             args[0].Equals("lock", StringComparison.OrdinalIgnoreCase)))
        {
            return CompletionResult.FromHintOptions(
                FSI654WhitelistSystem.AllWlJobs.Select(j => j.Id),
                Loc.GetString("fsi654-cmd-wl-hint-job"));
        }

        return CompletionResult.Empty;
    }
}
