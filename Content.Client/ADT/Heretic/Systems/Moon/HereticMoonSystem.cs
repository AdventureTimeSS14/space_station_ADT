using Content.Client.Camera;
using Content.Shared.ADT.Heretic.Components.Moon;
using Content.Shared.ADT.Heretic.Systems.Moon;
using Robust.Client.Player;

namespace Content.Client.ADT.Heretic.Systems.Moon;

public sealed class HereticMoonSystem : SharedHereticMoonSystem
{
    [Dependency] private readonly IPlayerManager _player = default!;
    [Dependency] private readonly CameraRecoilSystem _recoil = default!;

    private TimeSpan _nextShake;

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (_player.LocalEntity is not { } player || !TryComp<MoonConfusedComponent>(player, out var confused))
            return;

        if (Timing.RealTime < _nextShake)
            return;

        _nextShake = Timing.RealTime + confused.ShakeInterval;
        _recoil.KickCamera(player, Random.NextVector2(-1f, 1f) * confused.ShakeStrength);
    }
}
