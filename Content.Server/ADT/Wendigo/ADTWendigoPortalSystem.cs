using Content.Shared.ADT.Wendigo;
using Content.Shared.Teleportation.Systems;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Wendigo;

public sealed partial class ADTWendigoPortalSystem : EntitySystem
{
    [Dependency] private LinkedEntitySystem _link = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private readonly Queue<EntityUid> _pendingPortals = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTWendigoArenaPortalComponent, MapInitEvent>(OnPortalMapInit);
        SubscribeLocalEvent<ADTWendigoArenaEntranceMarkerComponent, MapInitEvent>(OnEntranceMarkerMapInit);
    }

    private void OnPortalMapInit(Entity<ADTWendigoArenaPortalComponent> ent, ref MapInitEvent args)
    {
        _pendingPortals.Enqueue(ent);
    }

    private void OnEntranceMarkerMapInit(Entity<ADTWendigoArenaEntranceMarkerComponent> ent, ref MapInitEvent args)
    {
        var query = EntityQueryEnumerator<ADTWendigoArenaPortalComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (!comp.Linked)
                _pendingPortals.Enqueue(uid);
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        while (_pendingPortals.TryDequeue(out var uid))
        {
            if (TerminatingOrDeleted(uid) || !TryComp<ADTWendigoArenaPortalComponent>(uid, out var comp) || comp.Linked)
                continue;

            var portalCoords = _transform.GetMapCoordinates(uid);
            if (FindNearest<ADTWendigoArenaEntranceMarkerComponent>(portalCoords) is not { } target)
                continue;

            _link.OneWayLink(uid, target);
            comp.Linked = true;
        }
    }

    public void SpawnExitPortal(EntProtoId portalProto, MapCoordinates origin)
    {
        if (origin.MapId == MapId.Nullspace)
            return;

        if (FindNearest<ADTWendigoArenaExitMarkerComponent>(origin) is not { } target)
            return;

        var portal = Spawn(portalProto, origin);
        _link.OneWayLink(portal, target);
    }

    private EntityUid? FindNearest<T>(MapCoordinates origin) where T : IComponent
    {
        if (origin.MapId == MapId.Nullspace)
            return null;

        EntityUid? best = null;
        var bestDist = float.MaxValue;

        var query = EntityQueryEnumerator<T, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var xform))
        {
            var coords = _transform.GetMapCoordinates(uid, xform);
            if (coords.MapId != origin.MapId)
                continue;

            var dist = (coords.Position - origin.Position).LengthSquared();
            if (dist >= bestDist)
                continue;

            bestDist = dist;
            best = uid;
        }

        return best;
    }
}
