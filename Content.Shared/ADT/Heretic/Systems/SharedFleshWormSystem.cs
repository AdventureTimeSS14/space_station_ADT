using System.Numerics;
using Content.Shared.ADT.Heretic.Components;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Whitelist;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Timing;

namespace Content.Shared.ADT.Heretic.Systems;

public abstract partial class SharedFleshWormSystem : EntitySystem
{
    [Dependency] protected SharedTransformSystem TransformSystem = default!;
    [Dependency] protected IGameTiming Timing = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;

    protected EntityQuery<FleshWormSegmentComponent> SegmentQuery;

    private readonly HashSet<Entity<FleshWormSegmentComponent>> _lookSegments = new();

    public override void Initialize()
    {
        base.Initialize();

        SegmentQuery = GetEntityQuery<FleshWormSegmentComponent>();

        SubscribeLocalEvent<FleshWormComponent, FleshWormContractEvent>(OnContract);
        SubscribeLocalEvent<FleshWormComponent, PreventCollideEvent>(OnPreventCollide);
        SubscribeLocalEvent<FleshWormComponent, AttackAttemptEvent>(OnAttackAttempt);
        SubscribeLocalEvent<FleshWormComponent, StartCollideEvent>(OnStartCollide);

        UpdatesOutsidePrediction = true;
    }

    private void OnContract(Entity<FleshWormComponent> ent, ref FleshWormContractEvent args)
    {
        if (TerminatingOrDeleted(ent.Owner))
            return;

        var xform = Transform(ent);
        if (xform.MapID == MapId.Nullspace || !xform.Coordinates.IsValid(EntityManager))
            return;

        args.Handled = true;
        ent.Comp.PreventSegmentCollide = true;

        var coords = xform.Coordinates;
        var netCoords = GetNetCoordinates(coords);

        foreach (var netSeg in ent.Comp.TailSegments)
        {
            if (!TryGetEntity(netSeg, out var seg) ||
                TerminatingOrDeleted(seg.Value) ||
                !SegmentQuery.TryComp(seg.Value, out var segComp))
                continue;

            segComp.Coords = netCoords;
            TransformSystem.SetCoordinates(seg.Value, coords);
            if (_net.IsServer)
                TransformSystem.AttachToGridOrMap(seg.Value);
            Dirty(seg.Value, segComp);
        }

        ent.Comp.LastPos = netCoords;
        Dirty(ent);
    }

    private void OnPreventCollide(Entity<FleshWormComponent> ent, ref PreventCollideEvent args)
    {
        var netOther = GetNetEntity(args.OtherEntity);
        var index = ent.Comp.TailSegments.IndexOf(netOther);
        if (index < 0)
            return;

        if (ent.Comp.PreventSegmentCollide || index == 0)
            args.Cancelled = true;
    }

    private void OnAttackAttempt(Entity<FleshWormComponent> ent, ref AttackAttemptEvent args)
    {
        if (args.Target is not { } target)
            return;

        if (target == ent.Owner || ent.Comp.TailSegments.Contains(GetNetEntity(target)))
            args.Cancel();
    }

    private void OnStartCollide(Entity<FleshWormComponent> ent, ref StartCollideEvent args)
    {
        if (Timing.ApplyingState)
            return;

        var other = args.OtherEntity;
        if (other == ent.Owner || ent.Comp.TailSegments.Contains(GetNetEntity(other)))
            return;

        var xform = Transform(other);

        if (xform.Anchored)
        {
            if (!_whitelist.IsWhitelistPass(ent.Comp.UnanchorWhitelist, other))
                return;

            TransformSystem.Unanchor(other, xform);
        }

        if (xform.Anchored || !args.OtherFixture.Hard || args.OurBody.LinearVelocity == Vector2.Zero)
            return;

        if (_whitelist.IsWhitelistPass(ent.Comp.PushBlacklist, other))
            return;

        var wormMass = MathF.Min(args.OurBody.Mass, 120f);
        var targetMass = MathF.Min(args.OtherBody.Mass, 60f);
        var force = args.OurBody.LinearVelocity * wormMass * targetMass * ent.Comp.ForceMultiplier;
        const float maxForce = 1800f;
        if (force.LengthSquared() > maxForce * maxForce)
            force = Vector2.Normalize(force) * maxForce;

        _physics.ApplyForce(other, force, body: args.OtherBody);
    }

