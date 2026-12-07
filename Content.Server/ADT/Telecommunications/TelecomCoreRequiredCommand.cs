using Content.Server.Administration;
using Content.Shared.Administration;
using Content.Shared.ADT.CCVar;
using Robust.Shared.Configuration;
using Robust.Shared.Console;

namespace Content.Server.ADT.Telecommunications;

[AdminCommand(AdminFlags.Admin)]
public sealed partial class TelecomCoreRequiredCommand : IConsoleCommand
{
    [Dependency] private IConfigurationManager _config = default!;

    public string Command => "telecom_core_required";
    public string Description => "Включает или выключает новую инфраструктуру связи и её исследование.";
    public string Help => "telecom_core_required [true|false]";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 0)
        {
            if (args.Length != 1 || !bool.TryParse(args[0], out var required))
            {
                shell.WriteError(Help);
                return;
            }

            _config.SetCVar(TelecomCCVars.InfrastructureRequired, required);
        }

        shell.WriteLine($"{TelecomCCVars.InfrastructureRequired.Name} = {_config.GetCVar(TelecomCCVars.InfrastructureRequired).ToString().ToLowerInvariant()}");
    }
}
