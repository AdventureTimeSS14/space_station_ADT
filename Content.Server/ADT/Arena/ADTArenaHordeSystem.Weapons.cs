using System.Numerics;
using Content.Shared.ADT.Arena;
using Content.Shared.ADT.Arena.Components;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Arena;

public sealed partial class ADTArenaHordeSystem
{
    private static readonly TimeSpan OrbitHitDelay = TimeSpan.FromSeconds(0.5);
    private static readonly TimeSpan BombDelay = TimeSpan.FromSeconds(0.5);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(0.15);

    private const float OrbitHitRadius = 0.35f;
    private const float ShardSpread = 0.12f;
    private const float FlameHalfAngle = 35f;
    private const float FlameStep = 0.8f;
    private const float TurretSpacing = 0.8f;

    private readonly List<(float Distance, int Index)> _targets = new();
    private readonly List<int> _picked = new();
    private readonly List<ProtoId<ADTArenaHordeUpgradePrototype>> _candidates = new();

    private void UpdateWeapons(Entity<ADTArenaHordeRuleComponent> ent, ADTArenaSessionComponent session, TimeSpan now)
    {
        foreach (var survivor in _alive)
        {
            foreach (var (id, level) in survivor.Comp.Upgrades)
            {
                if (!_prototypes.TryIndex(id, out var upgrade) || upgrade.Weapon is not { } weapon)
                    continue;

                if (weapon == ADTArenaHordeWeapon.Orbit)
                {
                    UpdateOrbit(ent.Comp, session, survivor, upgrade, level, now);
                    continue;
                }

                if (survivor.Comp.NextFire.TryGetValue(id, out var next) && now < next)
                    continue;

                var fired = Fire(ent.Comp, session, survivor, upgrade, weapon, level, now);
                var delay = fired ? TimeSpan.FromSeconds(upgrade.GetCooldown(level) * survivor.Comp.Haste) : RetryDelay;
                survivor.Comp.NextFire[id] = now + delay;
            }

            if (survivor.Comp.OrbitHits.Count <= 256)
                continue;

            foreach (var (enemy, until) in survivor.Comp.OrbitHits)
            {
                if (until < now)
                    survivor.Comp.OrbitHits.Remove(enemy);
            }
        }
    }

