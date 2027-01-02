using System.Numerics;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Events;
using Content.Shared.ADT.Rift;
using Content.Shared.ADT.Salvage.Components;
using Content.Shared.ADT.Segmented.Components;
using Content.Shared.Humanoid;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Shuttles.Components;
using Content.Shared.Station.Components;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Spawners;

namespace Content.Server.ADT.SpaceWhale;

public sealed partial class ADTSpaceWhaleSystem
{
    [Dependency] private ADTSpaceWhaleTerritorySystem _territory = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    private const int RiftAttempts = 12;
    private const float RiftClearance = 10f;

    private readonly List<Entity<MapGridComponent>> _nearGrids = new();

    private void InitializeHunt()
    {
        SubscribeLocalEvent<FTLStartedEvent>(OnFtlStarted);
    }

    public void Send(Entity<ADTSpaceWhaleComponent?> ent, EntityUid prey)
    {
        if (!Resolve(ent, ref ent.Comp))
            return;

        ent.Comp.Summoned = true;
        ent.Comp.Prey = prey;
        ent.Comp.ForgetAt = _timing.CurTime + ent.Comp.ForgetTime;
    }

    private bool IsPeaceful(Entity<ADTSpaceWhaleComponent> ent)
    {
        return ent.Comp.Leaving
               || !ent.Comp.Fighting && !ent.Comp.Hunting && !HasComp<ActorComponent>(ent);
    }

    private void UpdateHunt(Entity<ADTSpaceWhaleComponent> ent, TransformComponent xform)
    {
        var whale = ent.Comp;

        if (whale.Leaving || HasComp<ActorComponent>(ent))
            return;

        UpdatePrey(ent);

        if (whale.Prey is not { } prey)
            return;

        if (CanHunt(ent, prey))
        {
            whale.ForgetAt = _timing.CurTime + whale.ForgetTime;

            if (!whale.Fighting)
                UpdateWarning(ent, prey);
            else if (whale.RiftAt == null)
                Chase(ent, xform, prey);

            return;
        }

        var retreated = HasRetreated(prey);
        var limit = _timing.CurTime + (retreated ? whale.RetreatTime : whale.ForgetTime);

        if (whale.ForgetAt is not { } forgetAt || forgetAt > limit)
        {
            whale.ForgetAt = limit;
            return;
        }

        if (_timing.CurTime >= forgetAt)
            LosePrey(ent, prey, retreated);
    }

    private void UpdatePrey(Entity<ADTSpaceWhaleComponent> ent)
    {
        var whale = ent.Comp;

        if (_megafauna.TryGetTarget(ent, out var target)
            && !_mobState.IsDead(target.Value)
            && (whale.Prey == null || whale.Fighting && HasComp<HumanoidProfileComponent>(target.Value)))
        {
            whale.Prey = target;
        }

        if (whale.Prey is not { } prey || _timing.CurTime < whale.NextCrewCheck)
            return;

        whale.NextCrewCheck = _timing.CurTime + whale.CrewCheckInterval;

        var valid = CanHunt(ent, prey);
        var grid = TerminatingOrDeleted(prey) ? null : Transform(prey).GridUid;

        if (valid && (whale.Fighting || whale.PreyGrid == null || whale.PreyGrid == grid))
        {
            whale.PreyGrid = grid;
            return;
        }

        if (FindCrewmate(ent, prey, valid) is { } crewmate)
            whale.Prey = crewmate;
        else if (valid)
            whale.PreyGrid = grid;
    }

