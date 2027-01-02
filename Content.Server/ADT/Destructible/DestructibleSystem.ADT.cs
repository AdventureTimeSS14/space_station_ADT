using System.Linq;
using Content.Server.Destructible.Thresholds;
using Content.Server.Destructible.Thresholds.Behaviors;
using Content.Shared.ADT.Destructible;

namespace Content.Server.Destructible;

public sealed partial class DestructibleSystem
{
    private bool CanBurnBody(EntityUid uid, DamageThreshold threshold)
    {
        if (!threshold.Behaviors.Any(behavior => behavior is BurnBodyBehavior))
            return true;

        var ev = new ADTBurnBodyAttemptEvent();
        RaiseLocalEvent(uid, ref ev);
        return !ev.Cancelled;
    }
}
