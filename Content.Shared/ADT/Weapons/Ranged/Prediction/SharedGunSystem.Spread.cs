using Content.Shared.Random.Helpers;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.Player;
using Robust.Shared.Random;

namespace Content.Shared.Weapons.Ranged.Systems;

public abstract partial class SharedGunSystem
{
    protected Angle AdvanceRecoil(Entity<GunComponent> gun, Angle direction)
    {
        var comp = gun.Comp;
        var idle = (Timing.CurTime - comp.LastFire).TotalSeconds;
        var theta = comp.CurrentAngle.Theta + comp.AngleIncreaseModified.Theta - comp.AngleDecayModified.Theta * idle;

        comp.CurrentAngle = new Angle(MathHelper.Clamp(theta, comp.MinAngleModified.Theta, comp.MaxAngleModified.Theta));
        comp.LastFire = comp.NextFire;
        comp.ShotNumber++;

        DirtyFields(
            gun.AsNullable(),
            null,
            nameof(GunComponent.CurrentAngle),
            nameof(GunComponent.LastFire),
            nameof(GunComponent.ShotNumber));

        return new Angle(direction.Theta + comp.CurrentAngle.Theta * GetShotRandom(gun).NextFloat(-0.5f, 0.5f));
    }

    public System.Random GetShotRandom(Entity<GunComponent> gun)
    {
        return new System.Random(SharedRandomExtensions.HashCodeCombine(gun.Comp.ShotNumber, GetNetEntity(gun).Id));
    }

    public void RepeatShootRequest(RequestShootEvent msg, ICommonSession session)
    {
        OnShootRequest(msg, new EntitySessionEventArgs(session));
    }

    private void DirtyBurst(Entity<GunComponent> gun)
    {
        DirtyFields(gun.AsNullable(), null, nameof(GunComponent.BurstActivated), nameof(GunComponent.BurstShotsCount));
    }
}
