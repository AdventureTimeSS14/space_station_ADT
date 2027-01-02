using Content.Shared.Antag;
using Content.Shared.Doors;
using Content.Shared.Interaction;
using Content.Shared.Maps;
using Content.Shared.Mobs.Components;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Content.Shared.Standing;
using Content.Shared.StatusIcon.Components;
using Content.Shared.Stunnable;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Physics.Events;
using Robust.Shared.Player;

namespace Content.Shared.ADT.Cult;

public abstract partial class SharedADTCultSystem : EntitySystem
{
    [Dependency] protected SharedPopupSystem Popup = default!;
    [Dependency] protected SharedStunSystem Stun = default!;
    [Dependency] private StandingStateSystem _standing = default!;
    [Dependency] private TurfSystem _turf = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTCultistComponent, ComponentGetStateAttemptEvent>(OnGetStateAttempt);
        SubscribeLocalEvent<ADTCultistComponent, ComponentStartup>(OnCultistStartup);
        SubscribeLocalEvent<ADTCultistComponent, PlayerAttachedEvent>(OnCultistAttached);
        SubscribeLocalEvent<ADTCultistComponent, GetStatusIconsEvent>(OnGetIcons);
        SubscribeLocalEvent<ADTCultPlacementComponent, BeforeRangedInteractEvent>(OnPlacementInteract);
        SubscribeLocalEvent<ADTCultDoorComponent, BeforeDoorOpenedEvent>(OnBeforeDoorOpened);
        SubscribeLocalEvent<ADTCultWeaponComponent, AttemptMeleeEvent>(OnAttemptMelee);
        SubscribeLocalEvent<ADTCultWallPassComponent, PreventCollideEvent>(OnWallPassCollide);
    }

    public bool IsCultist(EntityUid uid)
    {
        return HasComp<ADTCultistComponent>(uid);
    }

    private void OnPlacementInteract(Entity<ADTCultPlacementComponent> ent, ref BeforeRangedInteractEvent args)
    {
        if (args.Handled || !IsCultist(args.User))
            return;

        args.Handled = true;

        if (args.CanReach)
            PlaceBuilding(ent, args.User, args.ClickLocation);
    }

    protected virtual void PlaceBuilding(Entity<ADTCultPlacementComponent> ent, EntityUid user, EntityCoordinates coordinates)
    {
    }

    public bool CanPlaceBuilding(ADTCultProductPrototype product, EntityCoordinates coordinates, out TileRef tile)
    {
        tile = default;
        if (_turf.GetTileRef(coordinates) is not { } found || _turf.IsSpace(found))
            return false;

        tile = found;
        if (product.Entity == null)
            return true;

        if (_turf.IsTileBlocked(tile, CollisionGroup.Impassable | CollisionGroup.MidImpassable))
            return false;

        foreach (var uid in _turf.GetEntitiesInTile(coordinates, LookupFlags.Dynamic))
        {
            if (HasComp<MobStateComponent>(uid)
                && !_standing.IsDown(uid)
                && _turf.GetTileRef(Transform(uid).Coordinates) == tile)
                return false;
        }

        return true;
    }

    private void OnGetStateAttempt(Entity<ADTCultistComponent> ent, ref ComponentGetStateAttemptEvent args)
    {
        if (args.Player?.AttachedEntity is not { } player)
            return;

        args.Cancelled = !HasComp<ADTCultistComponent>(player) && !HasComp<ShowAntagIconsComponent>(player);
    }

    private void OnCultistStartup(Entity<ADTCultistComponent> ent, ref ComponentStartup args)
    {
        DirtyCultists();
    }

    private void OnCultistAttached(Entity<ADTCultistComponent> ent, ref PlayerAttachedEvent args)
    {
        DirtyCultists();
    }

    private void DirtyCultists()
    {
        var query = AllEntityQuery<ADTCultistComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            Dirty(uid, comp);
        }
    }

    private void OnGetIcons(Entity<ADTCultistComponent> ent, ref GetStatusIconsEvent args)
    {
        if (ProtoMan.Resolve(ent.Comp.Leader ? ent.Comp.LeaderIcon : ent.Comp.MemberIcon, out var icon))
            args.StatusIcons.Add(icon);
    }

    private void OnBeforeDoorOpened(Entity<ADTCultDoorComponent> ent, ref BeforeDoorOpenedEvent args)
    {
        if (args.User is not { } user || !IsCultist(user))
            args.Cancel();
    }

    private void OnAttemptMelee(Entity<ADTCultWeaponComponent> ent, ref AttemptMeleeEvent args)
    {
        if (IsCultist(args.User))
            return;

        args.Cancelled = true;
        PunishWielder(ent, args.User);
    }

    protected virtual void PunishWielder(Entity<ADTCultWeaponComponent> ent, EntityUid user)
    {
    }

    private void OnWallPassCollide(Entity<ADTCultWallPassComponent> ent, ref PreventCollideEvent args)
    {
        if (HasComp<ADTCultBarrierComponent>(args.OtherEntity))
            args.Cancelled = true;
    }
}
