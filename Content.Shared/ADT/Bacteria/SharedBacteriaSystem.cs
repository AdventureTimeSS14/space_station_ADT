using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Movement.Events;

namespace Content.Shared.ADT.Bacteria;

public abstract class SharedBacteriaSystem : EntitySystem
{
    [Dependency] protected readonly SharedActionsSystem Actions = default!;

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
        Actions.RemoveAction(ent.Owner, ent.Comp.TransformActionEntity);

        foreach (var action in ent.Comp.StoredMonsterActions)
        {
            Actions.RemoveAction(ent.Owner, action);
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
