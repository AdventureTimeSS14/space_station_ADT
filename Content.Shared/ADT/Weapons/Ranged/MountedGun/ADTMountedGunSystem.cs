using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Timing;

namespace Content.Shared.ADT.Weapons.Ranged.MountedGun;

public sealed class ADTMountedGunSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTMountedGunComponent, AttemptShootEvent>(OnAttemptShoot);
        SubscribeLocalEvent<ADTMountedGunComponent, GunShotEvent>(OnGunShot);
    }

    private void OnAttemptShoot(Entity<ADTMountedGunComponent> ent, ref AttemptShootEvent args)
    {
        if (args.Cancelled || _timing.CurTime >= ent.Comp.NextShot)
            return;

        args.Cancelled = true;
        args.Message = Loc.GetString(ent.Comp.ReloadMessage);
    }

    private void OnGunShot(Entity<ADTMountedGunComponent> ent, ref GunShotEvent args)
    {
        if (ent.Comp.ReloadTime <= TimeSpan.Zero)
            return;

        ent.Comp.NextShot = _timing.CurTime + ent.Comp.ReloadTime;
        Dirty(ent);
    }
}
