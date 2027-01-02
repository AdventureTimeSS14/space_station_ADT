using System.Globalization;
using Content.Server.Administration;
using Content.Shared.ADT.Devil;
using Content.Shared.Administration;
using Robust.Shared.Console;

namespace Content.Server.ADT.Devil;

[AdminCommand(AdminFlags.Debug)]
public sealed partial class ADTDevilSetSoulsCommand : LocalizedEntityCommands
{
    [Dependency] private ADTDevilSystem _devil = default!;

    public override string Command => "devilsetsouls";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length is < 1 or > 2)
        {
            shell.WriteError(Help);
            return;
        }

        var target = shell.Player?.AttachedEntity;
        if (args.Length == 2 && (!NetEntity.TryParse(args[0], out var netEntity) || !EntityManager.TryGetEntity(netEntity, out target)))
        {
            shell.WriteError(Loc.GetString("shell-invalid-entity-id"));
            return;
        }

        if (target is not { } body)
        {
            shell.WriteError(Help);
            return;
        }

        if (!int.TryParse(args[^1], NumberStyles.None, CultureInfo.InvariantCulture, out var souls))
        {
            shell.WriteError(Loc.GetString("adt-devil-command-invalid-souls"));
            return;
        }

        if (_devil.SetSouls(body, souls))
            shell.WriteLine(Loc.GetString("adt-devil-command-resources", ("souls", souls)));
        else
            shell.WriteError(Loc.GetString("adt-devil-command-not-devil"));
    }

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return args.Length switch
        {
            1 => CompletionResult.FromHintOptions(CompletionHelper.Components<ADTDevilStatusComponent>(args[0], EntityManager),
                Loc.GetString("adt-devil-command-hint-target")),
            2 => CompletionResult.FromHint(Loc.GetString("adt-devil-command-hint-souls")),
            _ => CompletionResult.Empty,
        };
    }
}
