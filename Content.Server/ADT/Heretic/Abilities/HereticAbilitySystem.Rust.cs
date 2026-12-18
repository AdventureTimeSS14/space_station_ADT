//

using System.Linq;
using System.Numerics;
using Content.Server.ADT.Heretic.EntitySystems.PathSpecific;
using Content.Server.Heretic.Components.PathSpecific;
using Content.Server.Spreader;
using Content.Shared.ADT.Heretic.Components;
using Content.Shared.ADT.Heretic;
using Content.Shared.Bed.Sleep;
using Content.Shared.Flash;
using Content.Shared.Heretic;
using Content.Shared.Maps;
using Content.Shared.Physics;
using Content.Shared.Stunnable;
using Content.Shared.Tiles;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Content.Shared.Wall;

namespace Content.Server.Heretic.Abilities;

public sealed partial class HereticAbilitySystem
{
    [Dependency] private readonly RustRestoreSystem _rustRestore = default!;

    public static readonly Dictionary<EntProtoId, EntProtoId> Transformations = new()
    {
        { "WallSolid", "WallSolidRust" },
        { "WallReinforced", "WallReinforcedRust" },
    };

    protected override void SubscribeRust()
    {
        base.SubscribeRust();

        SubscribeLocalEvent<EventHereticRustConstruction>(OnRustConstruction);
        SubscribeLocalEvent<EventHereticAggressiveSpread>(OnAggressiveSpread);
        SubscribeLocalEvent<EventHereticEntropicPlume>(OnEntropicPlume);

        SubscribeLocalEvent<SpriteRandomOffsetComponent, ComponentStartup>(OnRandomOffsetStartup);

        SubscribeLocalEvent<RustbringerComponent, FlashAttemptEvent>(OnFlashAttempt);
    }

    private void OnFlashAttempt(Entity<RustbringerComponent> ent, ref FlashAttemptEvent args)
    {
        if (!IsTileRust(Transform(ent).Coordinates, out _))
            return;

        args.Cancelled = true;
    }

    private static readonly EntProtoId KnockdownStatusEffect = "StatusEffectKnockdown";

    private void CleanseRustStatusEffects(EntityUid uid)
    {
        _statusNew.TryRemoveStatusEffect(uid, SharedFlashSystem.FlashedKey);

        _sleep.TryWaking(uid, force: true);
        _statusNew.TryRemoveStatusEffect(uid, SleepingSystem.StatusEffectForcedSleeping);

        _statusNew.TryRemoveStatusEffect(uid, SharedStunSystem.StunId);
        _stun.TryUnstun(uid);

        _statusNew.TryRemoveStatusEffect(uid, KnockdownStatusEffect);
        RemComp<KnockedDownComponent>(uid);
    }

    private void OnEntropicPlume(EventHereticEntropicPlume args)
    {
        if (!TryUseAbility(args))
            return;

        var uid = args.Performer;

        var xform = Transform(uid);

        var (pos, rot) = _transform.GetWorldPositionRotation(xform);

        var dir = rot.ToWorldVec();

        var mapPos = new MapCoordinates(pos + dir * args.Offset, xform.MapID);

        var plume = Spawn(args.Proto, mapPos);

        RustObjectsInRadius(mapPos, args.Radius, args.TileRune, args.LookupRange, args.RustStrength, uid);

        _gun.ShootProjectile(plume, dir, Vector2.Zero, uid, uid, args.Speed);
    }

    public void RustObjectsInRadius(MapCoordinates mapPos,
        float radius,
        string tileRune,
        float lookupRange,
        int rustStrength,
        EntityUid? source = null)
    {
        var circle = new Circle(mapPos.Position, radius);
        var grids = new List<Entity<MapGridComponent>>();
        var box = Box2.CenteredAround(mapPos.Position, new Vector2(radius, radius));
        _map.FindGridsIntersecting(mapPos.MapId, box, ref grids);

        var tiles = new List<(EntityCoordinates, TileRef, EntityUid, MapGridComponent)>();
        foreach (var grid in grids)
        {
            tiles.AddRange(_map.GetTilesIntersecting(grid.Owner, grid.Comp, circle)
                .Select(x => (_map.GridTileToLocal(grid.Owner, grid.Comp, x.GridIndices), x, grid.Owner, grid.Comp)));
        }

        foreach (var (coords, tileRef, gridUid, mapGrid) in tiles)
        {
            if (CanRustTile((ContentTileDefinition) _tileDefinitionManager[tileRef.Tile.TypeId]))
                MakeRustTile(gridUid, mapGrid, tileRef, tileRune, source);

            foreach (var toRust in Lookup.GetEntitiesInRange(coords, lookupRange, LookupFlags.Static))
            {
                TryMakeRustWall(toRust, null, rustStrength, source);
            }
        }
    }

