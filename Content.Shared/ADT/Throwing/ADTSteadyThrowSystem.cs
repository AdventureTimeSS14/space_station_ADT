using Content.Shared.Actions;
using Content.Shared.Popups;

namespace Content.Shared.ADT.Throwing;

public sealed class ADTSteadyThrowSystem : EntitySystem
{
    [Dependency] private readonly SharedActionsSystem _actions = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTSteadyThrowComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<ADTSteadyThrowComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<ADTSteadyThrowComponent, ADTToggleSteadyThrowEvent>(OnToggle);
    }

    private void OnStartup(Entity<ADTSteadyThrowComponent> ent, ref ComponentStartup args)
    {
        _actions.AddAction(ent, ref ent.Comp.ActionEntity, ent.Comp.Action);
        _actions.SetToggled(ent.Comp.ActionEntity, ent.Comp.Enabled);
    }

    private void OnShutdown(Entity<ADTSteadyThrowComponent> ent, ref ComponentShutdown args)
    {
        _actions.RemoveAction(ent.Comp.ActionEntity);
    }

    private void OnToggle(Entity<ADTSteadyThrowComponent> ent, ref ADTToggleSteadyThrowEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        ent.Comp.Enabled = !ent.Comp.Enabled;
        Dirty(ent);

        _actions.SetToggled(ent.Comp.ActionEntity, ent.Comp.Enabled);
        _popup.PopupClient(
            Loc.GetString(ent.Comp.Enabled ? "adt-steady-throw-on" : "adt-steady-throw-off"),
            ent,
            ent);
    }
}