    private EntityUid? FindCrewmate(Entity<ADTSpaceWhaleComponent> ent, EntityUid prey, bool aboardOnly)
    {
        var origin = _transform.GetMapCoordinates(TerminatingOrDeleted(prey) ? ent.Owner : prey);
        var closest = ent.Comp.CrewRange;
        EntityUid? found = null;

        var query = EntityQueryEnumerator<HumanoidProfileComponent, MobStateComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var mobState, out var xform))
        {
            if (uid == prey || mobState.CurrentState != MobState.Alive || !CanHunt(ent, uid))
                continue;

            if (ent.Comp.PreyGrid != null && xform.GridUid == ent.Comp.PreyGrid)
                return uid;

            if (aboardOnly || xform.MapID != origin.MapId)
                continue;

            var distance = (_transform.GetWorldPosition(xform) - origin.Position).Length();

            if (distance > closest)
                continue;

            closest = distance;
            found = uid;
        }

        return found;
    }

    private bool CanHunt(Entity<ADTSpaceWhaleComponent> ent, EntityUid prey)
    {
        if (TerminatingOrDeleted(prey) || _mobState.IsDead(prey) || Transform(prey).MapUid is not { } map)
            return false;

        if (!ent.Comp.Fighting && map != Transform(ent).MapUid)
            return false;

        if (!ent.Comp.Fighting && !ent.Comp.Summoned)
            return true;

        if (HasComp<FTLMapComponent>(map))
            return !HasComp<EmergencyShuttleComponent>(Transform(prey).GridUid);

        return !HasComp<MapGridComponent>(map)
               && _territory.IsHuntingGround(map, _transform.GetWorldPosition(prey), map == ent.Comp.HomeMap);
    }

    private bool HasRetreated(EntityUid prey)
    {
        return !TerminatingOrDeleted(prey)
               && !_mobState.IsDead(prey)
               && Transform(prey).MapUid is { } map
               && _territory.IsSafe(map, _transform.GetWorldPosition(prey));
    }

    private void LosePrey(Entity<ADTSpaceWhaleComponent> ent, EntityUid prey, bool retreated)
    {
        if (!ent.Comp.Summoned)
        {
            EndFight(ent);
            return;
        }

        if (retreated && IsPeaceful(ent))
            SpeakTo(ent, ent.Comp.RetreatLine, prey);

        ent.Comp.Leaving = true;
        EndFight(ent);
        EnsureComp<TimedDespawnComponent>(ent).Lifetime = (float) ent.Comp.LeaveTime.TotalSeconds;
    }

    private void UpdateWarning(Entity<ADTSpaceWhaleComponent> ent, EntityUid prey)
    {
        var whale = ent.Comp;

        if (whale.Hunting)
            return;

        whale.WarnUntil ??= _timing.CurTime + whale.WarnTime;

        var left = whale.WarnUntil.Value - _timing.CurTime;

        if (left <= TimeSpan.Zero)
        {
            whale.Hunting = true;
            Roar(ent);
            SpeakTo(ent, whale.HuntLine, prey);
            return;
        }

        if (whale.WarnedLines >= whale.WarnLines.Count
            || left > whale.WarnTime * (1f - (float) whale.WarnedLines / whale.WarnLines.Count))
        {
            return;
        }

        SpeakTo(ent, whale.WarnLines[whale.WarnedLines], prey);
        whale.WarnedLines++;
    }

    private void Chase(Entity<ADTSpaceWhaleComponent> ent, TransformComponent xform, EntityUid prey)
    {
        var preyXform = Transform(prey);

        if (preyXform.MapUid is not { } map || HasComp<FTLMapComponent>(map))
            return;

        var distance = (_transform.GetWorldPosition(preyXform) - xform.LocalPosition).Length();

        if (map == xform.MapUid && distance <= ent.Comp.RiftDistance)
        {
            if (!_megafauna.TryGetTarget(ent, out _) && TryComp<MegafaunaComponent>(ent, out var megafauna))
                _megafauna.TryAggro((ent.Owner, megafauna), prey);

            return;
        }

        if (_timing.CurTime < ent.Comp.NextRift)
            return;

        if (TryFindRiftSpot(ent.Comp, prey, preyXform.MapID, out var spot))
            OpenRift(ent, spot, ent.Comp.RiftDelay);
        else
            ent.Comp.NextRift = _timing.CurTime + ent.Comp.RiftDelay;
    }

    private bool TryFindRiftSpot(ADTSpaceWhaleComponent whale, EntityUid prey, MapId map, out MapCoordinates spot)
    {
        var center = _transform.GetWorldPosition(prey);
        var velocity = _physics.GetMapLinearVelocity(prey);
        var range = whale.RiftRange;

        if (TryGetGrid(prey, out var grid))
        {
            center = GetGridCenter(grid);
            range += grid.Comp.LocalAABB.Size.Length() / 2f;
        }

        center += velocity * (float) whale.RiftDelay.TotalSeconds;

        var angle = velocity.LengthSquared() > 1f ? velocity.ToAngle() : _random.NextAngle();

        for (var i = 0; i < RiftAttempts; i++)
        {
            spot = new MapCoordinates(center + angle.ToVec() * range, map);

            _nearGrids.Clear();
            var near = _nearGrids;
            _map.FindGridsIntersecting(map, Box2.CenteredAround(spot.Position, new Vector2(RiftClearance * 2f)), ref near, includeMap: false);

            if (near.Count == 0)
                return true;

            angle = _random.NextAngle();
        }

        spot = default;
        return false;
    }

    private void OpenRift(Entity<ADTSpaceWhaleComponent> ent, MapCoordinates spot, TimeSpan delay)
    {
        var whale = ent.Comp;

        FinishAttack(ent);
        CloseRift(whale);

        whale.RiftAt = _timing.CurTime + delay;

        if (whale.RiftPrototype is not { } proto)
            return;

        var rift = Spawn(proto, spot);
        var lifetime = (float) (delay + whale.RiftLinger).TotalSeconds;

        if (TryComp<ADTRiftComponent>(rift, out var comp))
        {
            comp.Lifetime = lifetime;
            Dirty(rift, comp);
        }

        EnsureComp<TimedDespawnComponent>(rift).Lifetime = lifetime;
        _audio.PlayPvs(whale.RiftSound, rift);

        whale.Rift = rift;
        _pvs.AddGlobalOverride(rift);
    }

    private void CloseRift(ADTSpaceWhaleComponent whale)
    {
        QueueDel(whale.Rift);
        whale.Rift = null;
        whale.RiftAt = null;
    }

    private bool UpdateRift(Entity<ADTSpaceWhaleComponent, ADTSegmentedComponent> ent, TransformComponent xform)
    {
        var whale = ent.Comp1;

        if (whale.RiftAt is not { } opens || _timing.CurTime < opens)
            return false;

        whale.RiftAt = null;
        whale.NextRift = _timing.CurTime + whale.RiftCooldown;

        if (whale.Rift is not { } rift || TerminatingOrDeleted(rift) || Transform(rift).MapUid is not { } map)
            return false;

        whale.Rift = null;

        if (whale.Prey is not { } prey || !CanHunt((ent.Owner, whale), prey) || Transform(prey).MapUid != map)
            return false;

        var hyperspace = HasComp<FTLMapComponent>(map);
        var hasGrid = TryGetGrid(prey, out var grid);
        var position = _transform.GetWorldPosition(rift);
        var direction = (hasGrid ? GetGridCenter(grid) : _transform.GetWorldPosition(prey)) - position;

        direction = direction.LengthSquared() > 0.01f ? Vector2.Normalize(direction) : whale.Direction;

        LeaveRift(ent, xform, new EntityCoordinates(map, position), direction);
        whale.InHyperspace = hyperspace;
        whale.Speed = whale.ChaseSpeed;
        whale.FrameVelocity = hasGrid ? GetGridVelocity(grid) : Vector2.Zero;

        _audio.PlayPvs(whale.BreachSound, ent);

        if (hyperspace)
        {
            if (hasGrid)
                StartBite((ent.Owner, whale), grid);

            return true;
        }

        SpeakTo(ent.Owner, whale.RiftLine, prey);

        if (hasGrid && !HasComp<BecomesStationComponent>(grid.Owner))
            StartRam((ent.Owner, whale), grid);

        return true;
    }

    private void LeaveRift(
        Entity<ADTSpaceWhaleComponent, ADTSegmentedComponent> ent,
        TransformComponent xform,
        EntityCoordinates coordinates,
        Vector2 direction)
    {
        var (uid, whale, segmented) = ent;

        whale.Direction = direction;
        segmented.MoveDirection = direction;

        _transform.SetCoordinates(uid, xform, coordinates, rotation: direction.ToWorldAngle());
        _segmented.GatherAll((uid, segmented), xform);

        whale.LastPosition = xform.LocalPosition;
        whale.Overshooting = false;

        ResetTrail(whale);
    }

    private void OnFtlStarted(ref FTLStartedEvent args)
    {
        if (HasComp<EmergencyShuttleComponent>(args.Entity)
            || HasComp<BecomesStationComponent>(args.Entity)
            || !TryComp<FTLComponent>(args.Entity, out var ftl)
            || !TryComp<MapGridComponent>(args.Entity, out var grid))
        {
            return;
        }

        var shuttle = new Entity<MapGridComponent>(args.Entity, grid);
        var departure = Vector2.Transform(grid.LocalAABB.Center, args.FTLFrom);

        var query = EntityQueryEnumerator<ADTSpaceWhaleComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var whale, out var xform))
        {
            if (!IsFighting(uid)
                || xform.MapUid != args.FromMapUid
                || whale.Prey is not { } prey
                || TerminatingOrDeleted(prey)
                || Transform(prey).GridUid != args.Entity
                || (departure - xform.LocalPosition).Length() > whale.BiteChaseRange
                || ftl.StateTime.End - _timing.CurTime < whale.BiteRiftDelay + whale.BiteWindup + whale.BiteReserve)
            {
                continue;
            }

            var behind = GetGridCenter(shuttle) - GetHeading(args.Entity) * (grid.LocalAABB.Height / 2f + whale.BiteRiftOffset);
            OpenRift((uid, whale), new MapCoordinates(behind, Transform(args.Entity).MapID), whale.BiteRiftDelay);
            WarnRiders(args.Entity, whale.HyperspaceWarning);
        }
    }

    private void StartBite(Entity<ADTSpaceWhaleComponent> ent, Entity<MapGridComponent> grid)
    {
        BeginAttack(ent, ADTSpaceWhaleAttack.Bite);

        ent.Comp.AttackGrid = grid;
        ent.Comp.NextStep = _timing.CurTime + ent.Comp.BiteWindup;
        SetCharging(ent, true);

        _audio.PlayPvs(ent.Comp.RoarSound, ent);
        WarnRiders(grid, ent.Comp.BiteWarning);
    }

    private ADTSpaceWhaleCourse SteerBite(Entity<ADTSpaceWhaleComponent> ent, TransformComponent xform)
    {
        var whale = ent.Comp;

        if (!TryComp<MapGridComponent>(whale.AttackGrid, out var grid))
            return new ADTSpaceWhaleCourse(null, 0f);

        if (whale.Passing)
        {
            var (start, end) = GetRunPoints(whale);
            return new ADTSpaceWhaleCourse(end + Vector2.Normalize(end - start) * ExitLead - xform.LocalPosition, whale.BiteSpeed);
        }

        var heading = GetHeading(whale.AttackGrid);
        var offset = GetGridCenter((whale.AttackGrid, grid)) - xform.LocalPosition;

        if (whale.Executing)
            return new ADTSpaceWhaleCourse(offset, whale.BiteSpeed);

        var gap = Vector2.Dot(offset, heading) - grid.LocalAABB.Height / 2f - whale.BiteDistance;
        return new ADTSpaceWhaleCourse(offset + heading * MaxApproachLead, Math.Clamp(gap * 2f, 0f, whale.BiteSpeed));
    }

    private void HitBite(Entity<ADTSpaceWhaleComponent> ent, EntityUid grid, MapCoordinates nose)
    {
        var whale = ent.Comp;

        Crash(ent, grid, nose, whale.BiteRadius, whale.BiteWallFraction, whale.BiteStructureFraction, whale.BitePush);
        StartPass(ent, grid, nose);

        if (whale.Prey is { } prey && !TerminatingOrDeleted(prey))
            SpeakTo(ent, whale.BiteLine, prey);
    }

    private void StartPass(Entity<ADTSpaceWhaleComponent> ent, EntityUid grid, MapCoordinates nose)
    {
        var whale = ent.Comp;

        if (!TryComp<MapGridComponent>(grid, out var comp))
        {
            FinishAttack(ent);
            return;
        }

        var matrix = _transform.GetInvWorldMatrix(grid);
        var direction = Vector2.Normalize(Vector2.TransformNormal(whale.Direction, matrix));
        var start = Vector2.Transform(nose.Position - whale.Direction * whale.HeadReach, matrix);
        var bounds = comp.LocalAABB;
        var reach = (Math.Abs(direction.X) * bounds.Width + Math.Abs(direction.Y) * bounds.Height) / 2f;
        var length = Vector2.Dot(bounds.Center - start, direction) + reach + whale.HeadReach;

        whale.Passing = true;
        whale.AttackStart = _timing.CurTime;
        whale.RunStart = start;
        whale.RunEnd = start + direction * Math.Max(length, whale.BreachDistance);

        OpenSurface(whale, grid, whale.RunStart, whale.RunEnd);
        SetCharging(ent, false);
    }

    private void UpdatePass(Entity<ADTSpaceWhaleComponent> ent, TransformComponent xform)
    {
        var whale = ent.Comp;
        var position = Vector2.Transform(xform.LocalPosition, _transform.GetInvWorldMatrix(whale.AttackGrid));
        var run = whale.RunEnd - whale.RunStart;
        var length = run.Length();

        if (Vector2.Dot(position - whale.RunStart, run / length) < length)
            return;

        whale.Passed = true;
        whale.CoastUntil = whale.Travelled + whale.BiteCoast;
        FinishAttack(ent);
    }

    private Vector2 GetHeading(EntityUid grid)
    {
        var velocity = GetGridVelocity(grid);
        return velocity.LengthSquared() > 1f ? Vector2.Normalize(velocity) : Vector2.UnitY;
    }

    private bool TryGetGrid(EntityUid uid, out Entity<MapGridComponent> grid)
    {
        grid = default;
        var xform = Transform(uid);

        if (xform.GridUid is not { } gridUid || gridUid == xform.MapUid || !TryComp<MapGridComponent>(gridUid, out var comp))
            return false;

        grid = (gridUid, comp);
        return true;
    }

    private void WarnRiders(EntityUid grid, LocId warning)
    {
        var message = Loc.GetString(warning);
        CollectRiders(grid);

        foreach (var rider in _riders)
        {
            _popup.PopupEntity(message, rider, rider, PopupType.LargeCaution);
        }
    }

    private void SpeakTo(EntityUid uid, LocId line, EntityUid listener)
    {
        if (TryGetGrid(listener, out var grid))
        {
            CollectRiders(grid);
        }
        else
        {
            _riders.Clear();
            _riders.Add(listener);
        }

        _megafauna.SpeakTo(uid, Loc.GetString(line), _riders);
    }
}
