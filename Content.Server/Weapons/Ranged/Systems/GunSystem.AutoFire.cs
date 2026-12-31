using Content.Server._Mono.FireControl;
using Content.Shared.Damage.Components;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Map;

namespace Content.Server.Weapons.Ranged.Systems;

public sealed partial class GunSystem
{
    // LuaM Start
    public void StopControlledFire(EntityUid uid)
    {
        if (!TryComp<AutoShootGunComponent>(uid, out var auto) || !TryComp<GunComponent>(uid, out var gun))
            return;

        auto.RemainingTime = TimeSpan.Zero;
        gun.ShootCoordinates = null;
        gun.BurstActivated = false;
        gun.BurstShotsCount = 0;
        Dirty(uid, gun);
    }
    // LuaM End

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        /*
         * On server because client doesn't want to predict other's guns.
         */

        // Automatic firing without stopping if the AutoShootGunComponent component is exist and enabled
        var query = EntityQueryEnumerator<GunComponent>();

        while (query.MoveNext(out var uid, out var gun))
        {
            // ADT-Tweak-Start: Mono fire control keeps the gun shooting at its coordinates for a while
            TryComp(uid, out AutoShootGunComponent? autoShoot);
            var fireControlled = false;
            if (autoShoot != null && autoShoot.RemainingTime > TimeSpan.Zero)
            {
                autoShoot.RemainingTime -= TimeSpan.FromSeconds(frameTime);
                fireControlled = true;
            }
            // ADT-Tweak-End

            if (gun.NextFire > Timing.CurTime)
                continue;

            if (autoShoot != null) // ADT-Tweak: TryComp moved up
            {
                // LuaM Start
                // Complete a burst even if its last shots fall outside the console's input window.
                if (fireControlled || gun.BurstActivated && HasComp<FireControllableComponent>(uid))
                {
                    if (gun.ShootCoordinates is not { } coords || !coords.IsValid(EntityManager) ||
                        !Transform(uid).Anchored || Transform(coords.EntityId).MapID != Transform(uid).MapID ||
                        !AttemptShoot(uid, (uid, gun), coords))
                        StopControlledFire(uid);
                    continue;
                }
                // LuaM End

                if (!autoShoot.Enabled)
                    continue;

                AttemptShoot((uid, gun));
            }
            else if (gun.BurstActivated)
            {
                var parent = TransformSystem.GetParentUid(uid);
                if (HasComp<DamageableComponent>(parent))
                    AttemptShoot(parent, (uid, gun), gun.ShootCoordinates ?? new EntityCoordinates(uid, gun.DefaultDirection));
                else
                    AttemptShoot((uid, gun));
            }
        }
    }
}
