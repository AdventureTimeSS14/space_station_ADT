using Content.Goobstation.Shared.LightDetection.Components;
using Content.Shared.Stealth;
using Content.Shared.Stealth.Components;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Zombies;

public sealed class ADTDarkStealthSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedStealthSystem _stealth = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<ADTDarkStealthComponent, LightDetectionComponent, StealthComponent>();
        while (query.MoveNext(out var uid, out var dark, out var light, out var stealth))
        {
            if (now < dark.NextCheck)
                continue;

            dark.NextCheck = now + dark.CheckInterval;

            var visibility = light.OnLight ? dark.LitVisibility : dark.DarkVisibility;
            if (!MathHelper.CloseTo(_stealth.GetVisibility(uid, stealth), visibility))
                _stealth.SetVisibility(uid, visibility, stealth);
        }
    }
}
