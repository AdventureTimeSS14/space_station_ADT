using System.Numerics;
using Content.Server.ADT.Salvage.Systems;
using Content.Shared.ADT.Segmented.Components;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Components;

namespace Content.Server.ADT.SpaceWhale;

public sealed partial class ADTSpaceWhaleSystem
{
    [Dependency] private MegafaunaSystem _megafauna = default!;

    private const float MaxOvershootFactor = 2.5f;
    private const float FarOrbitFactor = 2.5f;
    private const float MinApproachSpeed = 10f;
    private const float LateApproachSpeed = 16f;
    private const float ApproachLeadFactor = 0.6f;
    private const float MaxApproachLead = 12f;
    private const float ExitLead = 8f;

    private void Swim(Entity<ADTSpaceWhaleComponent, ADTSegmentedComponent> ent, TransformComponent xform, float frameTime)
    {
        var (uid, whale, segmented) = ent;
        var attacking = whale.InHyperspace
                        || whale.Attack is ADTSpaceWhaleAttack.Emerge or ADTSpaceWhaleAttack.Bite
                        || whale.Attack == ADTSpaceWhaleAttack.Ram && whale.Executing;

        UpdateFrame((uid, whale), xform, frameTime);

        var course = GetCourse((uid, whale), xform, frameTime);
        var speed = Math.Min(course.Speed, whale.MaxSpeed);

        if (_timing.CurTime < whale.SlowedUntil && whale.Attack != ADTSpaceWhaleAttack.Emerge)
            speed *= whale.SlowFactor;

        if (course.Heading is { } heading)
        {
            var current = whale.Direction.ToAngle();
            var turn = Angle.ShortestDistance(current, heading.ToAngle()).Theta;
            var rate = attacking ? whale.AttackTurnRate.Theta : whale.TurnRate.Theta;
            var limit = Math.Min(rate, whale.Speed / whale.MinTurnRadius) * frameTime;
            turn = Math.Clamp(turn, -limit, limit);
            whale.Direction = new Angle(current.Theta + turn).ToVec();
            whale.Coil += (float) turn;
        }

        var change = (attacking ? whale.AttackAcceleration : whale.Acceleration) * frameTime;
        whale.Speed += Math.Clamp(speed - whale.Speed, -change, change);

        var wiggle = attacking ? 0f : (float) whale.Wiggle.Theta * MathF.Sin(whale.Travelled * whale.WiggleFrequency);
        var direction = new Angle(whale.Direction.ToAngle().Theta + wiggle).ToVec();
        var travelled = LimitSpeed(whale, direction) * frameTime;
        var shift = whale.FrameVelocity * frameTime;

        if (travelled <= 0.0001f && shift.LengthSquared() <= 0.0000001f)
            return;

        _segmented.Shift((uid, segmented), shift, xform);
        _transform.SetLocalPositionRotation(uid, xform.LocalPosition + shift + direction * travelled, direction.ToWorldAngle(), xform);

        whale.Travelled += travelled;
        Uncoil((uid, whale), travelled);
        whale.LastPosition = xform.LocalPosition;
    }

    private void Uncoil(Entity<ADTSpaceWhaleComponent> ent, float travelled)
    {
        var whale = ent.Comp;
        var relief = travelled * whale.CoilRelief;

        whale.Coil -= Math.Clamp(whale.Coil, -relief, relief);

        if (Math.Abs(whale.Coil) < whale.CoilLimit.Theta)
            return;

        whale.Coil = 0f;
        whale.OrbitSide = 0f;
        whale.CoastUntil = whale.Travelled + whale.CoilEscape;

        if (whale.Attack == ADTSpaceWhaleAttack.Emerge && !whale.Executing)
            FinishAttack(ent);
    }

    private void UpdateFrame(Entity<ADTSpaceWhaleComponent> ent, TransformComponent xform, float frameTime)
    {
        var whale = ent.Comp;
        var wanted = Vector2.Zero;

        if (GetFrameGrid(ent, xform) is { } grid)
        {
            wanted = GetGridVelocity(grid);
            var limit = GetSpeedLimit(whale) * whale.FrameLimitFactor;

            if (wanted.Length() > limit)
                wanted = Vector2.Normalize(wanted) * limit;
        }

        whale.FrameVelocity = Vector2.Lerp(whale.FrameVelocity, wanted, Math.Min(1f, whale.FrameRate * frameTime));
    }

    private EntityUid? GetFrameGrid(Entity<ADTSpaceWhaleComponent> ent, TransformComponent xform)
    {
        var whale = ent.Comp;

        if (whale.Leaving || _mobState.IsDead(ent))
            return null;

        if (whale.Attack is ADTSpaceWhaleAttack.Emerge or ADTSpaceWhaleAttack.Ram or ADTSpaceWhaleAttack.Bite)
            return whale.AttackGrid;

        if (whale.InHyperspace && whale.Passed)
            return whale.AttackGrid;

        if (whale.InHyperspace || !TryGetTargetGrid(ent, out var grid))
            return null;

        var range = grid.Comp.LocalAABB.Size.Length() / 2f + whale.FrameRange;
        return (GetGridCenter(grid) - xform.LocalPosition).Length() <= range ? grid.Owner : null;
    }