    private bool Fire(
        ADTArenaHordeRuleComponent rule,
        ADTArenaSessionComponent session,
        Survivor survivor,
        ADTArenaHordeUpgradePrototype upgrade,
        ADTArenaHordeWeapon weapon,
        int level,
        TimeSpan now)
    {
        var damage = upgrade.GetDamage(level) * survivor.Comp.Might;
        var amount = upgrade.GetAmount(level) + survivor.Comp.Amount;

        switch (weapon)
        {
            case ADTArenaHordeWeapon.Bolt:
            {
                CollectTargets(survivor.Position, upgrade.Range);

                if (_targets.Count == 0)
                    return false;

                _targets.Sort((a, b) => a.Distance.CompareTo(b.Distance));

                for (var i = 0; i < amount; i++)
                {
                    var target = _enemies[_targets[i % _targets.Count].Index];
                    var direction = target.Position - survivor.Position;

                    if (direction.LengthSquared() < 0.0001f)
                        direction = survivor.Comp.Facing;

                    SpawnProjectile(rule, survivor, upgrade, level, damage, survivor.Position, direction.Normalized(), now, false);
                }

                TryPlaySound(upgrade.Sound, survivor.Uid);
                return true;
            }
            case ADTArenaHordeWeapon.Shards:
            {
                var forward = survivor.Comp.Facing;
                var side = new Vector2(-forward.Y, forward.X);

                for (var i = 0; i < amount; i++)
                {
                    var offset = i - (amount - 1) / 2f;
                    var direction = new Angle(offset * ShardSpread).RotateVec(forward);
                    var origin = survivor.Position + side * offset * 0.2f;
                    SpawnProjectile(rule, survivor, upgrade, level, damage, origin, direction, now, false);
                }

                TryPlaySound(upgrade.Sound, survivor.Uid);
                return true;
            }
            case ADTArenaHordeWeapon.Aura:
            {
                var radius = survivor.Comp.AuraRadius;

                foreach (var enemy in _enemies)
                {
                    var reach = radius + enemy.Comp.Radius;

                    if ((enemy.Position - survivor.Position).LengthSquared() <= reach * reach)
                        DamageEnemy(rule, session, enemy, damage, enemy.Position - survivor.Position, upgrade.Knockback, survivor.Team, now);
                }

                return true;
            }
            case ADTArenaHordeWeapon.Bomb:
            {
                if (!PickTargets(survivor.Position, upgrade.Range, amount))
                    return false;

                var radius = upgrade.GetArea(level) * survivor.Comp.Area;

                foreach (var index in _picked)
                {
                    var position = _enemies[index].Position;

                    rule.Bombs.Add(new ADTArenaHordeBomb
                    {
                        Position = position,
                        At = now + BombDelay,
                        Damage = damage,
                        Radius = radius,
                        Knockback = upgrade.Knockback,
                        Team = survivor.Team,
                        Effect = upgrade.Effect,
                        Sound = upgrade.Sound,
                    });

                    Spawn(rule.BombMarker, new MapCoordinates(position, rule.MapId));
                }

                return true;
            }
            case ADTArenaHordeWeapon.Lightning:
            {
                if (!PickTargets(survivor.Position, upgrade.Range, amount))
                    return false;

                foreach (var index in _picked)
                {
                    var enemy = _enemies[index];

                    if (upgrade.Effect is { } effect)
                        Spawn(effect, new MapCoordinates(enemy.Position, rule.MapId));

                    DamageEnemy(rule, session, enemy, damage, enemy.Position - survivor.Position, upgrade.Knockback, survivor.Team, now);
                }

                TryPlaySound(upgrade.Sound, survivor.Uid);
                return true;
            }
            case ADTArenaHordeWeapon.Flame:
            {
                FireFlame(rule, session, survivor, upgrade, level, damage, now);
                return true;
            }
            case ADTArenaHordeWeapon.Turret:
            {
                if (upgrade.Turret is not { } turretProto)
                    return false;

                var side = new Vector2(-survivor.Comp.Facing.Y, survivor.Comp.Facing.X);

                for (var i = 0; i < amount; i++)
                {
                    var offset = (i - (amount - 1) / 2f) * TurretSpacing;
                    var uid = Spawn(turretProto, new MapCoordinates(survivor.Position + side * offset, rule.MapId));
                    var turret = EnsureComp<ADTArenaHordeTurretComponent>(uid);
                    turret.Console = survivor.Comp.Console;
                    turret.Team = survivor.Team;
                    turret.Projectile = upgrade.Projectile;
                    turret.Sound = upgrade.Sound;
                    turret.Damage = damage;
                    turret.Range = upgrade.Range;
                    turret.Speed = upgrade.Speed * survivor.Comp.Velocity;
                    turret.Lifetime = upgrade.Range / MathF.Max(1f, upgrade.Speed) + 0.2f;
                    turret.Knockback = upgrade.Knockback;
                    turret.Pierce = upgrade.GetPierce(level);
                    turret.Interval = TimeSpan.FromSeconds(upgrade.Interval * survivor.Comp.Haste);
                    turret.NextFire = now + turret.Interval;
                    turret.ExpireAt = now + TimeSpan.FromSeconds(upgrade.Duration * survivor.Comp.Duration);
                }

                return true;
            }
            case ADTArenaHordeWeapon.Boomerang:
            {
                CollectTargets(survivor.Position, upgrade.Range);

                for (var i = 0; i < amount; i++)
                {
                    var direction = _targets.Count > 0
                        ? _enemies[_targets[_random.Next(_targets.Count)].Index].Position - survivor.Position
                        : new Angle(_random.NextFloat(0f, MathF.Tau)).RotateVec(Vector2.UnitY);

                    if (direction.LengthSquared() < 0.0001f)
                        direction = survivor.Comp.Facing;

                    SpawnProjectile(rule, survivor, upgrade, level, damage, survivor.Position, direction.Normalized(), now, true);
                }

                TryPlaySound(upgrade.Sound, survivor.Uid);
                return true;
            }
        }

        return false;
    }

    private void FireFlame(
        ADTArenaHordeRuleComponent rule,
        ADTArenaSessionComponent session,
        Survivor survivor,
        ADTArenaHordeUpgradePrototype upgrade,
        int level,
        float damage,
        TimeSpan now)
    {
        var forward = survivor.Comp.Facing;
        var range = upgrade.GetArea(level) * survivor.Comp.Area;
        var cos = MathF.Cos(FlameHalfAngle * MathF.PI / 180f);

        foreach (var enemy in _enemies)
        {
            var offset = enemy.Position - survivor.Position;
            var distance = offset.Length();

            if (distance > range + enemy.Comp.Radius)
                continue;

            if (distance > 0.3f && Vector2.Dot(offset / distance, forward) < cos)
                continue;

            DamageEnemy(rule, session, enemy, damage, offset, upgrade.Knockback, survivor.Team, now);
        }

        if (upgrade.Effect is not { } effect)
            return;

        for (var step = FlameStep; step <= range + 0.01f; step += FlameStep)
        {
            Spawn(effect, new MapCoordinates(survivor.Position + forward * step, rule.MapId));
        }

        TryPlaySound(upgrade.Sound, survivor.Uid);
    }

