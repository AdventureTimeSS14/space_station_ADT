using Content.Server.Administration;
using Content.Shared.Administration;
using Content.Shared.ADT.FSI654;
using Robust.Server.Player;
using Robust.Shared.Console;

namespace Content.Server.ADT.FSI654;

/// <summary>
/// Admin command to reset issued verdicts on all CMBVerdictTerminal entities.
/// Usage:
///   fsi654_verdict_reset all
///   fsi654_verdict_reset <ckey>
/// </summary>
[AdminCommand(AdminFlags.Admin)]
public sealed class FSI654VerdictCommand : LocalizedEntityCommands
{
    [Dependency] private IPlayerManager _player = default!;

    public override string Command => "fsi654_verdict_reset";
    public override string Description => Loc.GetString("fsi654-cmd-verdict-desc");
    public override string Help => Loc.GetString("fsi654-cmd-verdict-help");

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length < 1)
        {
            shell.WriteError(Help);
            return;
        }

        var target = args[0];
        var query = EntityManager.EntityQueryEnumerator<CMBVerdictTerminalComponent>();
        var terminals = 0;

        if (target.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            while (query.MoveNext(out _, out var comp))
            {
                comp.IssuedUsers.Clear();
                comp.IssuedEntities.Clear();
                terminals++;
            }

            shell.WriteLine(Loc.GetString("fsi654-cmd-verdict-reset-all", ("terminals", terminals)));
            return;
        }

        if (!_player.TryGetSessionByUsername(target, out var session))
        {
            shell.WriteError(Loc.GetString("fsi654-cmd-verdict-not-found", ("target", target)));
            return;
        }

        var removed = 0;
        while (query.MoveNext(out _, out var comp))
        {
            if (comp.IssuedUsers.Remove(session.UserId))
                removed++;
            terminals++;
        }

        shell.WriteLine(Loc.GetString("fsi654-cmd-verdict-reset-user",
            ("player", session.Name),
            ("removed", removed),
            ("terminals", terminals)));
    }

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        if (args.Length == 1)
            return CompletionResult.FromHintOptions(new[] { "all" }, Loc.GetString("fsi654-cmd-verdict-hint"));

        return CompletionResult.Empty;
    }
}
