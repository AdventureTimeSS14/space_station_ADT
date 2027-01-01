using System.Diagnostics.CodeAnalysis;
using Content.Server.Weapons.Ranged.Systems;
using Content.Shared.ADT.CCVar;
using Content.Shared.ADT.Weapons.Ranged.Prediction;
using Content.Shared.Damage;
using Robust.Shared.Audio;
using Robust.Shared.Configuration;
using Robust.Shared.Player;

namespace Content.Server.ADT.Weapons.Ranged.Prediction;

public sealed partial class ADTHitPredictionSystem : SharedADTHitPredictionSystem
{
    [Dependency] private GunSystem _serverGun = default!;
    [Dependency] private IConfigurationManager _cfg = default!;

    private bool _enabled;

    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_cfg, ADTCCVars.GunHitPrediction, value => _enabled = value, true);
    }

    public override Filter WithoutShooter(EntityUid ammo, Filter filter)
    {
        return TryGetShot(ammo, out _, out var session) ? filter.RemovePlayer(session) : filter;
    }

    public override void PlayImpactSound(EntityUid ammo, EntityUid target, DamageSpecifier? damage, SoundSpecifier? sound, bool force)
    {
        _serverGun.ImpactSoundExcluded = TryGetShot(ammo, out _, out var session) ? session.AttachedEntity : null;

        try
        {
            base.PlayImpactSound(ammo, target, damage, sound, force);
        }
        finally
        {
            _serverGun.ImpactSoundExcluded = null;
        }
    }

    public override void ConfirmHit(EntityUid ammo, EntityUid target, DamageSpecifier? damage)
    {
        if (!TryGetShot(ammo, out var shot, out var session) || Prototype(ammo) is not { } prototype)
            return;

        TryGetNetEntity(target, out var netTarget);
        var coordinates = GetNetCoordinates(Transform(ammo).Coordinates);
        RaiseNetworkEvent(new ADTShotHitEvent(shot.Value, netTarget ?? NetEntity.Invalid, prototype.ID, damage, coordinates), session);
    }

    private bool TryGetShot(
        EntityUid ammo,
        [NotNullWhen(true)] out ADTGunShotId? shot,
        [NotNullWhen(true)] out ICommonSession? session)
    {
        shot = null;
        session = null;

        if (!_enabled)
            return false;

        EntityUid? shooter = null;

        if (TryComp<ADTPredictedProjectileComponent>(ammo, out var projectile) && TryGetNetEntity(projectile.Gun, out var gun))
        {
            shot = new ADTGunShotId(gun.Value, projectile.Number, projectile.Index);
            shooter = projectile.Shooter;
        }
        else if (TryComp<ADTHitscanShotComponent>(ammo, out var hitscan))
        {
            shot = hitscan.Shot;
            shooter = hitscan.Shooter;
        }

        if (shot == null || !TryComp<ActorComponent>(shooter, out var actor))
            return false;

        session = actor.PlayerSession;
        return true;
    }
}
