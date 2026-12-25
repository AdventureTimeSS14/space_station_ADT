using Content.Shared.Actions;
using Content.Shared.ADT.Movement.Components;
using Content.Shared.Alert;
using Content.Shared.Item;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Events;
using Content.Shared.Movement.Systems;
using Content.Shared.PowerCell;

namespace Content.Server.ADT.Movement.Systems;

public sealed class ADTBorgJetpackSystem : EntitySystem
{
    [Dependency] private SharedJetpackSystem _jetpack = default!;
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private ActionContainerSystem _actionContainer = default!;
    [Dependency] private PowerCellSystem _powerCell = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTBorgJetpackComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<ADTBorgJetpackComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<ADTBorgJetpackComponent, ADTBorgJetpackToggleAlertEvent>(OnAlertToggle);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<ADTBorgJetpackComponent, JetpackComponent>();
        while (query.MoveNext(out var uid, out var borgJetpack, out var jetpack))
        {
            if (borgJetpack.PendingToggleActionCleanup)
            {
                borgJetpack.PendingToggleActionCleanup = false;
                TryRemoveToggleAction((uid, jetpack));
            }

            if (!HasComp<ActiveJetpackComponent>(uid))
                continue;

            if (borgJetpack.EnergyCost > 0f && !_powerCell.TryUseCharge(uid, borgJetpack.EnergyCost * frameTime))
                _jetpack.SetEnabled(uid, jetpack, false, uid);
        }
    }

    private void OnStartup(Entity<ADTBorgJetpackComponent> ent, ref ComponentStartup args)
    {
        ent.Comp.PendingToggleActionCleanup = true;

        if (ent.Comp.Alert is not { } alert)
            return;

        EnsureComp<AlertsComponent>(ent.Owner);
        _alerts.ShowAlert(ent.Owner, alert);
    }

    private void OnShutdown(Entity<ADTBorgJetpackComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.Alert is { } alert)
            _alerts.ClearAlert(ent.Owner, alert);

        if (!TryComp<JetpackComponent>(ent.Owner, out var jetpack))
            return;

        _jetpack.SetEnabled(ent.Owner, jetpack, false, jetpack.JetpackUser);
        TryRemoveToggleAction((ent.Owner, jetpack));
    }

    private void OnAlertToggle(Entity<ADTBorgJetpackComponent> ent, ref ADTBorgJetpackToggleAlertEvent args)
    {
        args.Handled = true;
        RaiseLocalEvent(ent.Owner, new ToggleJetpackEvent { Performer = ent.Owner });
    }

    private void TryRemoveToggleAction(Entity<JetpackComponent> ent)
    {
        if (HasComp<ItemComponent>(ent.Owner))
            return;

        if (ent.Comp.ToggleActionEntity is not { } action || !Exists(action))
            return;

        _actionContainer.RemoveAction(action);
        QueueDel(action);
        ent.Comp.ToggleActionEntity = null;
        Dirty(ent);
    }
}
