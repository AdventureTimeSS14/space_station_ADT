using System.Numerics;
using Content.Server.ADT.Salvage.Systems;
using Content.Shared.ADT.Explosion;
using Content.Shared.ADT.Salvage.Components;
using Content.Shared.ADT.Wendigo;
using Content.Shared.Damage.Systems;
using Content.Shared.Drunk;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Physics;
using Content.Shared.StatusEffectNew;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Spawners;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Wendigo;

public sealed partial class ADTWendigoAttacksSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ADTWendigoSystem _wendigo = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private MegafaunaSystem _megafauna = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedDrunkSystem _drunk = default!;
    [Dependency] private SharedGunSystem _gun = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StatusEffectsSystem _status = default!;
    [Dependency] private ThrowingSystem _throwing = default!;

    private readonly HashSet<Entity<MobStateComponent>> _hitMobs = new();
    private readonly List<MapCoordinates> _teleportCandidates = new();
    private readonly List<(EntityUid Target, EntityUid StatusEffect, TimeSpan RemoveAt, TimeSpan RemoveAmount)> _pendingDizzyRemovals = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTWendigoComponent, ADTMegafaunaOpenFireEvent>(OnOpenFire);
        SubscribeLocalEvent<ADTWendigoComponent, ADTWendigoGroundSlamActionEvent>(OnGroundSlamAction);
        SubscribeLocalEvent<ADTWendigoComponent, ADTWendigoTeleportActionEvent>(OnTeleportAction);
        SubscribeLocalEvent<ADTWendigoComponent, ADTWendigoShotgunActionEvent>(OnShotgunAction);
        SubscribeLocalEvent<ADTWendigoComponent, ADTWendigoAlternatingActionEvent>(OnAlternatingAction);
        SubscribeLocalEvent<ADTWendigoComponent, ADTWendigoSpiralActionEvent>(OnSpiralAction);
        SubscribeLocalEvent<ADTWendigoComponent, ADTWendigoWaveActionEvent>(OnWaveAction);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        for (var i = _pendingDizzyRemovals.Count - 1; i >= 0; i--)
        {
            var entry = _pendingDizzyRemovals[i];
            if (now < entry.RemoveAt)
                continue;

            if (!TerminatingOrDeleted(entry.Target) &&
                Exists(entry.StatusEffect) &&
                !TerminatingOrDeleted(entry.StatusEffect) &&
                _status.TryGetStatusEffect(entry.Target, SharedDrunkSystem.Drunk, out var currentEffect) &&
                currentEffect == entry.StatusEffect)
            {
                _status.TryAddTime(entry.Target, SharedDrunkSystem.Drunk, -entry.RemoveAmount);
            }

            _pendingDizzyRemovals.RemoveAt(i);
        }

        var query = EntityQueryEnumerator<ADTWendigoWaveProjectileComponent, PhysicsComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var wave, out var physics, out var xform))
        {
            if (physics.LinearVelocity.LengthSquared() < 0.001f)
                continue;

            var deltaAngle = wave.TurnRate * frameTime;
            var newVelocity = new Angle(deltaAngle).RotateVec(physics.LinearVelocity);
            _physics.SetLinearVelocity(uid, newVelocity, body: physics);
            _transform.SetLocalRotation(uid, newVelocity.ToWorldAngle(), xform);
        }
    }

    private void OnGroundSlamAction(Entity<ADTWendigoComponent> ent, ref ADTWendigoGroundSlamActionEvent args)
    {
        if (args.Handled || _mobState.IsDead(ent))
            return;

        args.Handled = true;
        _wendigo.Immobilize(ent, ent.Comp.GroundSlamStepDelay * ent.Comp.GroundSlamRange);
        Slam(ent, ent.Comp.GroundSlamRange, ent.Comp.GroundSlamStepDelay, ent.Comp.GroundSlamThrowDistance);
    }

    private void OnTeleportAction(Entity<ADTWendigoComponent> ent, ref ADTWendigoTeleportActionEvent args)
    {
        if (args.Handled || _mobState.IsDead(ent))
            return;

        var dest = _transform.ToMapCoordinates(args.Target);
        if (!CanTeleportTo(ent, dest))
            return;

        args.Handled = true;
        TeleportTo(ent, dest);
    }

    private void OnShotgunAction(Entity<ADTWendigoComponent> ent, ref ADTWendigoShotgunActionEvent args)
    {
        if (args.Handled || _mobState.IsDead(ent))
            return;

        args.Handled = true;
        FireShotgunAt(ent, _transform.ToMapCoordinates(args.Target));
    }

    private void OnAlternatingAction(Entity<ADTWendigoComponent> ent, ref ADTWendigoAlternatingActionEvent args)
    {
        if (args.Handled || _mobState.IsDead(ent))
            return;

        args.Handled = true;
        _wendigo.UpdateEnraged(ent);
        var enraged = ent.Comp.Enraged;
        var duration = ent.Comp.ScreamPostDelay + (enraged ? ent.Comp.AlternatingEnragedDelay : ent.Comp.AlternatingDelay) * ent.Comp.AlternatingWaves + ent.Comp.ShockwaveCooldown;
        _wendigo.Immobilize(ent, duration);
        Scream(ent);
        _megafauna.Schedule(ent, ent.Comp.ScreamPostDelay, () => FireAlternatingCircle(ent, enraged));
    }

    private void OnSpiralAction(Entity<ADTWendigoComponent> ent, ref ADTWendigoSpiralActionEvent args)
    {
        if (args.Handled || _mobState.IsDead(ent))
            return;

        args.Handled = true;
        _wendigo.UpdateEnraged(ent);
        var enraged = ent.Comp.Enraged;
        var duration = ent.Comp.ScreamPostDelay + ent.Comp.SpiralStepDelay * ent.Comp.SpiralShots + ent.Comp.ShockwaveCooldown;
        _wendigo.Immobilize(ent, duration);
        Scream(ent);
        _megafauna.Schedule(ent, ent.Comp.ScreamPostDelay, () => FireSpiral(ent, null, enraged));
    }

    private void OnWaveAction(Entity<ADTWendigoComponent> ent, ref ADTWendigoWaveActionEvent args)
    {
        if (args.Handled || _mobState.IsDead(ent))
            return;

        args.Handled = true;
        var duration = ent.Comp.ScreamPostDelay + ent.Comp.WaveStepDelay * ent.Comp.WaveRings + ent.Comp.ShockwaveCooldown;
        _wendigo.Immobilize(ent, duration);
        Scream(ent);
        _megafauna.Schedule(ent, ent.Comp.ScreamPostDelay, () => FireWave(ent));
    }

    private void OnOpenFire(Entity<ADTWendigoComponent> ent, ref ADTMegafaunaOpenFireEvent args)
    {
        if (!TryComp<ADTMegafaunaAIComponent>(ent, out var ai))
            return;

        if (_mobState.IsDead(args.Target))
            return;

        _wendigo.UpdateEnraged(ent);
        _megafauna.SetRangedCooldown((ent.Owner, ai), ent.Comp.OpenFireCooldown);

        var canScream = _timing.CurTime >= ent.Comp.NextScreamTime;
        var choice = _random.Next(canScream ? 3 : 2);

        switch (choice)
        {
            case 0:
                _wendigo.Immobilize(ent, ent.Comp.GroundSlamStepDelay * ent.Comp.GroundSlamRange);
                Slam(ent, ent.Comp.GroundSlamRange, ent.Comp.GroundSlamStepDelay, ent.Comp.GroundSlamThrowDistance);
                break;

            case 1:
                TeleportRing(ent, args.Target);
                if (ent.Comp.Enraged)
                    FireShotgun(ent, args.Target);
                break;

            default:
                ent.Comp.NextScreamTime = _timing.CurTime + ent.Comp.ScreamCooldown;
                ReturnAndShockwave(ent, args.Target, ai);
                break;
        }
    }

    public void Slam(Entity<ADTWendigoComponent> ent, int range, TimeSpan stepDelay, float throwDistance)
    {
        var origin = _transform.GetMapCoordinates(ent);
        if (origin.MapId == MapId.Nullspace)
            return;

        for (var ring = 0; ring <= range; ring++)
        {
            var currentRing = ring;
            _megafauna.Schedule(ent, stepDelay * currentRing, () =>
            {
                if (_mobState.IsDead(ent))
                    return;

                _audio.PlayPvs(ent.Comp.SlamSound, _transform.ToCoordinates(origin));

                foreach (var tile in ADTMegafaunaGeometry.RingTiles(origin, currentRing))
                {
                    Spawn(ent.Comp.SlamSmokeProto, tile);
                }

                _hitMobs.Clear();
                _lookup.GetEntitiesInRange(origin, currentRing * MathF.Sqrt(2f) + 0.6f, _hitMobs);

                foreach (var mob in _hitMobs)
                {
                    if (mob.Owner == ent.Owner || _mobState.IsDead(mob.Owner))
                        continue;

                    var mobCoords = _transform.GetMapCoordinates(mob.Owner);
                    var dist = ADTMegafaunaGeometry.ChebyshevDistance(origin, mobCoords);
                    if (dist < currentRing - 0.5f || dist > currentRing + 0.5f)
                        continue;

                    var dir = mobCoords.Position - origin.Position;
                    if (dir.LengthSquared() < 0.001f)
                        dir = _random.NextAngle().ToVec();
                    else
                        dir = Vector2.Normalize(dir);

                    _damageable.TryChangeDamage(mob.Owner, ent.Comp.SlamDamage, origin: ent.Owner);
                    _throwing.TryThrow(mob.Owner, dir * throwDistance, ent.Comp.SlamThrowSpeed, ent.Owner);
                    if (TryComp<ActorComponent>(mob.Owner, out var actor))
                    {
                        RaiseNetworkEvent(
                            new ADTScreenShakeEvent(mobCoords, ent.Comp.SlamShakeRange, ent.Comp.SlamShakeDuration, ent.Comp.SlamShakeStrength),
                            actor.PlayerSession);
                    }
                }
            });
        }
    }

    private void TeleportRing(Entity<ADTWendigoComponent> ent, EntityUid target)
    {
        var targetCoords = _transform.GetMapCoordinates(target);
        if (targetCoords.MapId == MapId.Nullspace)
            return;

        _teleportCandidates.Clear();
        foreach (var tile in ADTMegafaunaGeometry.RingTiles(targetCoords, ent.Comp.TeleportRadius))
        {
            if (CanTeleportTo(ent, tile))
                _teleportCandidates.Add(tile);
        }

        if (_teleportCandidates.Count == 0)
            return;

        TeleportTo(ent, _random.Pick(_teleportCandidates));
    }

    private bool CanTeleportTo(Entity<ADTWendigoComponent> ent, MapCoordinates destination)
    {
        if (destination.MapId == MapId.Nullspace)
            return false;

        if (ent.Comp.StartingCoords is not { } home || home.MapId != destination.MapId)
            return false;

        var delta = destination.Position - home.Position;
        var dist = delta.Length();
        if (dist > ent.Comp.ArenaRadius)
            return false;

        if (dist > 0.05f)
        {
            var ray = new CollisionRay(home.Position, delta / dist, (int) CollisionGroup.Impassable);
            foreach (var _ in _physics.IntersectRay(home.MapId, ray, dist + 0.4f, ent.Owner, false))
            {
                return false;
            }
        }

        return true;
    }

    private void TeleportTo(Entity<ADTWendigoComponent> ent, MapCoordinates destination)
    {
        _audio.PlayPvs(ent.Comp.TeleportSound, _transform.GetMoverCoordinates(ent.Owner));
        _transform.SetMapCoordinates(ent.Owner, destination);
        _audio.PlayPvs(ent.Comp.TeleportSound, _transform.ToCoordinates(destination));
    }

    private void ReturnAndShockwave(Entity<ADTWendigoComponent> ent, EntityUid target, ADTMegafaunaAIComponent ai)
    {
        if (ent.Comp.StartingCoords is { } home && home.MapId != MapId.Nullspace)
            TeleportTo(ent, home);

        var attackChoice = _random.Next(ent.Comp.Enraged ? 3 : 2);
        var enraged = ent.Comp.Enraged;
        var screamStart = ent.Comp.ScreamPreDelay;
        var attackStart = screamStart + ent.Comp.ScreamPostDelay;

        var attackDuration = attackChoice switch
        {
            0 => (enraged ? ent.Comp.AlternatingEnragedDelay : ent.Comp.AlternatingDelay) * ent.Comp.AlternatingWaves,
            1 => ent.Comp.SpiralStepDelay * ent.Comp.SpiralShots,
            _ => ent.Comp.WaveStepDelay * ent.Comp.WaveRings,
        };

        var totalDuration = attackStart + attackDuration + ent.Comp.ShockwaveCooldown;
        _megafauna.SetRangedCooldown((ent.Owner, ai), totalDuration);
        _wendigo.Immobilize(ent, totalDuration);

        _megafauna.Schedule(ent, screamStart, () => Scream(ent));
        _megafauna.Schedule(ent, attackStart, () =>
        {
            switch (attackChoice)
            {
                case 0:
                    FireAlternatingCircle(ent, enraged);
                    break;
                case 1:
                    FireSpiral(ent, target, enraged);
                    break;
                default:
                    FireWave(ent);
                    break;
            }
        });
    }

    private void Scream(Entity<ADTWendigoComponent> ent)
    {
        if (_mobState.IsDead(ent))
            return;

        _megafauna.Say(ent, ent.Comp.SummonSpeech, force: true);
        _audio.PlayPvs(ent.Comp.ScreamSound, ent);
        var origin = _transform.GetMapCoordinates(ent);
        if (origin.MapId == MapId.Nullspace)
            return;

        _megafauna.FlashAndShakeScreens(
            ent,
            ent.Comp.ScreamRange,
            ent.Comp.ScreamFlashColor,
            ent.Comp.ScreamFlashDuration,
            0f);

        RaiseNetworkEvent(new ADTScreenShakeEvent(origin, ent.Comp.ScreamRange, ent.Comp.ScreamShakeDuration, ent.Comp.ScreamShakeStrength));

        _hitMobs.Clear();
        _lookup.GetEntitiesInRange(origin, ent.Comp.ScreamRange, _hitMobs);

        var dizzyPower = ent.Comp.ScreamDizzyPower > ent.Comp.ScreamDizzyDuration
            ? ent.Comp.ScreamDizzyPower
            : ent.Comp.ScreamDizzyDuration;
        var excessPower = dizzyPower - ent.Comp.ScreamDizzyDuration;

        foreach (var mob in _hitMobs)
        {
            if (mob.Owner == ent.Owner || _mobState.IsDead(mob.Owner))
                continue;

            if (!_status.TryAddStatusEffectDuration(mob.Owner, SharedDrunkSystem.Drunk, out var statusEffect, dizzyPower))
                continue;

            if (excessPower > TimeSpan.Zero)
                _pendingDizzyRemovals.Add((mob.Owner, statusEffect.Value, _timing.CurTime + ent.Comp.ScreamDizzyDuration, excessPower));
        }
    }

    private void FireShotgun(Entity<ADTWendigoComponent> ent, EntityUid target)
    {
        FireShotgunAt(ent, _transform.GetMapCoordinates(target));
    }

    private void FireShotgunAt(Entity<ADTWendigoComponent> ent, MapCoordinates targetCoords)
    {
        var origin = _transform.GetMapCoordinates(ent);
        if (origin.MapId == MapId.Nullspace || origin.MapId != targetCoords.MapId)
            return;

        var delta = targetCoords.Position - origin.Position;
        var baseAngle = delta.LengthSquared() < 0.01f
            ? 90f
            : ADTMegafaunaGeometry.VectorToByondAngle(delta);

        _audio.PlayPvs(ent.Comp.ShotSound, ent, AudioParams.Default.WithVolume(ent.Comp.ShotVolume));

        foreach (var offset in ent.Comp.ShotgunAngles)
        {
            FireProjectile(ent, ent.Comp.ShockwaveProto, ADTMegafaunaGeometry.ByondAngleToVector(baseAngle + offset), ent.Comp.ShotgunShockwaveSpeed);
        }
    }

    private void FireAlternatingCircle(Entity<ADTWendigoComponent> ent, bool enraged)
    {
        var delay = enraged ? ent.Comp.AlternatingEnragedDelay : ent.Comp.AlternatingDelay;
        var speed = enraged ? ent.Comp.AlternatingEnragedShockwaveSpeed : ent.Comp.AlternatingShockwaveSpeed;
        var stepAngle = 360f / ent.Comp.AlternatingShotsPerWave;

        for (var i = 0; i < ent.Comp.AlternatingWaves; i++)
        {
            var offset = (i % 2) * stepAngle * 0.5f;
            _megafauna.Schedule(ent, delay * i, () =>
            {
                _audio.PlayPvs(ent.Comp.ShotSound, ent, AudioParams.Default.WithVolume(ent.Comp.ShotVolume));
                for (var s = 0; s < ent.Comp.AlternatingShotsPerWave; s++)
                {
                    var angle = s * stepAngle + offset;
                    FireProjectile(ent, ent.Comp.ShockwaveProto, ADTMegafaunaGeometry.ByondAngleToVector(angle), speed);
                }
            });
        }
    }

    private void FireSpiral(Entity<ADTWendigoComponent> ent, EntityUid? target, bool enraged)
    {
        var baseAngle = 0f;
        if (target != null && !TerminatingOrDeleted(target.Value))
        {
            var origin = _transform.GetMapCoordinates(ent);
            var targetCoords = _transform.GetMapCoordinates(target.Value);
            if (origin.MapId == targetCoords.MapId && (targetCoords.Position - origin.Position).LengthSquared() > 0.01f)
                baseAngle = ADTMegafaunaGeometry.VectorToByondAngle(targetCoords.Position - origin.Position);
        }

        var spiralDirection = _random.Prob(0.5f) ? 1f : -1f;
        var arms = enraged ? ent.Comp.SpiralEnragedArms : ent.Comp.SpiralNormalArms;
        var armSpacing = 360f / arms;

        for (var shot = 1; shot <= ent.Comp.SpiralShots; shot++)
        {
            var currentShot = shot;
            _megafauna.Schedule(ent, ent.Comp.SpiralStepDelay * (currentShot - 1), () =>
            {
                var angleChange = (ent.Comp.SpiralBaseAngleStep + (enraged ? currentShot / ent.Comp.SpiralEnrageAccelDivisor : 0f)) * spiralDirection;
                for (var count = 0; count < arms; count++)
                {
                    var angle = baseAngle + currentShot * angleChange + count * armSpacing;
                    FireProjectile(ent, ent.Comp.SpiralShockwaveProto, ADTMegafaunaGeometry.ByondAngleToVector(angle), ent.Comp.SpiralShockwaveSpeed);
                }

                _audio.PlayPvs(ent.Comp.ShotSound, ent, AudioParams.Default.WithVolume(ent.Comp.ShotVolume - 6f));
            });
        }
    }

    private void FireWave(Entity<ADTWendigoComponent> ent)
    {
        var waveDirection = _random.Prob(0.5f) ? 1f : -1f;
        var proto = waveDirection < 0f ? ent.Comp.WaveAlternateShockwaveProto : ent.Comp.WaveShockwaveProto;
        var spacing = 360f / ent.Comp.WaveShotsPerRing;

        for (var ring = 1; ring <= ent.Comp.WaveRings; ring++)
        {
            var currentRing = ring;
            _megafauna.Schedule(ent, ent.Comp.WaveStepDelay * (currentRing - 1), () =>
            {
                _audio.PlayPvs(ent.Comp.ShotSound, ent, AudioParams.Default.WithVolume(ent.Comp.ShotVolume));
                for (var shot = 0; shot < ent.Comp.WaveShotsPerRing; shot++)
                {
                    var angle = shot * spacing + currentRing * ent.Comp.WaveAngleStep * waveDirection * -1f;
                    FireProjectile(ent, proto, ADTMegafaunaGeometry.ByondAngleToVector(angle), ent.Comp.WaveShockwaveSpeed);
                }
            });
        }
    }

    private void FireProjectile(Entity<ADTWendigoComponent> ent, EntProtoId proto, Vector2 direction, float speed)
    {
        var origin = _transform.GetMapCoordinates(ent);
        if (origin.MapId == MapId.Nullspace || direction.LengthSquared() < 0.001f)
            return;

        var bolt = Spawn(proto, origin);
        if (TryComp<TimedDespawnComponent>(bolt, out var despawn) && speed > 0f)
            despawn.Lifetime = ent.Comp.ShockwaveRange / speed;

        _gun.ShootProjectile(bolt, direction, Vector2.Zero, ent.Owner, ent.Owner, speed);
    }
}
