using System.Linq;
using System.Numerics;
using Content.Server.Ghost.Roles.Components;
using Content.Server.Holiday;
using Content.Shared.ADT.Cult;
using Content.Shared.Body;
using Content.Shared.Chemistry.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Maps;
using Content.Shared.Mind.Components;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Content.Shared.Random.Helpers;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Containers;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Utility;

namespace Content.Server.ADT.Cult;

public sealed partial class ADTCultSystem
{
    [Dependency] private BodySystem _body = default!;
    [Dependency] private HolidaySystem _holiday = default!;
    [Dependency] private SharedContainerSystem _container = default!;

    private void InitializeConstructs()
    {
        SubscribeLocalEvent<ADTCultServantComponent, MindAddedMessage>(OnServantMind);
        SubscribeLocalEvent<HumanoidProfileComponent, MindAddedMessage>(OnHumanoidMind);
        SubscribeLocalEvent<ADTCultConstructComponent, ADTCultConstructSpawnEvent>(OnConstructSpawn);
        SubscribeLocalEvent<ADTCultConstructComponent, ADTCultConvertAreaEvent>(OnConstructConvert);
        SubscribeLocalEvent<ADTCultConstructComponent, ADTCultSmokeEvent>(OnConstructSmoke);
        SubscribeLocalEvent<ADTCultConstructComponent, MeleeHitEvent>(OnConstructMelee);
        SubscribeLocalEvent<ADTCultPortalComponent, InteractHandEvent>(OnPortalTouched);
        SubscribeLocalEvent<ADTCultAuraComponent, BeforeDamageChangedEvent>(OnAuraDamage);
        SubscribeLocalEvent<ADTCultSoulstoneComponent, AfterInteractEvent>(OnSoulstoneInteract);
        SubscribeLocalEvent<ADTCultSoulstoneComponent, UseInHandEvent>(OnSoulstoneUse);
        SubscribeLocalEvent<ADTCultSoulstoneComponent, ExaminedEvent>(OnSoulstoneExamined);
        SubscribeLocalEvent<ADTCultShellComponent, ADTCultRadialSelectMessage>(OnShellSelected);
        SubscribeLocalEvent<ADTCultPortalComponent, MapInitEvent>(OnPortalInit);
        SubscribeLocalEvent<ADTCultPortalComponent, TakeGhostRoleEvent>(OnPortalTaken);
        SubscribeLocalEvent<ADTCultHomunculusRiftComponent, TakeGhostRoleEvent>(OnHomunculusTaken);
        SubscribeLocalEvent<ADTCultPortalComponent, ExaminedEvent>(OnPortalExamined);
    }

    private void OnServantMind(Entity<ADTCultServantComponent> ent, ref MindAddedMessage args)
    {
        var cult = EnsureCult();

        if (HasComp<ADTCultEminenceComponent>(ent))
            cult.Comp.Eminence = ent;

        MakeCultist(ent, greet: !cult.Comp.Minds.Contains(args.Mind));
    }

    private void OnHumanoidMind(Entity<HumanoidProfileComponent> ent, ref MindAddedMessage args)
    {
        if (TryGetCult(out var cult) && cult.Comp.Minds.Contains(args.Mind) && !IsCultist(ent) && !IsProtectedByFaith(ent))
            MakeCultist(ent, greet: false);
    }

    private void OnConstructSpawn(Entity<ADTCultConstructComponent> ent, ref ADTCultConstructSpawnEvent args)
    {
        if (args.Handled)
            return;

        var xform = Transform(ent);
        var direction = xform.LocalRotation.GetCardinalDir().ToVec();
        var start = args.InFront ? xform.Coordinates.Offset(direction) : xform.Coordinates;
        var side = new Vector2(-direction.Y, direction.X);
        var spawned = false;

        for (var i = -args.Line; i <= args.Line; i++)
        {
            var coordinates = start.Offset(side * i);
            if (_turf.GetTileRef(coordinates) is not { } tile || _turf.IsSpace(tile))
                continue;

            if (args.Tile is { } floor)
            {
                spawned |= _tile.ReplaceTile(tile, (ContentTileDefinition) _tileDefs[floor]);
                continue;
            }

            if (args.InFront && _turf.IsTileBlocked(tile, CollisionGroup.Impassable))
                continue;

            Spawn(args.Prototype, _turf.GetTileCenter(tile));
            spawned = true;
        }

        if (!spawned)
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-build-blocked"), ent, ent);
            return;
        }

