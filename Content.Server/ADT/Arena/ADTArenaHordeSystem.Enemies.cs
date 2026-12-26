using System.Numerics;
using Content.Shared.ADT.Arena;
using Content.Shared.ADT.Arena.Components;
using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Robust.Shared.Map;
using Robust.Shared.Random;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Arena;

public sealed partial class ADTArenaHordeSystem
{
    private const int SwarmOverflow = 40;
    private const float TurnThreshold = 40f;
    private const float KnockbackSpeed = 8f;
    private const float SeparationWeight = 1.2f;

    private static readonly TimeSpan KnockbackCooldown = TimeSpan.FromSeconds(0.5);

    private void UpdateSpawns(Entity<ADTArenaHordeRuleComponent> ent, ADTArenaSessionComponent session, float elapsed, TimeSpan now)
    {
        var rule = ent.Comp;
        var factor = 1f + rule.PlayerScaling * (_alive.Count - 1);
        var cap = rule.MaxEnemies + rule.MaxEnemiesPerPlayer * (_alive.Count - 1);
        var count = _enemies.Count;

        for (var i = 0; i < rule.Waves.Count; i++)
        {
            var wave = rule.Waves[i];

            if (elapsed < wave.Start || elapsed >= wave.End)
                continue;

            if (!rule.NextWave.TryGetValue(i, out var next))
                next = wave.Start;

            if (elapsed < next)
                continue;

            rule.NextWave[i] = elapsed + wave.Interval;

            var amount = Math.Max(1, (int) MathF.Round(wave.Amount * factor));

            for (var k = 0; k < amount && count < cap; k++)
            {
                if (SpawnEnemy(ent, wave.Enemy, elapsed, null) != null)
                    count++;
            }
        }

        while (rule.NextSwarm < rule.Swarms.Count && elapsed >= rule.Swarms[rule.NextSwarm].Time)
        {
            var swarm = rule.Swarms[rule.NextSwarm];
            rule.NextSwarm++;

            if (swarm.Banner is { } banner)
                ShowBanner(ent, session, Loc.GetString(banner));

            if (!swarm.Ring)
            {
                for (var k = 0; k < swarm.Amount && count < cap + SwarmOverflow; k++)
                {
                    if (SpawnEnemy(ent, swarm.Enemy, elapsed, null) != null)
                        count++;
                }

                continue;
            }

            foreach (var survivor in _alive)
            {
                var radius = rule.SpawnMin - 2f;

                for (var k = 0; k < swarm.Amount && count < cap + SwarmOverflow; k++)
                {
                    var angle = MathF.Tau * k / swarm.Amount;
                    var position = survivor.Position + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;

                    if (!rule.Floor.Contains(ToTile(rule, position)))
                        continue;

                    if (SpawnEnemy(ent, swarm.Enemy, elapsed, position) != null)
                        count++;
                }
            }
        }
    }

    private EntityUid? SpawnEnemy(Entity<ADTArenaHordeRuleComponent> ent, EntProtoId proto, float elapsed, Vector2? position)
    {
        var rule = ent.Comp;

        if ((position ?? PickSpawn(rule)) is not { } spot)
            return null;

        var uid = Spawn(proto, new MapCoordinates(spot, rule.MapId));

        if (!TryComp<ADTArenaHordeEnemyComponent>(uid, out var enemy))
        {
            QueueDel(uid);
            return null;
        }

        var minutes = elapsed / 60f;
        var scale = (1f + rule.HealthPerMinute * minutes + rule.HealthPerMinuteSquared * minutes * minutes) * (1f + rule.HealthPerPlayer * (_alive.Count - 1));

        if (enemy.Boss)
            scale *= 1f + rule.BossPlayerScaling * (_alive.Count - 1);

        enemy.Console = ent.Owner;
        enemy.Damage *= 1f + rule.DamagePerPlayer * (_alive.Count - 1);
        enemy.Health *= scale;
        enemy.MaxHealth = enemy.Health;

        if (enemy.Banner is { } banner && TryComp<ADTArenaSessionComponent>(ent, out var session))
        {
            ShowBanner(ent, session, Loc.GetString(banner));

            foreach (var survivor in _survivors)
            {
                _audio.PlayEntity(rule.BossSound, survivor.Uid, survivor.Uid);
            }
        }

        return uid;
    }

