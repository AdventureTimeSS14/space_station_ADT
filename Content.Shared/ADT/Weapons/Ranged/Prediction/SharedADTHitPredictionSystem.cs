using Content.Shared.Damage;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Audio;
using Robust.Shared.Player;

namespace Content.Shared.ADT.Weapons.Ranged.Prediction;

public abstract partial class SharedADTHitPredictionSystem : EntitySystem
{
    [Dependency] protected SharedGunSystem Gun = default!;

    public virtual Filter WithoutShooter(EntityUid ammo, Filter filter)
    {
        return filter;
    }

    public virtual void PlayImpactSound(EntityUid ammo, EntityUid target, DamageSpecifier? damage, SoundSpecifier? sound, bool force)
    {
        Gun.PlayImpactSound(target, damage, sound, force);
    }

    public virtual void ConfirmHit(EntityUid ammo, EntityUid target, DamageSpecifier? damage)
    {
    }
}
