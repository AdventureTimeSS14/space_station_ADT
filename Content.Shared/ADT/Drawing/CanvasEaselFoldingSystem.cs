using Content.Shared.Construction.Components;
using Content.Shared.Construction.EntitySystems;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Foldable;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.UserInterface;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;

namespace Content.Shared.ADT.Drawing;

public sealed partial class CanvasEaselFoldingSystem : EntitySystem
{
    [Dependency] private AnchorableSystem _anchorable = default!;
    [Dependency] private FoldableSystem _foldable = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CanvasEaselComponent, FoldAttemptEvent>(OnFoldAttempt);
        SubscribeLocalEvent<CanvasEaselComponent, FoldedEvent>(OnFolded);
        SubscribeLocalEvent<CanvasEaselComponent, ContainerGettingInsertedAttemptEvent>(OnGettingInserted);
        SubscribeLocalEvent<CanvasEaselComponent, ItemSlotInsertAttemptEvent>(OnCanvasInsertAttempt);
        SubscribeLocalEvent<CanvasEaselComponent, ActivatableUIOpenAttemptEvent>(OnUiOpenAttempt);
        SubscribeLocalEvent<CanvasEaselComponent, AnchorAttemptEvent>(OnAnchorAttempt);
    }

    private void OnFoldAttempt(Entity<CanvasEaselComponent> ent, ref FoldAttemptEvent args)
    {
        if (Transform(ent).Anchored ||
            _itemSlots.GetItemOrNull(ent.Owner, ent.Comp.SlotId) != null ||
            !CanDeployFromContainer(ent))
        {
            args.Cancelled = true;
        }
    }

    private void OnFolded(Entity<CanvasEaselComponent> ent, ref FoldedEvent args)
    {
        if (LifeStage(ent) < EntityLifeStage.Initialized)
            return;

        if (args.IsFolded)
            _ui.CloseUi(ent.Owner, CanvasEaselUiKey.Key);
        else if (args.User is { } user && _hands.IsHolding(user, ent.Owner))
            _hands.TryDrop(user, ent.Owner, GetDeployCoordinates(ent, user));

        if (!TryComp<FixturesComponent>(ent, out var fixtures) ||
            !fixtures.Fixtures.TryGetValue(ent.Comp.FixtureId, out var fixture))
        {
            return;
        }

        var layer = args.IsFolded ? 0 : ent.Comp.UnfoldedLayer;
        _physics.SetCollisionLayer(ent, ent.Comp.FixtureId, fixture, layer, fixtures);
    }

    private void OnGettingInserted(Entity<CanvasEaselComponent> ent, ref ContainerGettingInsertedAttemptEvent args)
    {
        if (!IsFolded(ent))
            args.Cancel();
    }

    private void OnCanvasInsertAttempt(Entity<CanvasEaselComponent> ent, ref ItemSlotInsertAttemptEvent args)
    {
        if (IsFolded(ent))
            args.Cancelled = true;
    }

    private void OnUiOpenAttempt(Entity<CanvasEaselComponent> ent, ref ActivatableUIOpenAttemptEvent args)
    {
        if (IsFolded(ent))
            args.Cancel();
    }

    private void OnAnchorAttempt(Entity<CanvasEaselComponent> ent, ref AnchorAttemptEvent args)
    {
        if (IsFolded(ent))
            args.Cancel();
    }

    private bool IsFolded(EntityUid uid)
    {
        return TryComp<FoldableComponent>(uid, out var foldable) && _foldable.IsFolded(uid, foldable);
    }

    private bool CanDeployFromContainer(EntityUid uid)
    {
        if (!_container.TryGetContainingContainer((uid, null, null), out var container))
            return true;

        return _hands.IsHolding(container.Owner, uid, out var hand) &&
               _hands.CanDropHeld(container.Owner, hand) &&
               !_container.IsEntityInContainer(container.Owner);
    }

    private EntityCoordinates? GetDeployCoordinates(EntityUid uid, EntityUid user)
    {
        var xform = Transform(user);
        var front = xform.Coordinates.Offset(xform.LocalRotation.ToWorldVec());

        if (!TryComp<PhysicsComponent>(uid, out var body) || !_anchorable.TileFree(front, body))
            return null;

        return front;
    }
}