    private Vector2? PickSpawn(ADTArenaHordeRuleComponent rule)
    {
        if (_alive.Count == 0 || rule.SpawnSpots.Count == 0)
            return null;

        var minSquared = rule.SpawnMin * rule.SpawnMin;
        var anchor = _random.Pick(_alive).Position;

        for (var attempt = 0; attempt < 12; attempt++)
        {
            var angle = _random.NextFloat(0f, MathF.Tau);
            var distance = _random.NextFloat(rule.SpawnMin, rule.SpawnMax);
            var position = anchor + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance;

            if (!rule.Floor.Contains(ToTile(rule, position)))
                continue;

            NearestAlive(position, out var nearest);

            if (nearest >= minSquared)
                return position;
        }

        Vector2? fallback = null;
        var fallbackDistance = 36f;

        for (var attempt = 0; attempt < 16; attempt++)
        {
            var position = _random.Pick(rule.SpawnSpots);
            NearestAlive(position, out var nearest);

            if (nearest >= minSquared)
                return position;

            if (nearest <= fallbackDistance)
                continue;

            fallback = position;
            fallbackDistance = nearest;
        }

        return fallback;
    }

    private void UpdateEnemies(ADTArenaHordeRuleComponent rule, TimeSpan now)
    {
        foreach (var enemy in _enemies)
        {
            var comp = enemy.Comp;

            if (comp.Flashing && now >= comp.FlashUntil)
            {
                comp.Flashing = false;
                _appearance.SetData(enemy.Uid, ADTArenaHordeVisuals.Hit, false);
            }

            if (now < comp.StunUntil)
                continue;

            if (NearestAlive(enemy.Position, out _) is not { } target)
            {
                SetVelocity(enemy, Vector2.Zero);
                continue;
            }

            var direction = target.Position - enemy.Position;

            if (direction.LengthSquared() < 0.0004f)
            {
                SetVelocity(enemy, Vector2.Zero);
                continue;
            }

            direction = direction.Normalized();
            SetVelocity(enemy, (direction + Separation(enemy) * SeparationWeight) * comp.Speed);

            var facing = direction.ToWorldAngle();

            if (Math.Abs(Angle.ShortestDistance(comp.Facing, facing).Degrees) < TurnThreshold)
                continue;

            comp.Facing = facing;
            _transform.SetWorldRotation(enemy.Uid, facing);
        }
    }

    private Vector2 Separation(Enemy enemy)
    {
        var push = Vector2.Zero;

        foreach (var other in _enemies)
        {
            if (other.Uid == enemy.Uid)
                continue;

            var offset = enemy.Position - other.Position;
            var spacing = (enemy.Comp.Radius + other.Comp.Radius) * 0.9f;
            var distanceSquared = offset.LengthSquared();

            if (distanceSquared >= spacing * spacing)
                continue;

            if (distanceSquared < 0.0001f)
            {
                push += new Vector2(enemy.Uid.Id % 2 == 0 ? 1f : -1f, 0f);
                continue;
            }

            var distance = MathF.Sqrt(distanceSquared);
            push += offset / distance * (1f - distance / spacing);
        }

        return push;
    }

