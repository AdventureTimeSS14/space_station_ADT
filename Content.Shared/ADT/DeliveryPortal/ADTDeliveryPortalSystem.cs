using System.Numerics;
using Content.Shared.Gravity;
using Content.Shared.Interaction;
using Content.Shared.Maps;
using Content.Shared.Mobs.Components;
using Content.Shared.Physics;
using Content.Shared.Throwing;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Network;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Shared.ADT.DeliveryPortal;

public sealed partial class ADTDeliveryPortalSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedGravitySystem _gravity = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private ThrowingSystem _throwing = default!;
    [Dependency] private TurfSystem _turf = default!;

    private const int MaxSpotDistance = 2;
    private const float MaxSpotRange = 4f;
    private const float MinThrowDistance = 0.1f;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTDeliveryPortalComponent, PreventCollideEvent>(OnPreventCollide);
    }

    private void OnPreventCollide(Entity<ADTDeliveryPortalComponent> ent, ref PreventCollideEvent args)
    {
        if (!HasComp<MobStateComponent>(args.OtherEntity))
            args.Cancelled = true;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_net.IsClient)
            return;

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<ADTDeliveryPortalComponent>();
        while (query.MoveNext(out var uid, out var portal))
        {
            if (portal.NextEject > now)
                continue;

            if (!portal.Items.TryDequeue(out var item))
            {
                QueueDel(uid);
                continue;
            }

            portal.NextEject = now + (portal.Items.Count > 0 ? portal.EjectInterval : portal.CloseDelay);
            Eject((uid, portal), item);
        }
    }

    public EntityUid OpenPortal(EntProtoId proto, EntityUid target, List<EntProtoId> items)
    {
        var destination = _transform.GetMoverCoordinates(target);
        var hasSpot = TryFindSpot(destination, out var spot);
        return OpenPortal(proto, spot, destination, target, items, hasSpot);
    }

    public EntityUid OpenPortalAt(EntProtoId proto, EntityCoordinates spot, IEnumerable<EntProtoId> items)
    {
        return OpenPortal(proto, spot, spot, null, items, false);
    }

    private EntityUid OpenPortal(EntProtoId proto, EntityCoordinates spot, EntityCoordinates destination,
        EntityUid? target, IEnumerable<EntProtoId> items, bool canCollide)
    {
        var uid = SpawnAttachedTo(proto, spot);
        var portal = EnsureComp<ADTDeliveryPortalComponent>(uid);
        portal.Items = new Queue<EntProtoId>(items);
        portal.Target = target;
        portal.Destination = destination;
        portal.NextEject = _timing.CurTime + portal.OpenDelay;

        if (!canCollide)
            _physics.SetCanCollide(uid, false);

        return uid;
    }

    private bool TryFindSpot(EntityCoordinates origin, out EntityCoordinates spot)
    {
        spot = origin;

        var directions = new List<Vector2i>();
        for (var x = -1; x <= 1; x++)
        {
            for (var y = -1; y <= 1; y++)
            {
                if (x != 0 || y != 0)
                    directions.Add(new Vector2i(x, y));
            }
        }

        _random.Shuffle(directions);

        var originMap = _transform.ToMapCoordinates(origin);

        if (_transform.GetGrid(origin) is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
        {
            foreach (var direction in directions)
            {
                var coordinates = origin.Offset(new Vector2(direction.X, direction.Y));
                if (!IsPathClear(originMap, coordinates))
                    continue;

                spot = coordinates;
                return true;
            }

            return false;
        }

        var tile = _map.TileIndicesFor(gridUid, grid, origin);

        for (var distance = MaxSpotDistance; distance > 0; distance--)
        {
            foreach (var direction in directions)
            {
                var indices = tile + direction * distance;

                if (!_map.TryGetTileRef(gridUid, grid, indices, out var tileRef) || tileRef.Tile.IsEmpty)
                    continue;

                if (_turf.IsTileBlocked(tileRef, CollisionGroup.MobMask))
                    continue;

                var coordinates = _map.GridTileToLocal(gridUid, grid, indices);
                if (!IsPathClear(originMap, coordinates))
                    continue;

                spot = coordinates;
                return true;
            }
        }

        return false;
    }

    private bool IsPathClear(MapCoordinates origin, EntityCoordinates coordinates)
    {
        return _interaction.InRangeUnobstructed(origin, _transform.ToMapCoordinates(coordinates), MaxSpotRange, CollisionGroup.ItemMask);
    }

    private void Eject(Entity<ADTDeliveryPortalComponent> portal, EntProtoId proto)
    {
        var item = SpawnAttachedTo(proto, Transform(portal).Coordinates);

        var ev = new ADTDeliveryPortalEjectEvent(item);
        RaiseLocalEvent(portal, ref ev);

        if (portal.Comp.EjectSound != null)
            _audio.PlayPvs(portal.Comp.EjectSound, portal);

        if (TerminatingOrDeleted(item) || Transform(item).Anchored)
            return;

        if (_gravity.IsWeightless(item))
        {
            if (portal.Comp.Target != null)
                _transform.SetCoordinates(item, portal.Comp.Destination);
            return;
        }

        if (GetThrowVector(portal) is { } vector)
            _throwing.TryThrow(item, vector, portal.Comp.ThrowSpeed, compensateFriction: true, recoil: false);
    }

    private Vector2? GetThrowVector(Entity<ADTDeliveryPortalComponent> portal)
    {
        if (portal.Comp.Target is not { } target)
            return _random.NextAngle().ToVec() * portal.Comp.ScatterDistance;

        var destination = !TerminatingOrDeleted(target)
            ? _transform.GetMoverCoordinates(target)
            : portal.Comp.Destination;

        var from = _transform.GetMapCoordinates(portal);
        var to = _transform.ToMapCoordinates(destination);
        if (from.MapId != to.MapId)
            return null;

        var direction = to.Position - from.Position;
        var length = direction.Length();
        var distance = MathF.Min(length - portal.Comp.StopDistance, portal.Comp.MaxThrowDistance);
        return distance < MinThrowDistance ? null : direction * (distance / length);
    }
}