    private static float GetSpeedLimit(ADTSpaceWhaleComponent whale)
    {
        return whale.Fighting ? whale.MaxTotalSpeed : whale.ChaseSpeed;
    }

    private static float LimitSpeed(ADTSpaceWhaleComponent whale, Vector2 direction)
    {
        var limit = GetSpeedLimit(whale);
        var frame = whale.FrameVelocity;
        var along = Vector2.Dot(direction, frame);
        var root = along * along + limit * limit - frame.LengthSquared();

        return Math.Clamp(whale.Speed, 0f, Math.Max(0f, MathF.Sqrt(Math.Max(0f, root)) - along));
    }

    private ADTSpaceWhaleCourse GetCourse(Entity<ADTSpaceWhaleComponent> ent, TransformComponent xform, float frameTime)
    {
        var whale = ent.Comp;

        if (_mobState.IsDead(ent))
            return new ADTSpaceWhaleCourse(null, whale.OverHull ? whale.CruiseSpeed : 0f);

        if (whale.Leaving)
            return new ADTSpaceWhaleCourse(null, whale.ChaseSpeed);

        switch (whale.Attack)
        {
            case ADTSpaceWhaleAttack.Emerge:
                return SteerEmerge(ent, xform);
            case ADTSpaceWhaleAttack.Ram when whale.Executing:
                return SteerRam(ent, xform);
            case ADTSpaceWhaleAttack.Bite:
                return SteerBite(ent, xform);
        }

        if (whale.InHyperspace)
            return new ADTSpaceWhaleCourse(null, whale.Passed && whale.Travelled < whale.CoastUntil ? whale.BiteSpeed : 0f);

        if (whale.Travelled < whale.CoastUntil)
            return new ADTSpaceWhaleCourse(null, whale.ChaseSpeed);

        if ((whale.Fighting || IsPeaceful(ent)) && TryGetOrbit(ent, out var center, out var radius))
            return SteerOrbit(ent, xform, center, radius);

        return Pursue(ent, xform, frameTime);
    }

    private bool TryGetOrbit(Entity<ADTSpaceWhaleComponent> ent, out Vector2 center, out float radius)
    {
        center = default;
        radius = 0f;

        var padding = ent.Comp.Fighting ? 0f : ent.Comp.WarnOrbitPadding;

        if (TryGetTargetGrid(ent, out var grid))
        {
            center = GetGridCenter(grid);
            radius = GetOrbitRadius(ent.Comp, grid) + padding;
            return true;
        }

        if (ent.Comp.Fighting || !TryGetQuarry(ent, out var quarry))
            return false;

        center = _transform.GetMapCoordinates(quarry).Position;
        radius = ent.Comp.OrbitPadding + padding;
        return true;
    }

    private ADTSpaceWhaleCourse SteerOrbit(Entity<ADTSpaceWhaleComponent> ent, TransformComponent xform, Vector2 center, float radius)
    {
        var whale = ent.Comp;
        var diff = center - xform.LocalPosition;
        var distance = diff.Length();

        if (distance < 0.1f)
            return new ADTSpaceWhaleCourse(null, whale.OrbitSpeed);

        var inward = diff / distance;

        if (whale.OrbitSide == 0f)
            whale.OrbitSide = Vector2Helpers.Cross(inward, whale.Direction) >= 0f ? 1f : -1f;

        var tangent = new Vector2(-inward.Y, inward.X) * whale.OrbitSide;
        var pull = Math.Clamp((distance - radius) / (radius * 0.5f), -1f, 1f);
        var speed = distance > radius * FarOrbitFactor ? whale.ChaseSpeed : whale.OrbitSpeed;

        return new ADTSpaceWhaleCourse(tangent * MathF.Sqrt(1f - pull * pull) + inward * pull, speed);
    }

    private static float GetOrbitRadius(ADTSpaceWhaleComponent whale, Entity<MapGridComponent> grid)
    {
        return grid.Comp.LocalAABB.Size.Length() / 2f + whale.OrbitPadding;
    }

    private void PassThrough(ADTSpaceWhaleComponent whale, EntityUid grid)
    {
        whale.OrbitSide = 0f;

        if (TryComp<MapGridComponent>(grid, out var comp))
            whale.CoastUntil = whale.Travelled + GetOrbitRadius(whale, (grid, comp));
    }

