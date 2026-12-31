using Content.Shared.ADT.Weapons.Ranged.MountedGun;
using Robust.Shared.Map;

namespace Content.Client.MouseRotator;

public sealed partial class MouseRotatorSystem
{
    private bool IsInDeadZone(EntityUid uid, MapCoordinates cursor)
    {
        if (!TryComp<ADTMountedGunComponent>(uid, out var gun))
            return false;

        var offset = cursor.Position - _transform.GetMapCoordinates(uid).Position;
        return offset.LengthSquared() < gun.DeadZone * gun.DeadZone;
    }
}
