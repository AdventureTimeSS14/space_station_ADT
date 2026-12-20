using Content.Server.Administration;
using Content.Shared.Administration;
using Content.Shared.ADT.Vampire.Components;
using Content.Shared.ADT.Vampire.Prototypes;
using Robust.Shared.Console;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Vampire;

[AdminCommand(AdminFlags.Admin)]
public sealed partial class VampireClassCommand : LocalizedEntityCommands
{
    [Dependency] private VampireSystem _vampire = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    public override string Command => "vampire_class";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 2)
        {
            shell.WriteError(Loc.GetString("cmd-vampire_class-error-args"));
            return;
        }

        if (!NetEntity.TryParse(args[0], out var netEntity) || !EntityManager.TryGetEntity(netEntity, out var uid))
        {
            shell.WriteError(Loc.GetString("cmd-vampire_class-error-target"));
            return;
        }

        if (!_proto.HasIndex<VampireClassPrototype>(args[1]))
        {
            shell.WriteError(Loc.GetString("cmd-vampire_class-error-class"));
            return;
        }

        if (!_vampire.SetClass(uid.Value, args[1]))
        {
            shell.WriteError(Loc.GetString("cmd-vampire_class-error-target"));
            return;
        }

        shell.WriteLine(Loc.GetString("cmd-vampire_class-success", ("entity", uid.Value), ("class", args[1])));
    }

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return args.Length switch
        {
            1 => CompletionResult.FromHintOptions(CompletionHelper.Components<VampireComponent>(args[0], EntityManager),
                Loc.GetString("cmd-vampire_class-hint-target")),
            2 => CompletionResult.FromHintOptions(CompletionHelper.PrototypeIDs<VampireClassPrototype>(proto: _proto),
                Loc.GetString("cmd-vampire_class-hint-class")),
            _ => CompletionResult.Empty
        };
    }
}

[AdminCommand(AdminFlags.Admin)]
public sealed partial class VampireVitaeCommand : LocalizedEntityCommands
{
    [Dependency] private VampireSystem _vampire = default!;

    public override string Command => "vampire_vitae";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 2)
        {
            shell.WriteError(Loc.GetString("cmd-vampire_vitae-error-args"));
            return;
        }

        if (!NetEntity.TryParse(args[0], out var netEntity)
            || !EntityManager.TryGetEntity(netEntity, out var uid)
            || !EntityManager.TryGetComponent<VampireComponent>(uid, out var vampire))
        {
            shell.WriteError(Loc.GetString("cmd-vampire_class-error-target"));
            return;
        }

        if (!int.TryParse(args[1], out var amount) || amount <= 0)
        {
            shell.WriteError(Loc.GetString("cmd-vampire_vitae-error-amount"));
            return;
        }

        _vampire.AddVitae((uid.Value, vampire), amount);
        _vampire.AddBlood((uid.Value, vampire), amount);
        shell.WriteLine(Loc.GetString("cmd-vampire_vitae-success", ("entity", uid.Value), ("amount", amount)));
    }

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return args.Length switch
        {
            1 => CompletionResult.FromHintOptions(CompletionHelper.Components<VampireComponent>(args[0], EntityManager),
                Loc.GetString("cmd-vampire_class-hint-target")),
            2 => CompletionResult.FromHintOptions(new[] { "50", "100", "200", "400", "800" },
                Loc.GetString("cmd-vampire_vitae-hint-amount")),
            _ => CompletionResult.Empty
        };
    }
}
