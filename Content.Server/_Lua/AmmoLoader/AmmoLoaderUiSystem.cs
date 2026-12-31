// LuaCorp - This file is licensed under AGPLv3
// Copyright (c) 2026 LuaCorp Contributors
// See AGPLv3.txt for details.

using System.Linq;
using Content.Server._Mono.AmmoLoader;
using Content.Server._Mono.FireControl;
using Content.Server._Mono.SpaceArtillery.Components; // SCM
using Content.Shared._Lua.AmmoLoader;
using Content.Shared._Mono.AmmoLoader;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Weapons.Ranged.Systems;
using Content.Shared.Popups;
using Content.Server.Power.EntitySystems;
using Robust.Shared.Timing;
using Robust.Server.GameObjects;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;

namespace Content.Server._Lua.AmmoLoader;

public sealed partial class AmmoLoaderUiSystem : EntitySystem
{
    [Dependency] private AmmoLoaderSystem _ammoLoader = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedAudioSystem _audio = default!;

    [Dependency] private FireControlSystem _fireControl = default!;
    [Dependency] private PowerReceiverSystem _power = default!;
    [Dependency] private IGameTiming _timing = default!;

    private readonly HashSet<EntityUid> _pendingUpdates = new();
    private readonly HashSet<EntityUid> _dirtyGrids = new();
    private TimeSpan _nextGunRefresh;

    private readonly SoundSpecifier ActionSound = new SoundPathSpecifier("/Audio/_Mono/Weapons/Guns/autoloader.ogg");
    private readonly SoundSpecifier UnloadSound = new SoundPathSpecifier("/Audio/_Mono/Weapons/Guns/hydraulics_1.ogg");
    private readonly AudioParams SoundParams = AudioParams.Default.WithMaxDistance(6).WithVolume(-1f);

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AmmoLoaderComponent, ContainerIsInsertingAttemptEvent>(OnInsertAttempt);
        SubscribeLocalEvent<AmmoLoaderComponent, EntInsertedIntoContainerMessage>(OnEntInserted);
        SubscribeLocalEvent<AmmoLoaderComponent, EntRemovedFromContainerMessage>(OnEntRemoved);
        SubscribeLocalEvent<SpaceArtilleryComponent, GunShotEvent>(OnGunShot); // LuaM
        SubscribeLocalEvent<SpaceArtilleryComponent, AnchorStateChangedEvent>(OnArtilleryAnchorChanged); // SCM