    private ADTSpaceWhaleCourse SteerEmerge(Entity<ADTSpaceWhaleComponent> ent, TransformComponent xform)
    {
        var whale = ent.Comp;
        var (start, end) = GetRunPoints(whale);
        var direction = Vector2.Normalize(end - start);

        if (whale.Executing)
            return new ADTSpaceWhaleCourse(end + direction * ExitLead - xform.LocalPosition, whale.EmergeSpeed);

        var offset = xform.LocalPosition - start;
        var progress = Vector2.Dot(offset, direction);
        var distance = offset.Length();
        var lead = progress > EntryTolerance ? MaxApproachLead : Math.Min(distance * ApproachLeadFactor, MaxApproachLead);
        var aim = start - direction * lead - xform.LocalPosition;

        if (aim.LengthSquared() < 0.25f || distance < EntryTolerance && progress <= EntryTolerance)
            aim = direction;

        var remaining = (float) (whale.AttackStart + whale.EmergeTelegraph - _timing.CurTime).TotalSeconds;
        var speed = remaining > 0.05f
            ? Math.Clamp(distance / remaining, MinApproachSpeed, whale.MaxSpeed)
            : LateApproachSpeed;

        return new ADTSpaceWhaleCourse(aim, speed);
    }

    private ADTSpaceWhaleCourse SteerRam(Entity<ADTSpaceWhaleComponent> ent, TransformComponent xform)
    {
        var whale = ent.Comp;

        if (!TryComp<MapGridComponent>(whale.AttackGrid, out var grid))
            return new ADTSpaceWhaleCourse(null, whale.OrbitSpeed);

        return new ADTSpaceWhaleCourse(GetGridCenter((whale.AttackGrid, grid)) - xform.LocalPosition, whale.RamSpeed);
    }

    private ADTSpaceWhaleCourse Pursue(Entity<ADTSpaceWhaleComponent> ent, TransformComponent xform, float frameTime)
    {
        var whale = ent.Comp;

        if (!TryGetDestination(ent, out var destination))
        {
            var wander = new Angle(whale.Direction.ToAngle().Theta + whale.WanderTurn.Theta * frameTime).ToVec();
            return new ADTSpaceWhaleCourse(wander, whale.CruiseSpeed);
        }

        var diff = destination - xform.LocalPosition;
        var distance = diff.Length();

        if (whale.Overshooting)
        {
            var travelled = whale.Travelled - whale.OvershootStart;

            if (distance < whale.OvershootDistance && travelled < whale.OvershootDistance * MaxOvershootFactor)
                return new ADTSpaceWhaleCourse(null, whale.ChaseSpeed);

            whale.Overshooting = false;
            whale.Struck.Clear();
        }

        var turnRadius = Math.Max(whale.MinTurnRadius, whale.Speed / (float) whale.TurnRate.Theta);

        if (distance > whale.PassDistance && (distance > turnRadius || Vector2.Dot(diff, whale.Direction) > 0f))
            return new ADTSpaceWhaleCourse(diff, whale.ChaseSpeed);

        whale.Overshooting = true;
        whale.OvershootStart = whale.Travelled;
        return new ADTSpaceWhaleCourse(null, whale.ChaseSpeed);
    }

    private Vector2 GetGridCenter(Entity<MapGridComponent> grid)
    {
        return Vector2.Transform(grid.Comp.LocalAABB.Center, _transform.GetWorldMatrix(grid.Owner));
    }

    private Vector2 GetGridVelocity(EntityUid grid)
    {
        return TryComp<PhysicsComponent>(grid, out var body) ? body.LinearVelocity : Vector2.Zero;
    }

    private (Vector2 Start, Vector2 End) GetRunPoints(ADTSpaceWhaleComponent whale)
    {
        var matrix = _transform.GetWorldMatrix(whale.AttackGrid);
        return (Vector2.Transform(whale.RunStart, matrix), Vector2.Transform(whale.RunEnd, matrix));
    }

    private bool TryGetQuarry(EntityUid uid, out EntityUid quarry)
    {
        quarry = default;

        if (!TryComp<ADTSpaceWhaleComponent>(uid, out var whale))
            return false;

        var hasPrey = whale.Prey is { } prey
                      && !TerminatingOrDeleted(prey)
                      && !_mobState.IsDead(prey)
                      && Transform(prey).MapUid == Transform(uid).MapUid;

        if (hasPrey && !whale.Fighting)
        {
            quarry = whale.Prey!.Value;
            return true;
        }

        if (_megafauna.TryGetTarget(uid, out var target) && !_mobState.IsDead(target.Value))
        {
            quarry = target.Value;
            return true;
        }

        if (!hasPrey)
            return false;

        quarry = whale.Prey!.Value;
        return true;
    }

    private bool TryGetTargetGrid(EntityUid uid, out Entity<MapGridComponent> grid)
    {
        grid = default;
        return TryGetQuarry(uid, out var quarry) && TryGetGrid(quarry, out grid);
    }

    private bool TryGetDestination(EntityUid uid, out Vector2 destination)
    {
        destination = default;

        if (!TryGetQuarry(uid, out var quarry))
            return false;

        destination = _transform.GetMapCoordinates(quarry).Position;
        return true;
    }

    private readonly record struct ADTSpaceWhaleCourse(Vector2? Heading, float Speed);
}
