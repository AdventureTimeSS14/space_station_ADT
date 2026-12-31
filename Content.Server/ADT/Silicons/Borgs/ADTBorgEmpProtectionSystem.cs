using Content.Shared.ADT.Silicons.Borgs.Components;
using Content.Shared.Emp;
using Content.Shared.Silicons.Borgs;
using Content.Shared.Silicons.Borgs.Components;

namespace Content.Server.ADT.Silicons.Borgs;

public sealed partial class ADTBorgEmpProtectionSystem : EntitySystem
{
    [Dependency] private SharedBorgSystem _borg = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTBorgEmpProtectionComponent, EmpPulseEvent>(OnEmpPulse);
        SubscribeLocalEvent<EmpDisabledComponent, ComponentStartup>(OnEmpDisabled);
        SubscribeLocalEvent<BorgChassisComponent, EmpDisabledRemovedEvent>(OnEmpEnabled);
    }

    private void OnEmpPulse(Entity<ADTBorgEmpProtectionComponent> ent, ref EmpPulseEvent args)
    {
        args.Disabled = true;
    }

    private void OnEmpDisabled(Entity<EmpDisabledComponent> ent, ref ComponentStartup args)
    {
        if (!TryComp<BorgChassisComponent>(ent.Owner, out var chassis)
            || !chassis.Active)
        {
            return;
        }

        _borg.DisableAllModules((ent.Owner, chassis));
    }

    private void OnEmpEnabled(Entity<BorgChassisComponent> ent, ref EmpDisabledRemovedEvent args)
    {
        if (TerminatingOrDeleted(ent))
            return;

        if (ent.Comp.Active)
            _borg.InstallAllModules(ent.AsNullable());
        else
            _borg.TryActivate(ent);
    }
}
