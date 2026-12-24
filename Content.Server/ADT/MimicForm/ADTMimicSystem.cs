using System.Linq;
using Content.Server.Polymorph.Components;
using Content.Server.Polymorph.Systems;
using Content.Shared.Actions;
using Content.Shared.ADT.MimicForm;
using Content.Shared.Body;
using Content.Shared.Destructible;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory;
using Content.Shared.Mobs;
using Robust.Server.GameStates;
using Robust.Shared.Timing;

namespace Content.Server.ADT.MimicForm;

public sealed partial class ADTMimicSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private PolymorphSystem _polymorph = default!;
    [Dependency] private PvsOverrideSystem _pvsOverride = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedHandsSystem _hands = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTMimicComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<ADTMimicComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<ADTMimicComponent, ADTMimicTransformActionEvent>(OnTransform);

        SubscribeLocalEvent<ADTMimicFormComponent, ComponentShutdown>(OnFormShutdown);
        SubscribeLocalEvent<ADTMimicFormComponent, ADTMimicRevertActionEvent>(OnRevert);
        SubscribeLocalEvent<ADTMimicFormComponent, MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<ADTMimicFormComponent, DestructionEventArgs>(OnDestruction);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = _timing.CurTime;
        var query = EntityQueryEnumerator<ADTMimicFormComponent>();
        while (query.MoveNext(out var uid, out var form))
        {
            if (form.RevertTime is not { } revertTime || curTime < revertTime)
                continue;

            form.RevertTime = curTime + form.TransformDuration;
            _polymorph.Revert(uid);
        }
    }

    private void OnMapInit(Entity<ADTMimicComponent> ent, ref MapInitEvent args)
    {
        _actions.AddAction(ent.Owner, ref ent.Comp.ActionEntity, ent.Comp.Action);
    }

    private void OnShutdown(Entity<ADTMimicComponent> ent, ref ComponentShutdown args)
    {
        _actions.RemoveAction(ent.Owner, ent.Comp.ActionEntity);
    }

    private void OnTransform(Entity<ADTMimicComponent> ent, ref ADTMimicTransformActionEvent args)
    {
        if (args.Handled || HasComp<PolymorphedEntityComponent>(ent))
            return;

        foreach (var held in _hands.EnumerateHeld(ent.Owner).ToArray())
        {
            _hands.TryDrop(ent.Owner, held, checkActionBlocker: false);
        }

        if (_polymorph.PolymorphEntity(ent.Owner, ent.Comp.Polymorph) is not { } child)
            return;

        args.Handled = true;

        if (!TryComp<ADTMimicFormComponent>(child, out var form))
            return;

        form.Source = ent.Owner;
        ShareAppearance((child, form), ent.Owner);
        SetPhase((child, form), ADTMimicFormPhase.Transform);
    }

    private void OnRevert(Entity<ADTMimicFormComponent> ent, ref ADTMimicRevertActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = StartRevert(ent);
    }

    private void OnMobStateChanged(Entity<ADTMimicFormComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState == MobState.Dead)
            StartRevert(ent);
    }

    private void OnDestruction(Entity<ADTMimicFormComponent> ent, ref DestructionEventArgs args)
    {
        if (HasComp<PolymorphedEntityComponent>(ent))
            _polymorph.Revert(ent.Owner);
    }

    private void OnFormShutdown(Entity<ADTMimicFormComponent> ent, ref ComponentShutdown args)
    {
        foreach (var uid in ent.Comp.Overrides)
        {
            _pvsOverride.RemoveForceSend(uid);
        }

        ent.Comp.Overrides.Clear();
    }

    private bool StartRevert(Entity<ADTMimicFormComponent> ent)
    {
        if (ent.Comp.RevertTime != null || !HasComp<PolymorphedEntityComponent>(ent))
            return false;

        ent.Comp.RevertTime = _timing.CurTime + ent.Comp.TransformDuration;
        SetPhase(ent, ADTMimicFormPhase.Revert);
        return true;
    }

    private void SetPhase(Entity<ADTMimicFormComponent> ent, ADTMimicFormPhase phase)
    {
        ent.Comp.Phase = phase;
        ent.Comp.PhaseStart = _timing.CurTime;
        Dirty(ent);
    }

    private void ShareAppearance(Entity<ADTMimicFormComponent> ent, EntityUid source)
    {
        AddOverride(ent, source);

        if (_inventory.TryGetContainerSlotEnumerator(source, out var slots))
        {
            while (slots.NextItem(out var item))
            {
                AddOverride(ent, item);
            }
        }

        if (!TryComp<BodyComponent>(source, out var body) || body.Organs is not { } organs)
            return;

        foreach (var organ in organs.ContainedEntities)
        {
            AddOverride(ent, organ);
        }
    }

    private void AddOverride(Entity<ADTMimicFormComponent> ent, EntityUid uid)
    {
        ent.Comp.Overrides.Add(uid);
        _pvsOverride.AddForceSend(uid);
    }
}