    private void UpdateTurrets(Entity<ADTArenaHordeRuleComponent> ent, ADTArenaSessionComponent session, TimeSpan now)
    {
        var rule = ent.Comp;

        var query = EntityQueryEnumerator<ADTArenaHordeTurretComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var turret, out var xform))
        {
            if (turret.Console != ent.Owner)
                continue;

            if (now >= turret.ExpireAt)
            {
                QueueDel(uid);
                continue;
            }

            if (now < turret.NextFire || turret.Projectile is not { } proto)
                continue;

            var position = _transform.GetWorldPosition(xform);
            CollectTargets(position, turret.Range);

            if (_targets.Count == 0)
                continue;

            turret.NextFire = now + turret.Interval;
            _targets.Sort((a, b) => a.Distance.CompareTo(b.Distance));

            var direction = _enemies[_targets[0].Index].Position - position;

            if (direction.LengthSquared() < 0.0001f)
                continue;

            direction = direction.Normalized();
            _transform.SetWorldRotation(uid, direction.ToWorldAngle());
            LaunchProjectile(rule, proto, turret.Console, turret.Team, null, turret.Damage, turret.Pierce, turret.Knockback, turret.Lifetime, turret.Speed, position, direction, now, null);
            TryPlaySound(turret.Sound, uid);
        }
    }

    private void CollectTargets(Vector2 origin, float range)
    {
        _targets.Clear();

        var rangeSquared = range * range;

        for (var i = 0; i < _enemies.Count; i++)
        {
            if (_enemies[i].Comp.Dead)
                continue;

            var distance = (_enemies[i].Position - origin).LengthSquared();

            if (distance <= rangeSquared)
                _targets.Add((distance, i));
        }
    }

    private bool PickTargets(Vector2 origin, float range, int amount)
    {
        _picked.Clear();
        CollectTargets(origin, range);

        if (_targets.Count == 0)
            return false;

        for (var i = 0; i < amount; i++)
        {
            _picked.Add(_targets[_random.Next(_targets.Count)].Index);
        }

        return true;
    }

    private void UpdateOrbit(
        ADTArenaHordeRuleComponent rule,
        ADTArenaSessionComponent session,
        Survivor survivor,
        ADTArenaHordeUpgradePrototype upgrade,
        int level,
        TimeSpan now)
    {
        var comp = survivor.Comp;

        if (comp.OrbitCount <= 0)
            return;

        var damage = upgrade.GetDamage(level) * comp.Might;
        var phase = (float) (now.TotalSeconds * comp.OrbitSpeed % Math.Tau);

        for (var i = 0; i < comp.OrbitCount; i++)
        {
            var angle = phase + MathF.Tau * i / comp.OrbitCount;
            var point = survivor.Position + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * comp.OrbitRadius;

            foreach (var enemy in _enemies)
            {
                if (enemy.Comp.Dead)
                    continue;

                var reach = enemy.Comp.Radius + OrbitHitRadius;

                if ((enemy.Position - point).LengthSquared() > reach * reach)
                    continue;

                if (comp.OrbitHits.TryGetValue(enemy.Uid, out var until) && now < until)
                    continue;

                comp.OrbitHits[enemy.Uid] = now + OrbitHitDelay;
                DamageEnemy(rule, session, enemy, damage, enemy.Position - survivor.Position, upgrade.Knockback, survivor.Team, now);
            }
        }
    }

    private void SpawnProjectile(
        ADTArenaHordeRuleComponent rule,
        Survivor survivor,
        ADTArenaHordeUpgradePrototype upgrade,
        int level,
        float damage,
        Vector2 origin,
        Vector2 direction,
        TimeSpan now,
        bool returning)
    {
        if (upgrade.Projectile is not { } proto)
            return;

        var lifetime = upgrade.Duration * survivor.Comp.Duration;
        var speed = upgrade.Speed * survivor.Comp.Velocity;
        var pierce = returning ? int.MaxValue : upgrade.GetPierce(level);
        TimeSpan? returnAt = returning ? now + TimeSpan.FromSeconds(lifetime / 2f) : null;

        if (returning)
            lifetime *= 2f;

        LaunchProjectile(rule, proto, survivor.Comp.Console, survivor.Team, returning ? survivor.Uid : null, damage, pierce, upgrade.Knockback, lifetime, speed, origin, direction, now, returnAt);
    }

    private void LaunchProjectile(
        ADTArenaHordeRuleComponent rule,
        EntProtoId proto,
        EntityUid? console,
        ADTArenaTeam team,
        EntityUid? owner,
        float damage,
        int pierce,
        float knockback,
        float lifetime,
        float speed,
        Vector2 origin,
        Vector2 direction,
        TimeSpan now,
        TimeSpan? returnAt)
    {
        var uid = Spawn(proto, new MapCoordinates(origin, rule.MapId));
        var projectile = EnsureComp<ADTArenaHordeProjectileComponent>(uid);
        projectile.Console = console;
        projectile.Team = team;
        projectile.Owner = owner;
        projectile.Damage = damage;
        projectile.Pierce = pierce;
        projectile.Knockback = knockback;
        projectile.Speed = speed;
        projectile.ReturnAt = returnAt;
        projectile.ExpireAt = now + TimeSpan.FromSeconds(lifetime);

        _transform.SetWorldRotation(uid, direction.ToWorldAngle());
        _physics.SetLinearVelocity(uid, direction * speed);
    }
}
