using System.Numerics;
using Content.Shared.ADT.Heretic.Components;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Whitelist;
using Robust.Shared.Map;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Timing;

namespace Content.Shared.ADT.Heretic.Systems;

public abstract partial class SharedFleshWormSystem : EntitySystem
{
    [Dependency] protected SharedTransformSystem TransformSystem = default!;
    [Dependency] protected IGameTiming Timing = default!;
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
        args.Handled = true;
        ent.Comp.PreventSegmentCollide = true;

        var coords = Transform(ent).Coordinates;
        var netCoords = GetNetCoordinates(coords);

        foreach (var netSeg in ent.Comp.TailSegments)
        {
            if (!TryGetEntity(netSeg, out var seg) || !SegmentQuery.TryComp(seg.Value, out var segComp))
                continue;

            segComp.Coords = netCoords;
            TransformSystem.SetCoordinates(seg.Value, coords);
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
            if (comp.TailSegments.Count == 0)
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
        var headPos = xform.Coordinates;
        var lastPos = GetCoordinates(comp.LastPos);

        if (headPos == lastPos)
            return;

        comp.LastPos = GetNetCoordinates(headPos);

        Angle? headRot = null;
        var prevCoords = headPos;

        for (var i = 0; i < comp.TailSegments.Count; i++)
        {
            if (!TryGetEntity(comp.TailSegments[i], out var segment) ||
                !SegmentQuery.TryComp(segment.Value, out var segmentComp))
                continue;

            var segPos = GetCoordinates(segmentComp.Coords);
            var toTarget = segPos is not { } pos
                ? Vector2.Zero
                : prevCoords.Position - TransformSystem.WithEntityId(pos, prevCoords.EntityId).Position;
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

            var netDesired = GetNetCoordinates(desiredPos);
            segmentComp.Coords = netDesired;
            segmentComp.WorldRotation = nextRot;

            Dirty(segment.Value, segmentComp);
            ResetSegmentPosition((segment.Value, segmentComp));

            prevCoords = desiredPos;
        }

        if (headRot is { } rot)
            TransformSystem.SetWorldRotation(uid, rot);

        Dirty(uid, comp);
    }

    protected void ResetSegmentPosition(Entity<FleshWormSegmentComponent> segment)
    {
        TransformSystem.SetWorldRotation(segment, segment.Comp.WorldRotation);
        if (segment.Comp.Coords is not { } coords)
            return;

        TransformSystem.SetCoordinates(segment, GetCoordinates(coords));
        TransformSystem.AttachToGridOrMap(segment);
    }
}
