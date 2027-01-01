using Content.Shared.ADT.Weapons.Ranged.MountedGun;
using Content.Shared.Buckle.Components;

namespace Content.Shared.MouseRotator;

public abstract partial class SharedMouseRotatorSystem
{
    protected bool TryGetMountedGun(EntityUid? user, out EntityUid gun)
    {
        gun = default;

        if (!HasComp<MouseRotatorComponent>(user)
            || !TryComp<BuckleComponent>(user, out var buckle)
            || buckle.BuckledTo is not { } mount
            || !HasComp<ADTMountedGunComponent>(mount)
            || !HasComp<MouseRotatorComponent>(mount))
        {
            return false;
        }

        gun = mount;
        return true;
    }
}