        args.Handled = true;

        if (args.Sound != null)
            _audio.PlayPvs(args.Sound, ent);
    }

    private void OnConstructConvert(Entity<ADTCultConstructComponent> ent, ref ADTCultConvertAreaEvent args)
    {
        if (args.Handled || !TryGetCult(out var cult) || Transform(ent).GridUid is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
            return;

        args.Handled = true;
        var range = cult.Comp.NarsieRisen ? args.Range + 1 : args.Range;
        ReligifyCircle(cult, (gridUid, grid), Transform(ent).LocalPosition, range, 1f, 1f, 0.25f);
        _audio.PlayPvs(args.Sound, ent);

        if (cult.Comp.NarsieRisen)
            _actions.SetUseDelay(args.Action.AsNullable(), ent.Comp.RisenConvertDelay);
    }

    private void OnConstructMelee(Entity<ADTCultConstructComponent> ent, ref MeleeHitEvent args)
    {
        if (!args.IsHit)
            return;

        foreach (var target in args.HitEntities)
        {
            if (ent.Comp.MendAmount > 0 && HasComp<ADTCultConstructComponent>(target))
            {
                args.BonusDamage = -args.BaseDamage;
                _damageable.HealEvenly(target, -ent.Comp.MendAmount, "Brute");
                _damageable.HealEvenly(target, -ent.Comp.MendAmount, "Burn");
                Popup.PopupEntity(Loc.GetString("adt-cult-construct-mend", ("name", target)), target, PopupType.Medium);
                return;
            }

            if (ent.Comp.SeverChance > 0 && !IsCultist(target) && _random.Prob(ent.Comp.SeverChance))
                SeverLimb(target);
        }
    }

    private void SeverLimb(EntityUid target)
    {
        var limbs = _body.EnumerateOrgans<DetachableOrganComponent>(target)
            .Where(organ => organ.Comp1.Category?.Id is "ArmLeft" or "ArmRight" or "LegLeft" or "LegRight")
            .ToList();

        if (limbs.Count == 0)
            return;

        if (_detachable.Detach(_random.Pick(limbs).Owner) != null)
            Popup.PopupEntity(Loc.GetString("adt-cult-construct-sever", ("name", target)), target, PopupType.LargeCaution);
    }

    private void ReligifyCircle(Entity<ADTCultRuleComponent> cult,
        Entity<MapGridComponent> grid,
        Vector2 position,
        float range,
        float floorChance,
        float wallChance,
        float falloff = 0f)
    {
        foreach (var tile in _map.GetLocalTilesIntersecting(grid, grid.Comp, new Circle(position, range)).ToList())
        {
            foreach (var (target, indices) in GetConvertible(cult, grid, tile.GridIndices).ToList())
            {
                var distance = (_map.TileCenterToVector(grid, indices) - position).Length();
                var chance = (target == null ? floorChance : wallChance) - distance * falloff;

                if (_random.Prob(Math.Clamp(chance, 0f, 1f)))
                    Religify(cult, grid, target, indices);
            }
        }
    }

    private void OnConstructSmoke(Entity<ADTCultConstructComponent> ent, ref ADTCultSmokeEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        var smoke = Spawn(ent.Comp.Smoke, Transform(ent).Coordinates);
        _smoke.StartSmoke(smoke, new Solution(ent.Comp.SmokeReagent, FixedPoint2.New(ent.Comp.SmokeAmount)), args.Duration, args.Spread);
    }

    private void OnAuraDamage(Entity<ADTCultAuraComponent> ent, ref BeforeDamageChangedEvent args)
    {
        if (args.Cancelled || !ent.Comp.Active || args.Origin == null)
            return;

        var total = args.Damage.GetTotal();
        if (total <= 0)
            return;

        args.Cancelled = true;
        ent.Comp.Health -= total;
        ent.Comp.NextChange = _timing.CurTime + ent.Comp.RechargeTime;

        _audio.PlayPvs(ent.Comp.HitSound, ent);

        if (ent.Comp.Health > 0)
            return;

        ent.Comp.Active = false;
        ent.Comp.NextChange = _timing.CurTime + ent.Comp.ReactivationTime;
        _audio.PlayPvs(ent.Comp.BreakSound, ent);
        Dirty(ent);
    }

    private void UpdateAuras()
    {
        var query = EntityQueryEnumerator<ADTCultAuraComponent>();
        while (query.MoveNext(out var uid, out var aura))
        {
            if (aura.Active && aura.Health >= aura.MaxHealth || _timing.CurTime < aura.NextChange)
                continue;

            aura.Health = aura.MaxHealth;

            if (aura.Active)
                continue;

            aura.Active = true;
            _audio.PlayPvs(aura.ReactivateSound, uid);
            Dirty(uid, aura);
        }

        var portals = EntityQueryEnumerator<ADTCultPortalComponent>();
        while (portals.MoveNext(out var uid, out var portal))
        {
            if (portal.DisableAt is { } disable && _timing.CurTime >= disable)
                DisablePortal((uid, portal));

            if (!portal.NeedPylons || _timing.CurTime < portal.NextCheck)
                continue;

            portal.NextCheck = _timing.CurTime + TimeSpan.FromSeconds(2);

            if (GetPylonsAround(uid, 2f).Count == 0 && _lookup.GetEntitiesInRange<ADTCultChargedPylonComponent>(Transform(uid).Coordinates, 2f).Count == 0)
                QueueDel(uid);
        }
    }

    private void OnSoulstoneInteract(Entity<ADTCultSoulstoneComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target || !IsCultist(args.User))
            return;

        var container = _container.EnsureContainer<ContainerSlot>(ent, ent.Comp.Container);

        if (TryComp<ADTCultShellComponent>(target, out var shell))
        {
            args.Handled = true;

            if (container.ContainedEntity is not { } soul || !HasMind(soul))
            {
                Popup.PopupEntity(Loc.GetString("adt-cult-soulstone-empty"), args.User, args.User);
                return;
            }

            shell.Stone = ent;
            OpenRadial(target, args.User, shell.Constructs.Select(id => new ADTCultRadialOption(id, ProtoMan.Index(id).Name, new SpriteSpecifier.EntityPrototype(id))).ToList());
            return;
        }

        if (container.ContainedEntity != null)
        {
            if (HasComp<HumanoidProfileComponent>(target) || HasComp<ADTCultShadeComponent>(target))
            {
                args.Handled = true;
                Popup.PopupEntity(Loc.GetString("adt-cult-soulstone-full"), args.User, args.User);
            }

            return;
        }

        if (HasComp<ADTCultShadeComponent>(target))
        {
            args.Handled = true;

            if (_mobState.IsDead(target) || ent.Comp.Imprinted != null && ent.Comp.Imprinted != target)
            {
                Popup.PopupEntity(Loc.GetString("adt-cult-soulstone-other"), args.User, args.User);
                return;
            }

            _container.Insert(target, container);
            ent.Comp.Imprinted = target;
            _appearance.SetData(ent, ADTCultStructureVisuals.Active, true);
            return;
        }

        if (!HasComp<HumanoidProfileComponent>(target))
            return;

        args.Handled = true;
        CaptureSoul(ent, container, target, args.User);
    }

    private void CaptureSoul(Entity<ADTCultSoulstoneComponent> ent, ContainerSlot container, EntityUid target, EntityUid user)
    {
        if (HasComp<ADTCultHomunculusComponent>(target) || !_mind.TryGetMind(target, out var mindId, out var mind))
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-soulstone-no-soul"), user, user);
            return;
        }

        if (ent.Comp.Imprinted != null)
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-soulstone-other"), user, user);
            return;
        }

        if (_mobState.IsAlive(target) && target != user)
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-soulstone-conscious"), user, user);
            return;
        }

        if (IsProtectedByFaith(target))
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-convert-faith"), user, user);
            return;
        }

        var shade = Spawn(ent.Comp.Shade, Transform(target).Coordinates);
        _meta.SetEntityName(shade, Loc.GetString("adt-cult-shade-name", ("name", target)));
        _mind.TransferTo(mindId, shade, true, false, mind);
        ent.Comp.Imprinted = shade;
        _container.Insert(shade, container);
        _appearance.SetData(ent, ADTCultStructureVisuals.Active, true);
        Popup.PopupEntity(Loc.GetString("adt-cult-soulstone-captured", ("name", target)), user, user);
        DropEverything(target);
        _gibbing.Gib(target);
    }

    private void DropEverything(EntityUid uid)
    {
        if (!_inventory.TryGetSlots(uid, out var slots))
            return;

        foreach (var slot in slots)
        {
            _inventory.TryUnequip(uid, slot.Name, true, true);
        }

        foreach (var held in _hands.EnumerateHeld(uid).ToList())
        {
            _hands.TryDrop(uid, held, checkActionBlocker: false);
        }
    }

    private void OnSoulstoneUse(Entity<ADTCultSoulstoneComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled || !IsCultist(args.User))
            return;

        var container = _container.EnsureContainer<ContainerSlot>(ent, ent.Comp.Container);
        if (container.ContainedEntity is not { } shade)
            return;

        args.Handled = true;
        _container.Remove(shade, container, destination: Transform(args.User).Coordinates);
        _appearance.SetData(ent, ADTCultStructureVisuals.Active, false);
        Popup.PopupEntity(Loc.GetString("adt-cult-soulstone-released"), args.User, args.User);
    }

    private void OnSoulstoneExamined(Entity<ADTCultSoulstoneComponent> ent, ref ExaminedEvent args)
    {
        if (CanSeeCult(args.Examiner) && ent.Comp.Imprinted is { } shade && !TerminatingOrDeleted(shade))
            args.PushMarkup(Loc.GetString("adt-cult-soulstone-examine", ("name", shade)));
    }

    private void OnShellSelected(Entity<ADTCultShellComponent> ent, ref ADTCultRadialSelectMessage args)
    {
        if (!IsCultist(args.Actor) || !ent.Comp.Constructs.Contains(args.Id) || !TryComp<ADTCultSoulstoneComponent>(ent.Comp.Stone, out var stone))
            return;

        if (!_hands.IsHolding(args.Actor, ent.Comp.Stone))
            return;

        var container = _container.EnsureContainer<ContainerSlot>(ent.Comp.Stone.Value, stone.Container);
        if (container.ContainedEntity is not { } soul || !_mind.TryGetMind(soul, out var mindId, out var mind))
            return;

        var construct = Spawn(args.Id, Transform(ent).Coordinates);
        _audio.PlayPvs(ent.Comp.Sound, construct);
        _mind.TransferTo(mindId, construct, true, false, mind);
        QueueDel(ent.Comp.Stone);
        QueueDel(ent);
    }

    private void UpdateBounds()
    {
        var query = EntityQueryEnumerator<ADTCultBoundComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var bound, out var xform))
        {
            if (TerminatingOrDeleted(bound.Portal))
            {
                RemCompDeferred<ADTCultBoundComponent>(uid);
                Popup.PopupEntity(Loc.GetString("adt-cult-portal-collapse"), uid, uid, PopupType.LargeCaution);
                Damage(uid, 10000, 0, ignoreResistances: true);
                continue;
            }

            if (_timing.CurTime >= bound.NextExtend)
            {
                bound.NextExtend = _timing.CurTime + bound.ExtendInterval;
                bound.Range++;
            }

            var portal = Transform(bound.Portal);
            var origin = _transform.GetWorldPosition(portal);
            var delta = _transform.GetWorldPosition(xform) - origin;

            if (portal.MapID == xform.MapID && delta.Length() <= bound.Range)
                continue;

            if (portal.MapID != xform.MapID)
                _transform.SetCoordinates(uid, portal.Coordinates);
            else
                _transform.SetWorldPosition((uid, xform), origin + delta.Normalized() * bound.Range);

            if (_timing.CurTime < bound.NextPopup)
                continue;

            bound.NextPopup = _timing.CurTime + TimeSpan.FromSeconds(3);
            Popup.PopupEntity(Loc.GetString("adt-cult-portal-bound"), uid, uid);
        }
    }

    private void OnPortalTouched(Entity<ADTCultPortalComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        for (var i = 0; i < 30; i++)
        {
            var coordinates = Transform(args.User).Coordinates.Offset(_random.NextVector2(ent.Comp.TouchRange));
            if (_turf.GetTileRef(coordinates) is not { } tile || _turf.IsSpace(tile) || _turf.IsTileBlocked(tile, CollisionGroup.MobMask))
                continue;

            TeleportEntity(args.User, _turf.GetTileCenter(tile));
            return;
        }
    }

    private void DisablePortal(Entity<ADTCultPortalComponent> ent)
    {
        ent.Comp.Spawns = 0;
        ent.Comp.DisableAt = null;
        RemComp<GhostRoleComponent>(ent);
    }

    private void OnPortalInit(Entity<ADTCultPortalComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.NextCheck = _timing.CurTime + TimeSpan.FromSeconds(5);

        if (ent.Comp.ActiveTime is { } active)
            ent.Comp.DisableAt = _timing.CurTime + active;

        if (!ent.Comp.NeedPylons)
            return;

        ent.Comp.NeedPylons = false;

        foreach (var offset in Neighbors.Where(offset => offset.X != 0 && offset.Y != 0))
        {
            var coordinates = Transform(ent).Coordinates.Offset(offset);
            if (_turf.GetTileRef(coordinates) is not { } tile || _turf.IsSpace(tile) || _turf.IsTileBlocked(tile, CollisionGroup.Impassable | CollisionGroup.MidImpassable))
                continue;

            ent.Comp.NeedPylons = true;
            var pylon = Spawn(ent.Comp.Pylon, _turf.GetTileCenter(tile));
            _appearance.SetData(pylon, ADTCultStructureVisuals.Active, true);

            if (_random.Prob(ent.Comp.ChargeChance) && TryComp<ADTCultPylonComponent>(pylon, out var comp))
                ChargePylon((pylon, comp), true);
        }
    }

    private void OnPortalTaken(Entity<ADTCultPortalComponent> ent, ref TakeGhostRoleEvent args)
    {
        if (args.TookRole || ent.Comp.Spawns == 0)
            return;

        if (_timing.CurTime < ent.Comp.NextSpawn)
        {
            if (args.Player.AttachedEntity is { } ghost)
            {
                Popup.PopupEntity(Loc.GetString("adt-cult-portal-cooldown", ("seconds", (int) (ent.Comp.NextSpawn - _timing.CurTime).TotalSeconds + 1)), ghost, ghost);
            }

            return;
        }

        var options = ent.Comp.HolidayConstructs.Count > 0 && _holiday.IsCurrentlyHoliday(ent.Comp.Holiday)
            ? ent.Comp.HolidayConstructs
            : ent.Comp.Constructs;

        if (options.Count == 0)
            return;

        EnsureCult();
        ent.Comp.NextSpawn = _timing.CurTime + ent.Comp.Cooldown;

        var construct = Spawn(SharedRandomExtensions.Pick(options, _random), Transform(ent).Coordinates);
        SpawnSparks(Transform(ent).Coordinates);
        _ghostRole.GhostRoleInternalCreateMindAndTransfer(args.Player, ent, construct);
        args.TookRole = true;

        if (ent.Comp.Bound)
        {
            var bound = EnsureComp<ADTCultBoundComponent>(construct);
            bound.Portal = ent;
            bound.ExtendInterval = ent.Comp.ExtendInterval;
            bound.NextExtend = _timing.CurTime + bound.ExtendInterval;
            _antag.SendBriefing(construct, Loc.GetString("adt-cult-portal-unstable"), Color.Red, null);
        }

        if (ent.Comp.Spawns > 0)
            ent.Comp.Spawns--;

        if (ent.Comp.Spawns == 0)
            DisablePortal(ent);
    }

    private void OnPortalExamined(Entity<ADTCultPortalComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.Spawns > 0 && CanSeeCult(args.Examiner))
            args.PushMarkup(Loc.GetString("adt-cult-portal-examine", ("count", ent.Comp.Spawns)));
    }
}
