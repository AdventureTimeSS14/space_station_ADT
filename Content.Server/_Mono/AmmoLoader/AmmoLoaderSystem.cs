using System.Linq;
using Content.Server.Weapons.Ranged.Systems;
using Content.Shared._Lua.AmmoLoader;
using Content.Shared._Mono.AmmoLoader;
using Content.Server._Mono.SpaceArtillery.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Weapons.Ranged;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Server.Power.EntitySystems;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server._Mono.AmmoLoader;

public sealed partial class AmmoLoaderSystem : EntitySystem
{
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private GunSystem _gun = default!;
    [Dependency] private ItemSlotsSystem _slots = default!;
    [Dependency] private PowerReceiverSystem _power = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AmmoLoaderComponent, ComponentInit>(OnComponentInit);
        SubscribeLocalEvent<AmmoLoaderComponent, AfterInteractUsingEvent>(OnAfterInteractUsing);
    }

    private void OnComponentInit(Entity<AmmoLoaderComponent> ent, ref ComponentInit args)
    {
        ent.Comp.Container = _containers.EnsureContainer<Container>(ent, AmmoLoaderComponent.ContainerId);
    }

    private void OnAfterInteractUsing(Entity<AmmoLoaderComponent> ent, ref AfterInteractUsingEvent args)
    {
        if (args.Handled || !args.CanReach || !IsAmmunition(args.Used))
            return;

        if (AmmoLoaderCapacity.GetStoredAmmoUnitCount(EntityManager, ent.Comp) +
            AmmoLoaderCapacity.GetStoredAmmoUnitCount(EntityManager, args.Used) > ent.Comp.MaxCapacity)
        {
            _popup.PopupEntity(Loc.GetString("ammo-loader-insert-fail"), ent, args.User);
            args.Handled = true;
            return;
        }

        if (_containers.Insert(args.Used, ent.Comp.Container))
        {
            _popup.PopupEntity(Loc.GetString("ammo-loader-insert-success"), ent, args.User);
            args.Handled = true;
        }
    }

    // LuaM Start
    public bool IsAmmunition(EntityUid item)
    {
        return !HasComp<GunComponent>(item) &&
               (HasComp<BallisticAmmoProviderComponent>(item) ||
                HasComp<AmmoComponent>(item) ||
                HasComp<CartridgeAmmoComponent>(item));
    }

    private bool IsLinked(Entity<AmmoLoaderComponent> loader, EntityUid turret)
    {
        if (TerminatingOrDeleted(turret) || !HasComp<SpaceArtilleryComponent>(turret) ||
            !HasComp<GunComponent>(turret) || HasComp<BatteryAmmoProviderComponent>(turret))
            return false;

        var gun = Transform(turret);
        var machine = Transform(loader);
        return machine.Anchored && gun.Anchored && machine.GridUid is { } grid && gun.GridUid == grid &&
               (GetMagazineSlot(turret) != null || HasComp<BallisticAmmoProviderComponent>(turret));
    }

    private ItemSlot? GetMagazineSlot(EntityUid turret)
    {
        return HasComp<MagazineAmmoProviderComponent>(turret) && TryComp<ItemSlotsComponent>(turret, out var slots)
            ? slots.Slots.GetValueOrDefault("gun_magazine")
            : null;
    }

    public List<AmmoLoaderLinkedTurret> GetLinkedArtillery(Entity<AmmoLoaderComponent> loader)
    {
        var result = new List<AmmoLoaderLinkedTurret>();
        var query = EntityQueryEnumerator<SpaceArtilleryComponent>();
        while (query.MoveNext(out var turret, out _))
        {
            if (!IsLinked(loader, turret) || MetaData(turret).EntityPrototype is not { } prototype)
                continue;

            var slot = GetMagazineSlot(turret);
            var source = slot?.Item ?? turret;
            EntProtoId? loaded = slot?.Item is { } mag ? MetaData(mag).EntityPrototype?.ID : null;
            var count = 0;
            var capacity = 0;
            if (TryComp<BallisticAmmoProviderComponent>(source, out var ammo))
            {
                capacity = ammo.Capacity;
                count = slot != null && ammo.InfiniteUnspawned ? capacity : ammo.Count;
                if (slot == null && count > 0)
                    loaded = ammo.Entities.Count > 0 ? MetaData(ammo.Entities[^1]).EntityPrototype?.ID : ammo.Proto;
            }

            result.Add(new AmmoLoaderLinkedTurret(GetNetEntity(turret), prototype.ID, MetaData(turret).EntityName,
                loaded, count, capacity, slot?.Locked != true));
        }

        return result.OrderBy(t => t.TurretPrototype.Id, StringComparer.Ordinal).ThenBy(t => t.Turret.Id).ToList();
    }

    public bool TryLoadAmmoToTurret(Entity<AmmoLoaderComponent> loader, EntityUid turret, EntProtoId prototype, EntityUid? user = null)
    {
        if (!IsLinked(loader, turret) || !_power.IsPowered(loader))
            return false;

        foreach (var item in loader.Comp.Container.ContainedEntities)
        {
            if (MetaData(item).EntityPrototype?.ID != prototype.Id || !_containers.CanRemove(item, loader.Comp.Container))
                continue;

            var success = GetMagazineSlot(turret) is { } slot
                ? TrySwapMagazine(loader, turret, slot, item)
                : TryLoadRounds(loader, (turret, Comp<BallisticAmmoProviderComponent>(turret)), item);
            if (!success && user != null)
                _popup.PopupEntity(Loc.GetString("ammo-loader-load-failed"), loader, user.Value);

            return success;
        }

        return false;
    }

    private bool TrySwapMagazine(Entity<AmmoLoaderComponent> loader, EntityUid turret, ItemSlot slot, EntityUid item)
    {
        if (!HasComp<BallisticAmmoProviderComponent>(item) || !_slots.CanInsert(turret, slot, item, null, swap: true))
            return false;

        var old = slot.Item;
        if (old is { } magazine)
        {
            var capacity = AmmoLoaderCapacity.GetStoredAmmoUnitCount(EntityManager, loader.Comp)
                           - AmmoLoaderCapacity.GetStoredAmmoUnitCount(EntityManager, item)
                           + AmmoLoaderCapacity.GetStoredAmmoUnitCount(EntityManager, magazine);
            if (capacity > loader.Comp.MaxCapacity || !_slots.TryEject(turret, slot, null, out _))
                return false;
        }

        if (!_slots.TryInsert(turret, slot, item, null))
        {
            if (old is { } previous && !_slots.TryInsert(turret, slot, previous, null))
                StoreOrDrop(loader, previous);
            return false;
        }

        if (old is { } ejected)
            StoreOrDrop(loader, ejected);
        return true;
    }

    private bool TryLoadRounds(Entity<AmmoLoaderComponent> loader, Entity<BallisticAmmoProviderComponent> gun, EntityUid item)
    {
        if (!TryComp<BallisticAmmoProviderComponent>(item, out var box))
            return _containers.CanInsert(item, gun.Comp.Container) &&
                   _gun.TryBallisticInsert(gun, item, null, suppressInsertionSound: true);

        // Infinite magazines may be swapped, but never materialize free rounds from them.
        if (box.InfiniteUnspawned)
            return false;

        var moved = false;
        var available = Math.Min(box.Count, gun.Comp.Capacity - gun.Comp.Count);
        for (var i = 0; i < available; i++)
        {
            if (TakeRound(item, loader) is not { } round)
                break;

            if (!_containers.CanInsert(round, gun.Comp.Container) ||
                !_gun.TryBallisticInsert(gun, round, null, suppressInsertionSound: true))
            {
                if (!_gun.TryBallisticInsert((item, box), round, null, suppressInsertionSound: true))
                    StoreOrDrop(loader, round);
                break;
            }

            moved = true;
        }

        if (box.Count == 0)
            _containers.Remove(item, loader.Comp.Container);

        return moved;
    }

    private EntityUid? TakeRound(EntityUid from, EntityUid loader)
    {
        var take = new TakeAmmoEvent(1, new(1), Transform(loader).Coordinates, null);
        RaiseLocalEvent(from, take);
        return take.Ammo.Count == 0 ? null : take.Ammo[0].Entity;
    }

    public bool TryUnloadTurretToLoader(Entity<AmmoLoaderComponent> loader, EntityUid turret)
    {
        if (!IsLinked(loader, turret) || !_power.IsPowered(loader))
            return false;

        var free = loader.Comp.MaxCapacity - AmmoLoaderCapacity.GetStoredAmmoUnitCount(EntityManager, loader.Comp);
        if (GetMagazineSlot(turret) is { } slot)
        {
            if (slot.Item is not { } mag || AmmoLoaderCapacity.GetStoredAmmoUnitCount(EntityManager, mag) > free ||
                !_slots.TryEject(turret, slot, null, out _))
                return false;

            StoreOrDrop(loader, mag);
            return true;
        }

        var ammo = Comp<BallisticAmmoProviderComponent>(turret);
        var count = ammo.Count;
        // Count excludes the infinite reserve. TakeAmmo consumes physical rounds first.
        if (count == 0 || count > free)
            return false;

        for (var i = 0; i < count; i++)
        {
            if (TakeRound(turret, loader) is not { } round)
                return false;
            StoreOrDrop(loader, round);
        }

        return true;
    }

    private void StoreOrDrop(Entity<AmmoLoaderComponent> loader, EntityUid item)
    {
        if (!_containers.Insert(item, loader.Comp.Container))
            _transform.SetCoordinates(item, Transform(loader).Coordinates);
    }
    // LuaM End
}