    public bool IsOwnSegment(FleshWormComponent comp, EntityUid entity)
    {
        return comp.TailSegments.Contains(GetNetEntity(entity));
    }

    public bool IsAnySegmentNear(EntityUid user, MapCoordinates targetPos, float range)
    {
        if (!TryComp<FleshWormComponent>(user, out var comp))
            return false;

        var headPos = TransformSystem.GetMapCoordinates(user);
        if (headPos.MapId == targetPos.MapId && (headPos.Position - targetPos.Position).Length() <= range)
            return true;

        foreach (var netSeg in comp.TailSegments)
        {
            if (!TryGetEntity(netSeg, out var seg))
                continue;

            var segPos = TransformSystem.GetMapCoordinates(seg.Value);
            if (segPos.MapId == targetPos.MapId && (segPos.Position - targetPos.Position).Length() <= range)
                return true;
        }

        return false;
    }

    public bool IsTargetInSegmentRange(
        EntityUid user,
        EntityUid target,
        float range,
        EntityCoordinates? targetCoordinates = null,
        Angle? targetLocalAngle = null)
    {
        if (!TryComp<FleshWormComponent>(user, out var comp))
            return false;

        bool IgnoreSegments(EntityUid entity) => entity == user || IsOwnSegment(comp, entity);

        if (targetCoordinates is { } coords && targetLocalAngle is { } angle)
        {
            if (_interaction.InRangeUnobstructed(user, target, coords, angle, range, predicate: IgnoreSegments, overlapCheck: false))
                return true;

            foreach (var netSeg in comp.TailSegments)
            {
                if (!TryGetEntity(netSeg, out var seg))
                    continue;

                if (_interaction.InRangeUnobstructed(seg.Value, target, coords, angle, range, predicate: IgnoreSegments, overlapCheck: false))
                    return true;
            }
        }
        else
        {
            if (_interaction.InRangeUnobstructed(user, target, range, predicate: IgnoreSegments))
                return true;

            foreach (var netSeg in comp.TailSegments)
            {
                if (!TryGetEntity(netSeg, out var seg))
                    continue;

                if (_interaction.InRangeUnobstructed(seg.Value, target, range, predicate: IgnoreSegments))
                    return true;
            }
        }

        return false;
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (Timing.ApplyingState)
            return;

        var query = EntityQueryEnumerator<FleshWormSegmentComponent>();
        while (query.MoveNext(out var uid, out var segment))
        {
            ResetSegmentPosition((uid, segment));
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (Timing.ApplyingState)
            return;

        var query = EntityQueryEnumerator<FleshWormComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var comp, out var xform))
        {
            if (comp.TailSegments.Count == 0 ||
                TerminatingOrDeleted(uid) ||
                xform.MapID == MapId.Nullspace ||
                !xform.Coordinates.IsValid(EntityManager))
                continue;

            UpdateTailPositions((uid, comp, xform));
            UpdateCollision((uid, comp, xform));
        }
    }

    private void UpdateCollision(Entity<FleshWormComponent, TransformComponent> ent)
    {
        if (!ent.Comp1.PreventSegmentCollide)
            return;

        _lookSegments.Clear();
        _lookup.GetEntitiesInRange(ent.Comp2.Coordinates, ent.Comp1.HeadRadius, _lookSegments, LookupFlags.Dynamic);

        foreach (var netSeg in ent.Comp1.TailSegments)
        {
            if (!TryGetEntity(netSeg, out var seg))
                continue;

            foreach (var nearby in _lookSegments)
            {
                if (nearby.Owner == seg.Value)
                    return;
            }
        }

        ent.Comp1.PreventSegmentCollide = false;
        Dirty(ent.Owner, ent.Comp1);
    }

    protected void UpdateTailPositions(Entity<FleshWormComponent, TransformComponent> ent)
    {
        if (Timing.ApplyingState)
            return;

        var (uid, comp, xform) = ent;
        if (TerminatingOrDeleted(uid) ||
            xform.MapID == MapId.Nullspace ||
            xform.MapUid == null ||
            TerminatingOrDeleted(xform.MapUid.Value) ||
            !xform.Coordinates.IsValid(EntityManager))
            return;

        var headPos = xform.Coordinates;
        var headMap = xform.MapID;

        if (comp.LastPos is { } netLast)
        {
            var lastPos = GetCoordinates(netLast);
            if (lastPos.IsValid(EntityManager) &&
                !TerminatingOrDeleted(lastPos.EntityId) &&
                TransformSystem.GetMapId(lastPos) == headMap &&
                headPos == lastPos)
                return;
        }

        comp.LastPos = GetNetCoordinates(headPos);

        Angle? headRot = null;
        var prevCoords = headPos;

        for (var i = 0; i < comp.TailSegments.Count; i++)
        {
            if (!TryGetEntity(comp.TailSegments[i], out var segment) ||
                TerminatingOrDeleted(segment.Value) ||
                !SegmentQuery.TryComp(segment.Value, out var segmentComp))
                continue;

            var toTarget = Vector2.Zero;
            if (GetCoordinates(segmentComp.Coords) is { } pos &&
                pos.IsValid(EntityManager) &&
                !TerminatingOrDeleted(pos.EntityId) &&
                TransformSystem.GetMapId(pos) == headMap &&
                prevCoords.IsValid(EntityManager) &&
                !TerminatingOrDeleted(prevCoords.EntityId) &&
                TransformSystem.GetMapId(prevCoords) == headMap)
            {
                toTarget = prevCoords.Position - TransformSystem.WithEntityId(pos, prevCoords.EntityId).Position;
            }

            var distance = toTarget.Length();
            var nextRot = distance > 0.0001f ? Angle.FromWorldVec(toTarget) : Angle.Zero;
            headRot ??= nextRot;

            EntityCoordinates desiredPos;
            if (distance > 0.0001f)
            {
                var dir = toTarget / distance;
                desiredPos = prevCoords.Offset(-dir * comp.Spacing);
            }
            else
            {
                desiredPos = prevCoords.Offset(-nextRot.ToWorldVec() * comp.Spacing);
            }

            if (!desiredPos.IsValid(EntityManager) ||
                TerminatingOrDeleted(desiredPos.EntityId) ||
                TransformSystem.GetMapId(desiredPos) != headMap)
                continue;

            var netDesired = GetNetCoordinates(desiredPos);
            segmentComp.Coords = netDesired;
            segmentComp.WorldRotation = nextRot;

            Dirty(segment.Value, segmentComp);
            ResetSegmentPosition((segment.Value, segmentComp));

            prevCoords = desiredPos;
        }

        if (headRot is { } rot)
            TransformSystem.SetWorldRotation(xform, rot);

        Dirty(uid, comp);
    }

    protected void ResetSegmentPosition(Entity<FleshWormSegmentComponent> segment)
    {
        if (TerminatingOrDeleted(segment.Owner))
            return;

        var segXform = Transform(segment.Owner);
        if (segXform.MapID == MapId.Nullspace ||
            segXform.MapUid == null ||
            TerminatingOrDeleted(segXform.MapUid.Value))
            return;

        TransformSystem.SetWorldRotation(segXform, segment.Comp.WorldRotation);
        if (segment.Comp.Coords is not { } netCoords)
            return;

        var coords = GetCoordinates(netCoords);
        if (!coords.IsValid(EntityManager) || TerminatingOrDeleted(coords.EntityId))
            return;

        var targetMap = TransformSystem.GetMapId(coords);
        if (targetMap == MapId.Nullspace)
            return;

        if (segment.Comp.Head is { } head)
        {
            if (TerminatingOrDeleted(head))
                return;

            var headXform = Transform(head);
            if (headXform.MapID == MapId.Nullspace || headXform.MapID != targetMap)
                return;
        }

        if (segXform.Coordinates != coords)
        {
            TransformSystem.SetCoordinates(segment.Owner, coords);
            if (_net.IsServer &&
                !TerminatingOrDeleted(segment.Owner) &&
                Transform(segment.Owner).MapID != MapId.Nullspace)
                TransformSystem.AttachToGridOrMap(segment.Owner);
        }
    }
}