        Subs.BuiEvents<AmmoLoaderComponent>(AmmoLoaderUiKey.Key, subs =>
        {
            subs.Event<BoundUIOpenedEvent>(OnUiOpened);
            subs.Event<AmmoLoaderUnloadOneMessage>(OnUnloadOne);
            subs.Event<AmmoLoaderEjectGroupMessage>(OnEjectGroup);
            subs.Event<AmmoLoaderLoadTurretMessage>(OnLoadTurret);
            subs.Event<AmmoLoaderUnloadTurretMessage>(OnUnloadTurret);
        });
    }

    private void OnUiOpened(Entity<AmmoLoaderComponent> ent, ref BoundUIOpenedEvent args)
    {
        UpdateUi(ent);
    }

    // LuaM Start
    private void OnArtilleryAnchorChanged(Entity<SpaceArtilleryComponent> ent, ref AnchorStateChangedEvent args)
    {
        if (args.Transform.GridUid is { } grid)
            _dirtyGrids.Add(grid);
    }

    private void OnGunShot(Entity<SpaceArtilleryComponent> ent, ref GunShotEvent args)
    {
        if (Transform(ent).GridUid is { } grid)
            _dirtyGrids.Add(grid);
    }

    private void RefreshOpenLoaders()
    {
        // Batch sustained fire. Inventory changes still appear on the next tick.
        if (_dirtyGrids.Count == 0 || _timing.CurTime < _nextGunRefresh)
            return;

        _nextGunRefresh = _timing.CurTime + TimeSpan.FromSeconds(0.5);
        var query = EntityQueryEnumerator<AmmoLoaderComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var loader, out var xform))
        {
            if (xform.GridUid is { } grid && _dirtyGrids.Contains(grid))
                UpdateUi((uid, loader));
        }
        _dirtyGrids.Clear();
    }
    // LuaM End

    private void OnEntInserted(Entity<AmmoLoaderComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID != AmmoLoaderComponent.ContainerId)
            return;
        UpdateUi(ent);
    }

    private void OnEntRemoved(Entity<AmmoLoaderComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID != AmmoLoaderComponent.ContainerId)
            return;

        UpdateUi(ent);
    }

    private void OnInsertAttempt(Entity<AmmoLoaderComponent> ent, ref ContainerIsInsertingAttemptEvent args)
    {
        if (args.Container.ID != AmmoLoaderComponent.ContainerId)
            return;

        if (AmmoLoaderCapacity.GetStoredAmmoUnitCount(EntityManager, ent.Comp) +
            AmmoLoaderCapacity.GetStoredAmmoUnitCount(EntityManager, args.EntityUid) > ent.Comp.MaxCapacity)
        {
            args.Cancel();
            return;
        }
        if (AmmoLoaderCapacity.IsEmptyAmmoContainer(EntityManager, args.EntityUid))
        {
            args.Cancel();
            return;
        }

        if (!Transform(ent).Anchored)
        {
            args.Cancel();
            return;
        }

        if (!_ammoLoader.IsAmmunition(args.EntityUid))
            args.Cancel();
    }

    private void OnUnloadOne(Entity<AmmoLoaderComponent> ent, ref AmmoLoaderUnloadOneMessage args)
    {
        if (!Transform(ent).Anchored || !_power.IsPowered(ent))
            return;

        EntityUid? match = null;

        foreach (var contained in ent.Comp.Container.ContainedEntities)
        {
            var protoId = MetaData(contained).EntityPrototype?.ID;
            if (protoId != args.PrototypeId.Id)
                continue;

            var isEmpty = AmmoLoaderCapacity.IsEmptyAmmoContainer(EntityManager, contained);
            if (args.EmptyOnly != isEmpty)
                continue;

            if (!_containers.CanRemove(contained, ent.Comp.Container))
                continue;

            match = contained;
            break;
        }

        if (match == null)
            return;

        if (!_containers.Remove(match.Value, ent.Comp.Container))
            return;

        _hands.PickupOrDrop(args.Actor, match.Value);
    }

    private void OnEjectGroup(Entity<AmmoLoaderComponent> ent, ref AmmoLoaderEjectGroupMessage args)
    {
        if (!Transform(ent).Anchored || !_power.IsPowered(ent))
            return;

        foreach (var item in ent.Comp.Container.ContainedEntities.ToArray())
        {
            if (MetaData(item).EntityPrototype?.ID == args.Prototype.Id)
                _containers.Remove(item, ent.Comp.Container);
        }
    }

    private void OnLoadTurret(Entity<AmmoLoaderComponent> ent, ref AmmoLoaderLoadTurretMessage args)
    {
        if (!TryGetEntity(args.Turret, out var turret) || turret == null)
            return;

        if (_ammoLoader.TryLoadAmmoToTurret(ent, turret.Value, args.AmmoPrototypeId, args.Actor))
        {
            RefreshTurret(ent);
            _audio.PlayPvs(ActionSound, ent, SoundParams);
        }
    }

    private void OnUnloadTurret(Entity<AmmoLoaderComponent> ent, ref AmmoLoaderUnloadTurretMessage args)
    {
        if (!TryGetEntity(args.Turret, out var turret) || turret == null)
            return;

        if (_ammoLoader.TryUnloadTurretToLoader(ent, turret.Value))
        {
            RefreshTurret(ent);
            _audio.PlayPvs(UnloadSound, ent, SoundParams);
        }
        else
            _popup.PopupEntity(Loc.GetString("ammo-loader-unload-failed"), ent, args.Actor);
    }

    // LuaM Start
    private void RefreshTurret(Entity<AmmoLoaderComponent> ent)
    {
        UpdateUi(ent);
        if (Transform(ent).GridUid is not { } grid)
            return;

        _dirtyGrids.Add(grid);
        _fireControl.RefreshConsolesOnGrid(grid);
    }

    private void UpdateUi(Entity<AmmoLoaderComponent> ent)
    {
        if (_ui.IsUiOpen(ent.Owner, AmmoLoaderUiKey.Key))
            _pendingUpdates.Add(ent.Owner);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        RefreshOpenLoaders();
        foreach (var uid in _pendingUpdates)
        {
            if (TryComp<AmmoLoaderComponent>(uid, out var loader) && _ui.IsUiOpen(uid, AmmoLoaderUiKey.Key))
                RefreshUi((uid, loader));
        }
        _pendingUpdates.Clear();
    }

    // LuaM End

    private void RefreshUi(Entity<AmmoLoaderComponent> ent)
    {
        var filledGroups = new Dictionary<string, int>();
        var currentCount = 0;

        foreach (var contained in ent.Comp.Container.ContainedEntities)
        {
            var protoId = MetaData(contained).EntityPrototype?.ID;
            if (protoId == null)
                continue;

            var unitCount = AmmoLoaderCapacity.GetStoredAmmoUnitCount(EntityManager, contained);
            currentCount += unitCount;

            filledGroups.TryGetValue(protoId, out var count);
            filledGroups[protoId] = count + unitCount;
        }

        var groupList = filledGroups
            .OrderBy(kvp => kvp.Key)
            .Select(kvp => new AmmoLoaderInventoryGroup(kvp.Key, kvp.Value))
            .ToList();

        var linkedTurrets = _ammoLoader.GetLinkedArtillery(ent);

        var state = new AmmoLoaderBoundUserInterfaceState(
            groupList,
            linkedTurrets,
            currentCount,
            ent.Comp.MaxCapacity);
        _ui.SetUiState(ent.Owner, AmmoLoaderUiKey.Key, state);
    }
}
