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
    public override string Description => "Сбросить выданный приговор на всех терминалах БКМ (чтобы игрок мог распечатать заново).";
    public override string Help => "fsi654_verdict_reset <all | ckey>";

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

            shell.WriteLine($"Сброшены все выданные приговоры на {terminals} терминал(ах).");
            return;
        }

        if (!_player.TryGetSessionByUsername(target, out var session))
        {
            shell.WriteError($"Игрок с ckey '{target}' не найден онлайн.");
            return;
        }

        var removed = 0;
        while (query.MoveNext(out _, out var comp))
        {
            if (comp.IssuedUsers.Remove(session.UserId))
                removed++;
            terminals++;
        }

        shell.WriteLine($"Сброшен приговор для {session.Name}: удалено из {removed}/{terminals} терминал(ов).");
    }

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        if (args.Length == 1)
            return CompletionResult.FromHintOptions(new[] { "all" }, "all или ckey игрока онлайн");

        return CompletionResult.Empty;
    }
}
