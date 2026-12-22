using System.Numerics;
using Content.Shared.Climbing.Components;
using Content.Shared.DragDrop;
using Content.Shared.Storage;
using Content.Shared.Storage.Components;
using Content.Shared.Storage.EntitySystems;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Timing;

namespace Content.Shared.ADT.Storage;

public sealed class ADTLockerClimberSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedEntityStorageSystem _storage = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<EntityStorageComponent, GetVerbsEvent<AlternativeVerb>>(OnGetVerbs);
        SubscribeLocalEvent<EntityStorageComponent, CanDropTargetEvent>(OnCanDrop);
        SubscribeLocalEvent<EntityStorageComponent, DragDropTargetEvent>(OnDragDrop);
    }

    private void OnGetVerbs(Entity<EntityStorageComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || !CanClimbInto(args.User, ent))
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("adt-locker-climber-verb"),
            Priority = -1,
            Act = () => TryClimbInto(user, ent),
        });
    }

    private void OnCanDrop(Entity<EntityStorageComponent> ent, ref CanDropTargetEvent args)
    {
        if (args.Handled || args.User != args.Dragged || HasComp<ClimbableComponent>(ent) || !CanClimbInto(args.User, ent))
            return;

        args.CanDrop = true;
        args.Handled = true;
    }

    private void OnDragDrop(Entity<EntityStorageComponent> ent, ref DragDropTargetEvent args)
    {
        if (args.Handled || args.User != args.Dragged || HasComp<ClimbableComponent>(ent))
            return;

        args.Handled = TryClimbInto(args.User, ent);
    }

    private bool CanClimbInto(EntityUid user, Entity<EntityStorageComponent> ent)
    {
        return HasComp<ADTLockerClimberComponent>(user)
            && ent.Comp.EnteringOffset == Vector2.Zero
            && !_container.IsEntityInContainer(user)
            && _storage.CanOpen(user, ent, true, ent.Comp)
            && _storage.CanInsert(user, ent, ent.Comp);
    }

    private bool TryClimbInto(EntityUid user, Entity<EntityStorageComponent> ent)
    {
        if (!CanClimbInto(user, ent))
            return false;

        ent.Comp.NextInternalOpenAttempt = _timing.CurTime + ent.Comp.InternalOpenAttemptDelay;
        Dirty(ent);

        if (ent.Comp.Open)
        {
            if (!_storage.CanClose(ent, user, true))
                return false;

            _transform.DropNextTo(user, ent.Owner);
            if (!_storage.TryCloseStorage(ent, user))
                return false;

            if (ent.Comp.Contents.Contains(user))
                return true;

            _storage.OpenStorage(ent.Owner, user);
            return false;
        }

        if (!_storage.Insert(user, ent, ent.Comp))
            return false;

        _appearance.SetData(ent, StorageVisuals.HasContents, true);
        _audio.PlayPredicted(ent.Comp.CloseSound, ent, user);

        var ev = new StorageAfterCloseEvent(user);
        RaiseLocalEvent(ent, ref ev);
        return true;
    }
}
