using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Movement.Events;
using Robust.Shared.Network;

namespace Content.Shared.ADT.Bacteria;

public abstract class SharedBacteriaSystem : EntitySystem
{
    [Dependency] protected readonly SharedActionsSystem Actions = default!;
    [Dependency] private readonly INetManager _net = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BacteriaComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<BacteriaComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<BacteriaComponent, SpriteMoveEvent>(OnSpriteMove);
        SubscribeLocalEvent<BacteriaComponent, BacteriaTransformActionEvent>(OnTransformAction);
    }

    private void OnMapInit(Entity<BacteriaComponent> ent, ref MapInitEvent args)
    {
        if (!TryComp(ent.Owner, out ActionsComponent? actionsComp))
            return;

        Actions.AddAction(ent.Owner, ref ent.Comp.TransformActionEntity, ent.Comp.TransformAction, component: actionsComp);
        Dirty(ent);
    }

    private void OnShutdown(Entity<BacteriaComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.TransformActionEntity is { } transformAction)
        {
            if (TryComp<ActionComponent>(transformAction, out var transformActionComp) &&
                transformActionComp.AttachedEntity == ent.Owner)
            {
                Actions.RemoveAction(ent.Owner, (transformAction, transformActionComp));
            }

            if (_net.IsServer && Exists(transformAction))
                QueueDel(transformAction);

            ent.Comp.TransformActionEntity = null;
        }

        foreach (var action in ent.Comp.StoredMonsterActions)
        {
            if (TryComp<ActionComponent>(action, out var actionComp) &&
                actionComp.AttachedEntity == ent.Owner)
            {
                Actions.RemoveAction(ent.Owner, (action, actionComp));
            }

            if (_net.IsServer && Exists(action))
                QueueDel(action);
        }

        ent.Comp.StoredMonsterActions.Clear();
    }

    private void OnSpriteMove(Entity<BacteriaComponent> ent, ref SpriteMoveEvent args)
    {
        if (ent.Comp.IsMoving == args.IsMoving)
            return;

        ent.Comp.IsMoving = args.IsMoving;
        Dirty(ent);
        OnMovementUpdated(ent);
    }

    private void OnTransformAction(Entity<BacteriaComponent> ent, ref BacteriaTransformActionEvent args)
    {
        if (args.Handled)
            return;

        ent.Comp.Transformed = !ent.Comp.Transformed;
        Dirty(ent);
        Actions.SetToggled(args.Action.AsNullable(), ent.Comp.Transformed);
        OnTransformToggled(ent);
        args.Handled = true;
    }

    protected virtual void OnTransformToggled(Entity<BacteriaComponent> ent)
    {
    }

    protected virtual void OnMovementUpdated(Entity<BacteriaComponent> ent)
    {
    }
}
