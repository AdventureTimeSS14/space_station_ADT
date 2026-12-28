using Content.Shared.Explosion.Components;
using Content.Shared.Projectiles;
using Content.Shared.Tag;
using Content.Shared.Weapons.Ranged;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Prototypes;

namespace Content.Shared.Execution;

public sealed partial class SharedExecutionSystem
{
    [Dependency] private readonly TagSystem _tag = default!;

    private static readonly ProtoId<TagPrototype> FoamTag = "BulletFoam";

    private bool IsHarmlessAmmo(EntityUid? ammo, IShootable shootable)
    {
        if (shootable is CartridgeAmmoComponent cartridge)
        {
            return _prototypeManager.TryIndex(cartridge.Prototype, out var bullet)
                && bullet.TryGetComponent<ProjectileComponent>(out var bulletProjectile, _componentFactory)
                && bulletProjectile.Damage.GetTotal() <= 0
                && !bullet.TryGetComponent<ExplosiveComponent>(out _, _componentFactory);
        }

        if (ammo is not { } uid)
            return false;

        if (_tag.HasTag(uid, FoamTag))
            return true;

        return TryComp<ProjectileComponent>(uid, out var projectile)
            && projectile.Damage.GetTotal() <= 0
            && !HasComp<ExplosiveComponent>(uid);
    }
}
