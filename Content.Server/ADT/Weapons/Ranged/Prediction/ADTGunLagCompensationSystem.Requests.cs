using System.Linq;
using Content.Server.Weapons.Ranged.Systems;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Weapons.Ranged.Prediction;

public sealed partial class ADTGunLagCompensationSystem
{
    [Dependency] private GunSystem _gun = default!;

    private const int MaxRequestDelay = 4;

    private readonly Dictionary<ICommonSession, DelayedRequest> _delayed = new();

    private readonly record struct DelayedRequest(RequestShootEvent Message, GameTick Received);

    public bool WaitsForRequest(EntityUid gun, GunComponent comp)
    {
        return _enabled
               && comp.NextFire + _timing.TickPeriod * MaxRequestDelay > _timing.CurTime
               && GetSession(Transform(gun).ParentUid) != null;
    }

    private void DelayEarlyRequest(RequestShootEvent msg, ICommonSession session)
    {
        _delayed.Remove(session);

        if (!_enabled || !TryComp<GunComponent>(GetEntity(msg.Gun), out var gun))
            return;

        var early = gun.NextFire - _timing.CurTime;
        if (early > TimeSpan.Zero && early <= _timing.TickPeriod * MaxRequestDelay)
            _delayed[session] = new DelayedRequest(msg, _timing.CurTick);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_delayed.Count == 0)
            return;

        foreach (var (session, request) in _delayed.ToArray())
        {
            if (_timing.CurTick.Value - request.Received.Value > MaxRequestDelay
                || !TryComp<GunComponent>(GetEntity(request.Message.Gun), out var gun))
            {
                _delayed.Remove(session);
                continue;
            }

            if (gun.NextFire > _timing.CurTime)
                continue;

            _delayed.Remove(session);
            StoreRequest(request.Message, session);
            _gun.RepeatShootRequest(request.Message, session);
        }
    }
}
