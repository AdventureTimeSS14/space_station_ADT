using System.Numerics;
using Content.Shared.ADT.Arena.Components;
using Content.Shared.Friction;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Network;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Controllers;
using Robust.Shared.Physics.Events;
using Robust.Shared.Timing;

namespace Content.Shared.ADT.Arena;

public sealed class ADTArenaKartController : VirtualController
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private ITileDefinitionManager _tileDefs = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private const float MinSpin = 5f;

    private readonly List<KartBody> _karts = new();

    public override void Initialize()
    {
        UpdatesAfter.Add(typeof(SharedMoverController));
        UpdatesAfter.Add(typeof(TileFrictionController));

        base.Initialize();

        SubscribeLocalEvent<ADTArenaKartComponent, StartCollideEvent>(OnCollide);
    }

    private void OnCollide(Entity<ADTArenaKartComponent> ent, ref StartCollideEvent args)
    {
        if (TryComp<ADTArenaKartPadComponent>(args.OtherEntity, out var pad))
        {
            EnterPad(ent, args.OtherEntity, pad);
            return;
        }

        if (!args.OurFixture.Hard || !args.OtherFixture.Hard)
            return;

        if (TryComp<ADTArenaKartObstacleComponent>(args.OtherEntity, out var obstacle))
        {
            HitObstacle(ent, args.OtherEntity, args.OtherBody, obstacle);
            return;
        }

        if (args.OtherBody.BodyType == BodyType.Static)
            HitWall(ent, args.WorldNormal);
    }

    private void EnterPad(Entity<ADTArenaKartComponent> ent, EntityUid padUid, ADTArenaKartPadComponent pad)
    {
        var kart = ent.Comp;

        kart.Speed *= pad.SpeedFactor;

        if (pad.Boost > TimeSpan.Zero)
        {
            kart.BoostUntil = _timing.CurTime + pad.Boost;
            kart.Speed = Math.Max(kart.Speed, kart.MaxSpeed * kart.BoostMultiplier);
        }

        if (pad.Spin != 0f)
        {
            var forward = _transform.GetWorldRotation(ent).ToWorldVec();
            var offset = _transform.GetWorldPosition(padUid) - _transform.GetWorldPosition(ent);
            var side = Cross(forward, offset) >= 0f ? -1f : 1f;
            kart.Spin += pad.Spin * side;
        }

        Dirty(ent);
    }

    private void HitObstacle(Entity<ADTArenaKartComponent> ent, EntityUid other, PhysicsComponent body, ADTArenaKartObstacleComponent obstacle)
    {
        var kart = ent.Comp;
        var impact = Math.Abs(kart.Speed);

        kart.Speed *= obstacle.SpeedFactor;
        Dirty(ent);

        if (body.BodyType != BodyType.Dynamic)
            return;

        var direction = _transform.GetWorldPosition(other) - _transform.GetWorldPosition(ent);

        if (direction.LengthSquared() < 0.0001f)
            return;

        var forward = _transform.GetWorldRotation(ent).ToWorldVec();
        var push = Vector2.Normalize(Vector2.Normalize(direction) + forward) * impact * obstacle.Kick;

        PhysicsSystem.SetLinearVelocity(other, push, body: body);
        PhysicsSystem.SetAngularVelocity(other, obstacle.KickSpin * (Cross(forward, direction) >= 0f ? 1f : -1f), body: body);
    }

    private void HitWall(Entity<ADTArenaKartComponent> ent, Vector2 normal)
    {
        var kart = ent.Comp;

        if (normal.LengthSquared() < 0.0001f || Math.Abs(kart.Speed) < 0.2f)
            return;

        normal = Vector2.Normalize(normal);

        var forward = _transform.GetWorldRotation(ent).ToWorldVec();
        var impact = Math.Abs(Vector2.Dot(forward, normal));

        kart.Speed *= 1f - impact * kart.WallSlowdown;

        if (impact > 0.9f)
        {
            kart.Speed = -kart.Speed * 0.3f;
        }
        else
        {
            var tangent = forward - normal * Vector2.Dot(forward, normal);
            kart.Spin += Math.Sign(Cross(forward, tangent)) * impact * kart.WallSteer;
        }

        kart.Knockback = Vector2.Zero;
        Dirty(ent);

        PlayBump(ent);
    }

    public override void UpdateBeforeSolve(bool prediction, float frameTime)
    {
        base.UpdateBeforeSolve(prediction, frameTime);

        _karts.Clear();

        var query = EntityQueryEnumerator<ADTArenaKartComponent, PhysicsComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var kart, out var physics, out var xform))
        {
            var active = !prediction || physics.Predict;
            var (position, rotation) = _transform.GetWorldPositionRotation(xform);

            _karts.Add(new KartBody(uid, kart, xform, position, rotation.ToWorldVec(), active));

            if (!active)
                continue;

            Drive(uid, kart, physics, xform, frameTime);
        }

        ResolveKarts();
    }

    private void Drive(EntityUid uid, ADTArenaKartComponent kart, PhysicsComponent physics, TransformComponent xform, float frameTime)
    {
        var throttle = 0f;
        var steer = 0f;
        var limit = 1f;

        if (TryComp<ADTArenaKartBotComponent>(uid, out var bot))
        {
            throttle = bot.Throttle;
            steer = bot.Steer;
            limit = bot.SpeedScale;
        }
        else if (TryComp<InputMoverComponent>(uid, out var mover))
        {
            var buttons = mover.HeldMoveButtons;

            if ((buttons & MoveButtons.Up) != 0)
                throttle += 1f;

            if ((buttons & MoveButtons.Down) != 0)
                throttle -= 1f;

            if ((buttons & MoveButtons.Left) != 0)
                steer += 1f;

            if ((buttons & MoveButtons.Right) != 0)
                steer -= 1f;
        }

        if (_timing.CurTime < kart.BoostUntil)
            limit *= kart.BoostMultiplier;
        else if (Offroad(kart, xform))
            limit *= kart.OffroadLimit;

        var speed = NextSpeed(kart, throttle, limit, frameTime);
        var knockback = kart.Knockback * Math.Max(0f, 1f - kart.BumpDecay * frameTime);
        var spin = kart.Spin * Math.Max(0f, 1f - kart.SpinDecay * frameTime);

        if (knockback.LengthSquared() < 0.0025f)
            knockback = Vector2.Zero;

        if (Math.Abs(spin) < MinSpin)
            spin = 0f;

        var turn = spin * frameTime;

        if (steer != 0f && speed != 0f)
        {
            var grip = Math.Clamp(Math.Abs(speed) / kart.GripSpeed, 0f, 1f);
            turn += steer * Math.Sign(speed) * grip * kart.TurnSpeed * frameTime;
        }

        if (turn != 0f)
            _transform.SetLocalRotation(uid, xform.LocalRotation + Angle.FromDegrees(turn), xform);

        if (!MathHelper.CloseTo(speed, kart.Speed) || knockback != kart.Knockback || !MathHelper.CloseTo(spin, kart.Spin))
        {
            kart.Speed = speed;
            kart.Knockback = knockback;
            kart.Spin = spin;
            Dirty(uid, kart);
        }

        var forward = _transform.GetWorldRotation(xform).ToWorldVec();
        PhysicsSystem.SetLinearVelocity(uid, forward * speed + knockback, body: physics);
        PhysicsSystem.SetAngularVelocity(uid, 0f, body: physics);
    }

    private bool Offroad(ADTArenaKartComponent kart, TransformComponent xform)
    {
        if (kart.OffroadTiles.Count == 0 || xform.GridUid is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
            return false;

        if (!_map.TryGetTileRef(gridUid, grid, xform.Coordinates, out var tile))
            return false;

        return kart.OffroadTiles.Contains(_tileDefs[tile.Tile.TypeId].ID);
    }

    private void ResolveKarts()
    {
        for (var i = 0; i < _karts.Count; i++)
        {
            for (var j = i + 1; j < _karts.Count; j++)
            {
                var a = _karts[i];
                var b = _karts[j];

                if ((!a.Active && !b.Active) || a.Xform.MapUid is not { } map || b.Xform.MapUid != map)
                    continue;

                if (Overlap(a, b, out var normal, out var depth))
                    Bump(a, b, normal, depth);
            }
        }
    }

    private static bool Overlap(KartBody a, KartBody b, out Vector2 normal, out float depth)
    {
        normal = Vector2.Zero;
        depth = float.MaxValue;

        var delta = a.Position - b.Position;
        var reach = a.Kart.HalfExtents.Length() + b.Kart.HalfExtents.Length();

        if (delta.LengthSquared() > reach * reach)
            return false;

        return TestAxis(a, b, delta, a.Forward, ref normal, ref depth)
            && TestAxis(a, b, delta, Perpendicular(a.Forward), ref normal, ref depth)
            && TestAxis(a, b, delta, b.Forward, ref normal, ref depth)
            && TestAxis(a, b, delta, Perpendicular(b.Forward), ref normal, ref depth);
    }

    private static bool TestAxis(KartBody a, KartBody b, Vector2 delta, Vector2 axis, ref Vector2 normal, ref float depth)
    {
        var overlap = Radius(a, axis) + Radius(b, axis) - Math.Abs(Vector2.Dot(delta, axis));

        if (overlap <= 0f)
            return false;

        if (overlap < depth)
        {
            depth = overlap;
            normal = Vector2.Dot(delta, axis) >= 0f ? axis : -axis;
        }

        return true;
    }

    private static float Radius(KartBody body, Vector2 axis)
    {
        var extents = body.Kart.HalfExtents;
        return extents.X * Math.Abs(Vector2.Dot(Perpendicular(body.Forward), axis)) + extents.Y * Math.Abs(Vector2.Dot(body.Forward, axis));
    }

    private void Bump(KartBody a, KartBody b, Vector2 normal, float depth)
    {
        var velocityA = a.Forward * a.Kart.Speed + a.Kart.Knockback;
        var velocityB = b.Forward * b.Kart.Speed + b.Kart.Knockback;
        var closing = Vector2.Dot(velocityA - velocityB, normal);
        var impulse = 0f;

        if (closing < 0f)
        {
            var restitution = (a.Kart.Restitution + b.Kart.Restitution) / 2f;
            impulse = -(1f + restitution) * closing / 2f;
        }

        var contact = (a.Position + b.Position) / 2f;

        if (a.Active)
            Push(a, velocityA + normal * impulse, normal * (depth / 2f), Cross(contact - a.Position, normal * impulse), impulse);

        if (b.Active)
            Push(b, velocityB - normal * impulse, -normal * (depth / 2f), Cross(contact - b.Position, -normal * impulse), impulse);
    }

    private void Push(KartBody body, Vector2 velocity, Vector2 shift, float torque, float impulse)
    {
        var kart = body.Kart;

        kart.Speed = Vector2.Dot(velocity, body.Forward);
        kart.Knockback = velocity - body.Forward * kart.Speed;
        kart.Spin += torque * kart.HitSpin;
        Dirty(body.Uid, kart);

        _transform.SetWorldPosition((body.Uid, body.Xform), body.Position + shift);

        if (impulse > 1f)
            PlayBump((body.Uid, kart));
    }

    private void PlayBump(Entity<ADTArenaKartComponent> ent)
    {
        if (_net.IsClient)
            return;

        var now = _timing.CurTime;

        if (now < ent.Comp.NextBump)
            return;

        ent.Comp.NextBump = now + ent.Comp.BumpCooldown;
        _audio.PlayPvs(ent.Comp.BumpSound, ent);
    }

    private static Vector2 Perpendicular(Vector2 vector)
    {
        return new Vector2(-vector.Y, vector.X);
    }

    private static float Cross(Vector2 a, Vector2 b)
    {
        return a.X * b.Y - a.Y * b.X;
    }

    private static float NextSpeed(ADTArenaKartComponent kart, float throttle, float limit, float frameTime)
    {
        var speed = kart.Speed;

        if (throttle > 0f)
        {
            var rate = speed < 0f ? kart.Braking : kart.Acceleration;
            var max = kart.MaxSpeed * limit * throttle;

            if (speed > max)
                return Math.Max(max, speed - kart.Drag * frameTime);

            return Math.Min(max, speed + rate * frameTime);
        }

        if (throttle < 0f)
        {
            var rate = speed > 0f ? kart.Braking : kart.Acceleration;
            return Math.Max(kart.ReverseSpeed * throttle, speed - rate * frameTime);
        }

        var drag = kart.Drag * frameTime;

        if (Math.Abs(speed) <= drag)
            return 0f;

        return speed - Math.Sign(speed) * drag;
    }

    private readonly record struct KartBody(
        EntityUid Uid,
        ADTArenaKartComponent Kart,
        TransformComponent Xform,
        Vector2 Position,
        Vector2 Forward,
        bool Active);
}
