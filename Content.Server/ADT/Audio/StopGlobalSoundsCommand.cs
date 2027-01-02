using System.Linq;
using Content.Server.Audio;
using Content.Shared.Administration;
using Robust.Server.Player;
using Robust.Shared.Console;
using Robust.Shared.Player;
using Content.Server.Administration.Logs;
using Content.Shared.Database;
using Content.Server.Administration;

namespace Content.Server.ADT.Audio;

[AdminCommand(AdminFlags.Fun)]
public sealed partial class StopGlobalSoundsCommand : IConsoleCommand
{
    [Dependency] private IEntityManager _entManager = default!;
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private IAdminLogManager _adminLogger = default!;

    public string Command => "stopglobalsounds";
    public string Description => Loc.GetString("stop-global-sounds-command-description");
    public string Help => Loc.GetString("stop-global-sounds-command-help");

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        Filter filter;
        float duration = 0f;

        if (args.Length > 0)
            float.TryParse(args[0], out duration);

        if (args.Length <= 1)
        {
            filter = Filter.Empty().AddAllPlayers(_playerManager);
        }
        else
        {
            filter = Filter.Empty();

            for (var i = 1; i < args.Length; i++)
            {
                var username = args[i];

                if (!_playerManager.TryGetSessionByUsername(username, out var session))
                {
                    shell.WriteError(Loc.GetString("play-global-sound-command-player-not-found", ("username", username)));
                    continue;
                }

                filter.AddPlayer(session);
            }
        }

        _entManager.System<ServerGlobalSoundSystem>().StopAdminGlobal(filter, duration);

        _adminLogger.Add(
            LogType.AdminMessage,
            LogImpact.Low,
            $"[АДМИНАБУЗ] {shell.Player?.Name} used the command 'stopglobalsounds'."
        );
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        if (args.Length == 1)
            return CompletionResult.FromHint("Fade duration");

        if (args.Length > 1)
        {
            var options = _playerManager.Sessions.Select<ICommonSession, string>(c => c.Name);
            return CompletionResult.FromHintOptions(
                options,
                Loc.GetString("play-global-sound-command-arg-usern", ("user", args.Length - 1)));
        }

        return CompletionResult.Empty;
    }
}