    private void OnRandomOffsetStartup(Entity<SpriteRandomOffsetComponent> ent, ref ComponentStartup args)
    {
        var (uid, comp) = ent;

        _appearance.SetData(uid,
            OffsetVisuals.Offset,
            _random.NextVector2Box(comp.MinX, comp.MinY, comp.MaxX, comp.MaxY));
    }

    private void OnAggressiveSpread(EventHereticAggressiveSpread args)
    {
        if (!TryUseAbility(args))
            return;

        var uid = args.Performer;

        Heretic.TryGetHereticComponent(uid, out var heretic, out _);
        var effectiveStage = MathF.Max(heretic?.PathStage ?? 9f - 4f, 1f);
        var multiplier = heretic?.CurrentPath is null or "Rust" ? MathF.Sqrt(effectiveStage) : 1f;

        var aoeRadius = MathF.Max(args.AoeRadius, args.AoeRadius * multiplier);
        var range = MathF.Max(args.Range, args.Range * multiplier);

        var mapPos = _transform.GetMapCoordinates(args.Performer);
        var box = Box2.CenteredAround(mapPos.Position, new Vector2(range, range));
        var circle = new Circle(mapPos.Position, range);
        var grids = new List<Entity<MapGridComponent>>();
        _map.FindGridsIntersecting(mapPos.MapId, box, ref grids);

        var tiles = new List<(EntityCoordinates, TileRef, EntityUid, MapGridComponent)>();
        foreach (var grid in grids)
        {
            tiles.AddRange(_map.GetTilesIntersecting(grid.Owner, grid.Comp, circle)
                .Select(x => (_map.GridTileToLocal(grid.Owner, grid.Comp, x.GridIndices), x, grid.Owner, grid.Comp)));
        }

        foreach (var (coords, tileRef, gridUid, mapGrid) in tiles)
        {
            var distanceToCaster = (_transform.ToMapCoordinates(coords).Position - mapPos.Position).Length();
            var chanceOfNotRusting = Math.Clamp((MathF.Max(distanceToCaster, 1f) - 1f) / (aoeRadius - 1f), 0f, 1f);

            if (_random.Prob(chanceOfNotRusting))
                continue;

            if (CanRustTile((ContentTileDefinition) _tileDefinitionManager[tileRef.Tile.TypeId]))
                MakeRustTile(gridUid, mapGrid, tileRef, args.TileRune, uid);

            foreach (var toRust in Lookup.GetEntitiesInRange(coords, args.LookupRange, LookupFlags.Static))
            {
                TryMakeRustWall(toRust, null, args.RustStrength, uid);
            }
        }
    }

    public bool CanSurfaceBeRusted(EntityUid target, Entity<HereticComponent>? ent, out int surfaceStrength)
    {
        surfaceStrength = 0;

        if (!TryComp(target, out RustRequiresPathStageComponent? requiresPathStage))
            return true;

        var stage = ent == null ? 10 : ent.Value.Comp.PathStage;
        surfaceStrength = requiresPathStage.PathStage;

        if (surfaceStrength <= stage)
            return true;

        if (ent != null)
            Popup.PopupEntity(Loc.GetString("heretic-ability-fail-rust-stage-low"), ent.Value, ent.Value);

        return false;
    }

    public bool CanRustTile(ContentTileDefinition tile)
    {
        return tile.ID != RustTile && !tile.Indestructible &&
               !(tile.DeconstructTools.Count == 0 && tile.Weather);
    }

    public void MakeRustTile(EntityUid gridUid,
        MapGridComponent mapGrid,
        TileRef tileRef,
        EntProtoId tileRune,
        EntityUid? source = null)
    {
        var plating = _tileDefinitionManager[RustTile];
        _rustRestore.TrackTile(source, gridUid, tileRef.GridIndices, tileRef.Tile);
        _map.SetTile(gridUid, mapGrid, tileRef.GridIndices, new Tile(plating.TileId));

        Spawn(tileRune, new EntityCoordinates(gridUid, tileRef.GridIndices));
    }

