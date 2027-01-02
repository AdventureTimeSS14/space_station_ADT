using Content.Shared.ADT.Weapons.Ranged.MountedGun;
using Content.Shared.Buckle.Components;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Map;

namespace Content.Shared.Weapons.Ranged.Systems;

public abstract partial class SharedGunSystem
{
    private bool TryGetMountedGun(EntityUid user, out Entity<GunComponent> gun)
    {
        gun = default;

        if (!TryComp<BuckleComponent>(user, out var buckle) || buckle.BuckledTo is not { } mount)
            return false;

        if (!HasComp<ADTMountedGunComponent>(mount) || !TryComp<GunComponent>(mount, out var comp))
            return false;

        gun = (mount, comp);
        return true;
    }

    private EntityCoordinates AimMountedGun(Entity<GunComponent> gun, EntityCoordinates coordinates)
    {
        return HasComp<ADTMountedGunComponent>(gun)
            ? new EntityCoordinates(gun, gun.Comp.DefaultDirection)
            : coordinates;
    }
}
