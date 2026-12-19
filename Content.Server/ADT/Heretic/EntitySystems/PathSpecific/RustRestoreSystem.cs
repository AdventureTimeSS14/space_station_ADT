using Content.Server.ADT.Heretic.Components.PathSpecific;
using Content.Server.Atmos.Components;
using Content.Shared.ADT.Heretic.Components;
using Content.Shared.ADT.Heretic.Systems.Abilities;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Wall;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Heretic.EntitySystems.PathSpecific;

public sealed class RustRestoreSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly ITileDefinitionManager _tileDefinitionManager = default!;
    [Dependency] private readonly EntityLookupSystem _lookup = default!;
    [Dependency] private readonly SharedMapSystem _map = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    private readonly HashSet<Entity<MobStateComponent>> _mobs = new();

    private enum RestoreResult : byte
    {
        Restored,
        Skipped,
        Blocked,
    }

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RustRestoreSourceComponent, MobStateChangedEvent>(OnSourceMobStateChanged);
        SubscribeLocalEvent<RustRestoreSourceComponent, ComponentShutdown>(OnSourceShutdown);
    }

    private void OnSourceMobStateChanged(Entity<RustRestoreSourceComponent> ent, ref MobStateChangedEvent args)
    {
        if (!TryComp(ent.Comp.Tracker, out RustRestoreComponent? tracker))
            return;

        var restoring = args.NewMobState == MobState.Dead;
        if (restoring && !tracker.Restoring)
            tracker.NextRestore = _timing.CurTime + tracker.RestoreDelay;

        tracker.Restoring = restoring;
    }

    private void OnSourceShutdown(Entity<RustRestoreSourceComponent> ent, ref ComponentShutdown args)
    {
        if (!TryComp(ent.Comp.Tracker, out RustRestoreComponent? tracker))
            return;

        if (!tracker.Restoring)
            tracker.NextRestore = _timing.CurTime + tracker.RestoreDelay;

        tracker.Source = null;
        tracker.Restoring = true;
    }

    public void TrackTile(EntityUid? source, EntityUid grid, Vector2i indices, Tile original)
    {
        if (GetTracker(source) is not { } tracker)
            return;

        if (!tracker.Comp.TrackedTiles.Add((grid, indices)))
            return;

        tracker.Comp.Entries.Add(new RustRestoreEntry
        {
            Grid = grid,
            Indices = indices,
            OriginalTile = original,
        });
    }

    public void TrackWallReplaced(EntityUid? source, EntityUid wall, EntProtoId original)
    {
        TrackWall(source, wall, original, false);
    }

    public void TrackWallOverlay(EntityUid? source, EntityUid wall)
    {
        if (Prototype(wall) is not { } proto)
            return;

        TrackWall(source, wall, proto.ID, true);
    }

    public void TrackWallBuilt(EntityUid? source, EntityUid wall)
    {
        TrackWall(source, wall, null, false);
    }

    public void WallDestroyed(EntityUid? source, EntityUid wall)
    {
        if (TryComp(wall, out RustRestoreWallComponent? marker) &&
            TryComp(marker.Tracker, out RustRestoreComponent? owner) &&
            owner.WallEntries.TryGetValue(wall, out var existing))
        {
            existing.Destroyed = true;
            return;
        }

        if (Prototype(wall)?.ID is not { } proto || GetTracker(source) is not { } tracker)
            return;

        if (!TryGetWallTile(wall, out var grid, out var indices, out var rotation))
            return;

        tracker.Comp.Entries.Add(new RustRestoreEntry
        {
            Grid = grid,
            Indices = indices,
            OriginalWall = proto,
            Rotation = rotation,
            Destroyed = true,
        });
    }

    private void TrackWall(EntityUid? source, EntityUid wall, EntProtoId? original, bool overlay)
    {
        if (GetTracker(source) is not { } tracker)
            return;

        if (!TryGetWallTile(wall, out var grid, out var indices, out var rotation))
            return;

        var entry = new RustRestoreEntry
        {
            Grid = grid,
            Indices = indices,
            Wall = wall,
            OriginalWall = original,
            Rotation = rotation,
            Overlay = overlay,
        };

        tracker.Comp.Entries.Add(entry);
        tracker.Comp.WallEntries[wall] = entry;

        var marker = EnsureComp<RustRestoreWallComponent>(wall);
        marker.Tracker = tracker;
    }

    private bool TryGetWallTile(EntityUid wall, out EntityUid grid, out Vector2i indices, out Angle rotation)
    {
        var xform = Transform(wall);
        grid = default;
        indices = default;
        rotation = xform.LocalRotation;

        if (xform.GridUid is not { } gridUid || !TryComp(gridUid, out MapGridComponent? gridComp))
            return false;

        grid = gridUid;
        indices = _map.TileIndicesFor(gridUid, gridComp, xform.Coordinates);
        return true;
    }

    private Entity<RustRestoreComponent>? GetTracker(EntityUid? source)
    {
        if (source is not { } uid || TerminatingOrDeleted(uid))
            return null;

        var sourceComp = EnsureComp<RustRestoreSourceComponent>(uid);
        if (sourceComp.Tracker is { } existing && TryComp(existing, out RustRestoreComponent? existingComp))
            return (existing, existingComp);

        var tracker = Spawn(null, MapCoordinates.Nullspace);
        var comp = AddComp<RustRestoreComponent>(tracker);
        comp.Source = uid;
        sourceComp.Tracker = tracker;
        return (tracker, comp);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<RustRestoreComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (!comp.Restoring || comp.NextRestore > now)
                continue;

            comp.NextRestore = now + comp.RestoreDelay;
            RestoreStep((uid, comp));
        }
    }

    private void RestoreStep(Entity<RustRestoreComponent> ent)
    {
        var entries = ent.Comp.Entries;
        var restored = 0;
        var perStep = Math.Max(ent.Comp.RestorePerStep, entries.Count / ent.Comp.MaxRestoreSteps);

        for (var i = entries.Count - 1; i >= 0 && restored < perStep; i--)
        {
            var entry = entries[i];
            var result = Restore(ent, entry);
            if (result == RestoreResult.Blocked)
                continue;

            entries.RemoveAt(i);

            if (entry.Wall is { } wall)
                ent.Comp.WallEntries.Remove(wall);

            if (entry.OriginalTile != null)
                ent.Comp.TrackedTiles.Remove((entry.Grid, entry.Indices));

            if (result == RestoreResult.Restored)
                restored++;
        }

        if (entries.Count == 0 && ent.Comp.Source == null)
            QueueDel(ent);
    }

    private RestoreResult Restore(EntityUid tracker, RustRestoreEntry entry)
    {
        if (TerminatingOrDeleted(entry.Grid) || !TryComp(entry.Grid, out MapGridComponent? grid))
            return RestoreResult.Skipped;

        if (entry.OriginalTile is { } original)
        {
            var rustTile = _tileDefinitionManager[SharedHereticAbilitySystem.RustTile].TileId;
            if (_map.GetTileRef(entry.Grid, grid, entry.Indices).Tile.TypeId != rustTile)
                return RestoreResult.Skipped;

            _map.SetTile(entry.Grid, grid, entry.Indices, original);
            return RestoreResult.Restored;
        }

        if (entry.Wall is { } wall && !TerminatingOrDeleted(wall) &&
            TryComp(wall, out RustRestoreWallComponent? marker) && marker.Tracker == tracker)
        {
            if (entry.Overlay)
            {
                RemComp<RustedWallComponent>(wall);
                RemComp<RustRuneComponent>(wall);
                RemComp<RustRestoreWallComponent>(wall);
                return RestoreResult.Restored;
            }

            var xform = Transform(wall);
            var coords = xform.Coordinates;
            var rotation = xform.LocalRotation;
            Del(wall);

            if (entry.OriginalWall is { } replaced)
                SpawnWall(replaced, coords, rotation);

            return RestoreResult.Restored;
        }

        if (!entry.Destroyed || entry.OriginalWall is not { } proto)
            return RestoreResult.Skipped;

        var anchored = _map.GetAnchoredEntitiesEnumerator(entry.Grid, grid, entry.Indices);
        while (anchored.MoveNext(out var other))
        {
            if (HasComp<WallComponent>(other.Value) || HasComp<AirtightComponent>(other.Value))
                return RestoreResult.Skipped;
        }

        var spawnCoords = _map.GridTileToLocal(entry.Grid, grid, entry.Indices);

        _mobs.Clear();
        _lookup.GetEntitiesInRange(spawnCoords, 0.4f, _mobs);
        if (_mobs.Count > 0)
            return RestoreResult.Blocked;

        SpawnWall(proto, spawnCoords, entry.Rotation);
        return RestoreResult.Restored;
    }

    private void SpawnWall(EntProtoId proto, EntityCoordinates coords, Angle rotation)
    {
        var spawned = Spawn(proto, coords);
        _transform.SetLocalRotation(spawned, rotation);
    }
}