    public bool TryMakeRustWall(EntityUid target,
        Entity<HereticComponent>? ent = null,
        int? rustStrengthOverride = null,
        EntityUid? source = null)
    {
        var canRust = CanSurfaceBeRusted(target, ent, out var surfaceStrength);

        if (HasComp<RustedWallComponent>(target))
        {
            if (surfaceStrength > (rustStrengthOverride ?? ent?.Comp.PathStage ?? -1))
                return false;

            _rustRestore.WallDestroyed(source, target);
            Del(target);
            return true;
        }

        var proto = Prototype(target);

        var targetEntity = target;

        // Check transformations (walls into rusted walls)
        if (proto != null && Transformations.TryGetValue(proto.ID, out var transformation))
        {
            if (!canRust)
                return false;

            var xform = Transform(target);
            var rotation = xform.LocalRotation;
            var coords = xform.Coordinates;

            Del(target);

            targetEntity = Spawn(transformation, coords);
            _transform.SetLocalRotation(targetEntity, rotation);
        }

        if (TerminatingOrDeleted(targetEntity) || !HasComp<WallComponent>(targetEntity))
            return false;

        if (targetEntity == target && !canRust)
            return false;

        EnsureComp<RustedWallComponent>(targetEntity);

        if (targetEntity == target)
            _rustRestore.TrackWallOverlay(source, targetEntity);
        else if (proto != null)
            _rustRestore.TrackWallReplaced(source, targetEntity, proto.ID);

        var rune = AddRustRune(targetEntity);
        // If targetEntity is target (which means no transformations were performed) - we add rust overlay
        rune.RustOverlay = targetEntity == target;

        return true;
    }

    private void OnRustConstruction(EventHereticRustConstruction args)
    {
        if (!TryUseAbility(args, false))
            return;

        var ent = args.Performer;

        if (!IsTileRust(args.Target, out var pos))
        {
            Popup.PopupEntity(Loc.GetString("heretic-ability-fail-tile-not-rusted"), ent, ent);
            return;
        }

        var mask = CollisionGroup.LowImpassable | CollisionGroup.MidImpassable | CollisionGroup.HighImpassable |
                   CollisionGroup.Impassable;

        var lookup =
            Lookup.GetEntitiesInRange<FixturesComponent>(args.Target, args.ObstacleCheckRange, LookupFlags.Static);
        foreach (var (_, fix) in lookup)
        {
            if (fix.Fixtures.All(x => (x.Value.CollisionLayer & (int) mask) == 0))
                continue;

            Popup.PopupEntity(Loc.GetString("heretic-ability-fail-tile-occupied"), ent, ent);
            return;
        }

        var mapCoords = _transform.ToMapCoordinates(args.Target);

        var lookup2 =
            Lookup.GetEntitiesInRange<TransformComponent>(args.Target, args.MobCheckRange, LookupFlags.Dynamic);
        foreach (var (entity, xform) in lookup2)
        {
            var dir = _transform.GetWorldPosition(xform) - mapCoords.Position;
            if (dir.LengthSquared() < 0.001f)
                continue;
            _throw.TryThrow(entity, dir.Normalized() * args.ThrowRange, args.ThrowSpeed);
            _stun.TryKnockdown(entity, args.KnockdownTime, true);
            if (entity != args.Performer)
                _dmg.TryChangeDamage(entity, args.Damage);
        }

        args.Handled = true;
        RaiseNetworkEvent(new StopTargetingEvent(), args.Performer);

        var coords = new EntityCoordinates(args.Target.EntityId, pos.Value);
        var wall = Spawn(args.RustedWall, coords);
        _rustRestore.TrackWallBuilt(ent, wall);
        AddRustRune(wall);

        _aud.PlayPvs(args.Sound, args.Target);
    }

    private RustRuneComponent AddRustRune(EntityUid wall)
    {
        var rune = EnsureComp<RustRuneComponent>(wall);
        rune.RuneIndex = _random.Next(rune.RuneSprites.Count);
        rune.RuneOffset = _random.NextVector2Box(0.25f, 0.25f);
        Dirty(wall, rune);

        Timer.Spawn(TimeSpan.FromSeconds(0.7f),
            () =>
            {
                if (TerminatingOrDeleted(wall) || !Resolve(wall, ref rune, false))
                    return;

                rune.AnimationEnded = true;
                Dirty(wall, rune);
            });

        return rune;
    }
}