    private void UpdateContact(ADTArenaHordeRuleComponent rule, TimeSpan now)
    {
        if (!_prototypes.TryIndex(rule.DamageType, out var type))
            return;

        foreach (var survivor in _alive)
        {
            if (now < survivor.Comp.NextContact)
                continue;

            var worst = 0f;
            EntityUid? source = null;

            foreach (var enemy in _enemies)
            {
                if (enemy.Comp.Dead || enemy.Comp.Damage <= worst)
                    continue;

                var reach = enemy.Comp.Radius + rule.ContactRange;

                if ((enemy.Position - survivor.Position).LengthSquared() > reach * reach)
                    continue;

                worst = enemy.Comp.Damage;
                source = enemy.Uid;
            }

            if (source == null)
                continue;

            survivor.Comp.NextContact = now + TimeSpan.FromSeconds(rule.ContactCooldown);

            var amount = MathF.Max(1f, worst - survivor.Comp.Armor);
            _damageable.TryChangeDamage(survivor.Uid, new DamageSpecifier(type, FixedPoint2.New(amount)), true, false, source);
            _audio.PlayPvs(rule.HurtSound, survivor.Uid);
        }
    }

    private void DamageEnemy(
        ADTArenaHordeRuleComponent rule,
        ADTArenaSessionComponent session,
        Enemy enemy,
        float amount,
        Vector2 push,
        float knockback,
        ADTArenaTeam team,
        TimeSpan now)
    {
        var comp = enemy.Comp;

        if (comp.Dead || amount <= 0f)
            return;

        comp.Health -= amount;

        if (comp.Health <= 0f)
        {
            KillEnemy(rule, session, enemy, team);
            return;
        }

        if (!comp.Flashing)
        {
            comp.Flashing = true;
            _appearance.SetData(enemy.Uid, ADTArenaHordeVisuals.Hit, true);
        }

        comp.FlashUntil = now + FlashTime;

        TryPlaySound(rule.HitSound, enemy.Uid);

        if (comp.Boss || now < comp.KnockbackReadyAt)
            return;

        var strength = knockback * (1f - comp.KnockbackResistance);

        if (strength <= 0.01f || push.LengthSquared() < 0.0001f)
            return;

        comp.StunUntil = now + StunTime;
        comp.KnockbackReadyAt = now + KnockbackCooldown;
        _physics.SetLinearVelocity(enemy.Uid, push.Normalized() * strength * KnockbackSpeed, body: enemy.Body);
    }

    private void KillEnemy(ADTArenaHordeRuleComponent rule, ADTArenaSessionComponent session, Enemy enemy, ADTArenaTeam team)
    {
        var comp = enemy.Comp;
        comp.Dead = true;

        session.Scores[team] = session.Scores.GetValueOrDefault(team) + 1;

        var luck = 1f + LuckOf(team);

        if (comp.Boss || _random.Prob(Math.Min(1f, rule.HealChance * luck)))
            SpawnPickup(rule, comp.Console, rule.HealPickup, enemy.Position + _random.NextVector2(0.3f), 0);

        if (_random.Prob(Math.Min(1f, rule.MagnetChance * luck)))
            SpawnPickup(rule, comp.Console, rule.MagnetPickup, enemy.Position + _random.NextVector2(0.3f), 0);

        SpawnGem(rule, comp.Console, enemy.Position, comp.Xp);
        TryPlaySound(rule.DeathSound, enemy.Uid);
        QueueDel(enemy.Uid);
    }

    private float LuckOf(ADTArenaTeam team)
    {
        foreach (var survivor in _survivors)
        {
            if (survivor.Team == team)
                return survivor.Comp.Luck;
        }

        return 0f;
    }

    private void Relocate(ADTArenaHordeRuleComponent rule)
    {
        if (_alive.Count == 0)
            return;

        var limit = rule.RelocateDistance * rule.RelocateDistance;

        foreach (var enemy in _enemies)
        {
            if (enemy.Comp.Dead)
                continue;

            NearestAlive(enemy.Position, out var nearest);

            if (nearest <= limit || PickSpawn(rule) is not { } spot)
                continue;

            _transform.SetWorldPosition(enemy.Uid, spot);
            SetVelocity(enemy, Vector2.Zero);
        }
    }
}
