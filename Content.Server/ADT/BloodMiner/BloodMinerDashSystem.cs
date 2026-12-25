using Content.Server.ADT.Salvage.Systems;
using Content.Shared.ADT.BloodMiner;
using Content.Shared.Mobs.Systems;
using Content.Shared.Throwing;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Timing;

namespace Content.Server.ADT.BloodMiner;

public sealed class BloodMinerDashSystem : EntitySystem
{
    [Dependency] private ADTMegafaunaChargeSystem _charge = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private ThrowingSystem _throwing = default!;

    public bool TryDash(Entity<BloodMinerComponent> ent, MapCoordinates target)
    {
        var now = _timing.CurTime;
        if (now < ent.Comp.NextDashAt)
            return false;

        if (_mobState.IsDead(ent))
            return false;

        var origin = _transform.GetMapCoordinates(ent);
        if (origin.MapId == MapId.Nullspace || origin.MapId != target.MapId)
            return false;

        var diff = target.Position - origin.Position;
        var distance = diff.Length();
        if (distance < 0.01f)
            return false;

        var direction = diff / distance;

        var dashDistance = Math.Min(ent.Comp.DashRange, distance - 1f);
        if (dashDistance < 1f)
            return false;

        dashDistance = _charge.GetClearDistance(ent, origin, direction, dashDistance, 0.5f);

        if (dashDistance < 1f)
            return false;

        if (ent.Comp.DashSmokeProto is { } smoke)
            Spawn(smoke, origin);

        _audio.PlayPvs(ent.Comp.DashSound, ent);
        _throwing.TryThrow(
            ent.Owner,
            direction * dashDistance,
            ent.Comp.DashSpeed,
            animated: false,
            playSound: false,
            doSpin: false,
            compensateFriction: true);

        ent.Comp.NextDashAt = now + ent.Comp.DashCooldown;
        Dirty(ent);
        return true;
    }
}
