using System.Numerics;
using Content.Shared.ADT.Arena;
using Content.Shared.ADT.Arena.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.FixedPoint;
using Content.Shared.Popups;
using Robust.Shared.Map;
using Robust.Shared.Physics.Components;
using Robust.Shared.Random;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Arena;

public sealed partial class ADTArenaHordeSystem
{
    private const float PickupRange = 0.5f;
    private const float ItemPickupRange = 0.8f;
    private const float BombEffectSize = 1.5f;
    private const int MaxChoices = 3;
    private const float ReturnCatchRange = 0.6f;

    private static readonly TimeSpan GemSoundDelay = TimeSpan.FromSeconds(0.06);

    private void UpdateProjectiles(Entity<ADTArenaHordeRuleComponent> ent, ADTArenaSessionComponent session, TimeSpan now)
    {
        var rule = ent.Comp;

        var query = EntityQueryEnumerator<ADTArenaHordeProjectileComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var projectile, out var xform))
        {
            if (projectile.Console != ent.Owner || projectile.Pierce <= 0)
                continue;

            if (now >= projectile.ExpireAt)
            {
                projectile.Pierce = 0;
                QueueDel(uid);
                continue;
            }

            var position = _transform.GetWorldPosition(xform);

            if (projectile.Owner is { } owner)
            {
                if (projectile.ReturnAt is { } returnAt)
                {
                    if (now >= returnAt)
                    {
                        projectile.ReturnAt = null;
                        projectile.Hit.Clear();
                    }
                }
                else
                {
                    if (TerminatingOrDeleted(owner))
                    {
                        projectile.Pierce = 0;
                        QueueDel(uid);
                        continue;
                    }

                    var back = _transform.GetWorldPosition(owner) - position;

                    if (back.LengthSquared() < ReturnCatchRange * ReturnCatchRange)
                    {
                        projectile.Pierce = 0;
                        QueueDel(uid);
                        continue;
                    }

                    _physics.SetLinearVelocity(uid, back.Normalized() * projectile.Speed);
                }
            }
            else if (rule.Blocked.Contains(ToTile(rule, position)))
            {
                projectile.Pierce = 0;
                QueueDel(uid);
                continue;
            }

            var push = TryComp<PhysicsComponent>(uid, out var body) ? body.LinearVelocity : Vector2.Zero;

            foreach (var enemy in _enemies)
            {
                if (enemy.Comp.Dead || projectile.Hit.Contains(enemy.Uid))
                    continue;

                var reach = enemy.Comp.Radius + projectile.Radius;

                if ((enemy.Position - position).LengthSquared() > reach * reach)
                    continue;

                projectile.Hit.Add(enemy.Uid);
                DamageEnemy(rule, session, enemy, projectile.Damage, push, projectile.Knockback, projectile.Team, now);
                projectile.Pierce--;

                if (projectile.Pierce > 0)
                    continue;

                QueueDel(uid);
                break;
            }
        }
    }

    private void UpdateBombs(Entity<ADTArenaHordeRuleComponent> ent, ADTArenaSessionComponent session, TimeSpan now)
    {
        var rule = ent.Comp;

        for (var i = rule.Bombs.Count - 1; i >= 0; i--)
        {
            var bomb = rule.Bombs[i];

            if (now < bomb.At)
                continue;

            rule.Bombs.RemoveAt(i);

            if (bomb.Effect is { } effect)
            {
                var visual = Spawn(effect, new MapCoordinates(bomb.Position, rule.MapId));

                if (TryComp<ADTArenaHordeScaleComponent>(visual, out var scale))
                {
                    scale.Scale = bomb.Radius / BombEffectSize;
                    Dirty(visual, scale);
                }

                TryPlaySound(bomb.Sound, visual);
            }

            foreach (var enemy in _enemies)
            {
                var reach = bomb.Radius + enemy.Comp.Radius;

                if ((enemy.Position - bomb.Position).LengthSquared() <= reach * reach)
                    DamageEnemy(rule, session, enemy, bomb.Damage, enemy.Position - bomb.Position, bomb.Knockback, bomb.Team, now);
            }
        }
    }

    private void SpawnGem(ADTArenaHordeRuleComponent rule, EntityUid? console, Vector2 position, int xp)
    {
        if (xp <= 0)
            return;

        if (_gems >= rule.MaxGems && _mergeGem is { } merge && TryComp<ADTArenaHordePickupComponent>(merge, out var existing))
        {
            existing.Xp += xp;
            return;
        }

        var proto = xp >= 20 ? rule.GemLarge : xp >= 5 ? rule.GemMedium : rule.GemSmall;
        SpawnPickup(rule, console, proto, position, xp);
    }

    private void SpawnPickup(ADTArenaHordeRuleComponent rule, EntityUid? console, EntProtoId proto, Vector2 position, int xp)
    {
        var uid = Spawn(proto, new MapCoordinates(position, rule.MapId));

        if (!TryComp<ADTArenaHordePickupComponent>(uid, out var pickup))
        {
            QueueDel(uid);
            return;
        }

        pickup.Console = console;

        if (pickup.Kind != ADTArenaHordePickup.Xp)
            return;

        pickup.Xp = xp;
        _gems++;
        _mergeGem ??= uid;
    }

    private void UpdatePickups(Entity<ADTArenaHordeRuleComponent> ent, TimeSpan now)
    {
        var rule = ent.Comp;

        _gems = 0;
        _mergeGem = null;

        var query = EntityQueryEnumerator<ADTArenaHordePickupComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var pickup, out var xform))
        {
            if (pickup.Console != ent.Owner || TerminatingOrDeleted(uid))
                continue;

            if (pickup.Kind == ADTArenaHordePickup.Xp)
            {
                _gems++;
                _mergeGem ??= uid;
            }

            var position = _transform.GetWorldPosition(xform);
            Survivor? target = null;

            if (pickup.Target is { } current)
            {
                foreach (var survivor in _alive)
                {
                    if (survivor.Uid == current)
                        target = survivor;
                }

                if (target == null)
                {
                    pickup.Target = null;
                    _physics.SetLinearVelocity(uid, Vector2.Zero);
                }
            }

            if (target == null)
            {
                foreach (var survivor in _alive)
                {
                    var range = pickup.Kind == ADTArenaHordePickup.Xp ? survivor.Comp.Magnet : ItemPickupRange;

                    if ((survivor.Position - position).LengthSquared() > range * range)
                        continue;

                    target = survivor;
                    pickup.Target = survivor.Uid;
                    break;
                }
            }

            if (target is not { } collector)
                continue;

            var offset = collector.Position - position;

            if (offset.LengthSquared() > PickupRange * PickupRange)
            {
                _physics.SetLinearVelocity(uid, offset.Normalized() * rule.GemSpeed);
                continue;
            }

            Collect(ent, pickup, collector, now);

            if (pickup.Kind == ADTArenaHordePickup.Xp)
                _gems--;

            if (_mergeGem == uid)
                _mergeGem = null;

            QueueDel(uid);
        }
    }

    private void Collect(Entity<ADTArenaHordeRuleComponent> ent, ADTArenaHordePickupComponent pickup, Survivor collector, TimeSpan now)
    {
        var rule = ent.Comp;

        switch (pickup.Kind)
        {
            case ADTArenaHordePickup.Xp:
            {
                if (now >= collector.Comp.NextGemSound)
                {
                    collector.Comp.NextGemSound = now + GemSoundDelay;
                    _audio.PlayEntity(rule.GemSound, collector.Uid, collector.Uid);
                }

                GiveXp(rule, pickup.Xp);
                break;
            }
            case ADTArenaHordePickup.Heal:
            {
                Heal(rule, collector.Uid, rule.HealAmount);
                _audio.PlayPvs(rule.HealSound, collector.Uid);
                break;
            }
            case ADTArenaHordePickup.Magnet:
            {
                var gems = EntityQueryEnumerator<ADTArenaHordePickupComponent>();
                while (gems.MoveNext(out _, out var gem))
                {
                    if (gem.Console == ent.Owner && gem.Kind == ADTArenaHordePickup.Xp)
                        gem.Target = collector.Uid;
                }

                _audio.PlayPvs(rule.LevelSound, collector.Uid);
                break;
            }
        }
    }

    private void GiveXp(ADTArenaHordeRuleComponent rule, int amount)
    {
        var share = amount / (1f + rule.XpSharePerPlayer * (_alive.Count - 1));

        foreach (var survivor in _alive)
        {
            var comp = survivor.Comp;
            comp.XpCarry += share * comp.Growth;

            var whole = (int) comp.XpCarry;
            comp.XpCarry -= whole;
            comp.Xp += whole;

            var leveled = false;

            while (comp.Xp >= comp.XpNext)
            {
                comp.Xp -= comp.XpNext;
                comp.Level++;
                comp.XpNext = XpFor(rule, comp.Level);
                comp.PendingLevels++;
                leveled = true;
            }

            if (leveled)
            {
                _audio.PlayEntity(rule.LevelSound, survivor.Uid, survivor.Uid);
                _popup.PopupEntity(Loc.GetString("adt-arena-horde-level-up"), survivor.Uid, survivor.Uid, PopupType.Medium);
                Heal(rule, survivor.Uid, rule.LevelUpHeal);

                if (comp.Choices.Count == 0)
                    RollChoices(rule, (survivor.Uid, comp));
            }

            Dirty(survivor.Uid, comp);
        }
    }

    private void RollChoices(ADTArenaHordeRuleComponent rule, Entity<ADTArenaHordeSurvivorComponent> ent)
    {
        var comp = ent.Comp;
        comp.Choices.Clear();
        comp.ChoiceVersion++;

        if (comp.PendingLevels <= 0)
            return;

        var weapons = 0;
        var passives = 0;

        foreach (var id in comp.Upgrades.Keys)
        {
            if (!_prototypes.TryIndex(id, out var owned))
                continue;

            if (owned.Weapon != null)
                weapons++;
            else
                passives++;
        }

        var limit = MaxChoices + (_random.Prob(Math.Min(1f, comp.Luck)) ? 1 : 0);

        foreach (var id in rule.Upgrades)
        {
            if (comp.Choices.Count >= limit)
                break;

            if (CanEvolve(comp, id))
                comp.Choices.Add(id);
        }

        _candidates.Clear();

        foreach (var id in rule.Upgrades)
        {
            if (!_prototypes.TryIndex(id, out var upgrade) || upgrade.EvolvesFrom != null)
                continue;

            var level = comp.Upgrades.GetValueOrDefault(id);

            if (level >= upgrade.MaxLevel)
                continue;

            if (level == 0 && (upgrade.Weapon != null ? weapons >= rule.MaxWeapons : passives >= rule.MaxPassives))
                continue;

            _candidates.Add(id);
        }

        _random.Shuffle(_candidates);

        for (var i = 0; i < _candidates.Count && comp.Choices.Count < limit; i++)
        {
            comp.Choices.Add(_candidates[i]);
        }

        if (comp.Choices.Count > 0)
            return;

        comp.PendingLevels = 0;
        Heal(rule, ent.Owner, rule.HealAmount);
    }

    private bool CanEvolve(ADTArenaHordeSurvivorComponent comp, ProtoId<ADTArenaHordeUpgradePrototype> id)
    {
        if (comp.Upgrades.ContainsKey(id)
            || !_prototypes.TryIndex(id, out var evolution)
            || evolution.EvolvesFrom is not { } baseId
            || !_prototypes.TryIndex(baseId, out var baseUpgrade))
            return false;

        if (comp.Upgrades.GetValueOrDefault(baseId) < baseUpgrade.MaxLevel)
            return false;

        return evolution.Requires is not { } required || comp.Upgrades.ContainsKey(required);
    }

    private void Recalculate(ADTArenaHordeRuleComponent rule, Entity<ADTArenaHordeSurvivorComponent> ent)
    {
        var comp = ent.Comp;
        var speed = 1f;
        var magnet = 0f;

        comp.Might = 1f;
        comp.Haste = 1f;
        comp.Area = 1f;
        comp.Armor = 0f;
        comp.Regen = 0f;
        comp.Amount = 0;
        comp.Growth = 1f;
        comp.Duration = 1f;
        comp.Velocity = 1f;
        comp.Luck = 0f;
        comp.Revivals = 0;

        foreach (var (id, level) in comp.Upgrades)
        {
            if (!_prototypes.TryIndex(id, out var upgrade) || upgrade.Passive is not { } passive)
                continue;

            var value = upgrade.Value * level;

            switch (passive)
            {
                case ADTArenaHordePassive.Might:
                    comp.Might += value;
                    break;
                case ADTArenaHordePassive.Haste:
                    comp.Haste -= value;
                    break;
                case ADTArenaHordePassive.Area:
                    comp.Area += value;
                    break;
                case ADTArenaHordePassive.Speed:
                    speed += value;
                    break;
                case ADTArenaHordePassive.Magnet:
                    magnet += value;
                    break;
                case ADTArenaHordePassive.Armor:
                    comp.Armor += value;
                    break;
                case ADTArenaHordePassive.Regen:
                    comp.Regen += value;
                    break;
                case ADTArenaHordePassive.Amount:
                    comp.Amount += (int) MathF.Round(value);
                    break;
                case ADTArenaHordePassive.Growth:
                    comp.Growth += value;
                    break;
                case ADTArenaHordePassive.Duration:
                    comp.Duration += value;
                    break;
                case ADTArenaHordePassive.Velocity:
                    comp.Velocity += value;
                    break;
                case ADTArenaHordePassive.Luck:
                    comp.Luck += value;
                    break;
                case ADTArenaHordePassive.Revival:
                    comp.Revivals += (int) MathF.Round(value);
                    break;
            }
        }

        comp.Haste = MathF.Max(0.4f, comp.Haste);
        comp.Magnet = rule.BaseMagnet * (1f + magnet);
        comp.OrbitCount = 0;
        comp.OrbitRadius = 0f;
        comp.OrbitSpeed = 0f;
        comp.AuraRadius = 0f;

        foreach (var (id, level) in comp.Upgrades)
        {
            if (!_prototypes.TryIndex(id, out var upgrade) || upgrade.Weapon is not { } weapon)
                continue;

            if (weapon == ADTArenaHordeWeapon.Orbit)
            {
                comp.OrbitCount = upgrade.GetAmount(level) + comp.Amount;
                comp.OrbitRadius = upgrade.GetArea(level) * comp.Area;
                comp.OrbitSpeed = upgrade.Speed;
            }
            else if (weapon == ADTArenaHordeWeapon.Aura)
            {
                comp.AuraRadius = upgrade.GetArea(level) * comp.Area;
            }
        }

        if (MathF.Abs(comp.SpeedModifier - speed) < 0.001f)
            return;

        comp.SpeedModifier = speed;
        _speed.RefreshMovementSpeedModifiers(ent.Owner);
    }

    private void UpdateRevive(ADTArenaHordeRuleComponent rule, float frameTime)
    {
        var rangeSquared = rule.ReviveRange * rule.ReviveRange;

        foreach (var survivor in _survivors)
        {
            var comp = survivor.Comp;

            if (!comp.Downed || !_mobState.IsCritical(survivor.Uid))
                continue;

            var helped = false;

            foreach (var helper in _alive)
            {
                if ((helper.Position - survivor.Position).LengthSquared() <= rangeSquared)
                    helped = true;
            }

            var self = !helped && comp.RevivalsUsed < comp.Revivals;

            var old = comp.ReviveProgress;
            comp.ReviveProgress = helped || self
                ? comp.ReviveProgress + frameTime
                : MathF.Max(0f, comp.ReviveProgress - frameTime);

            if (comp.ReviveProgress >= rule.ReviveTime)
            {
                comp.ReviveProgress = 0f;

                if (self)
                    comp.RevivalsUsed++;

                Revive(rule, survivor.Uid);
                Dirty(survivor.Uid, comp);
                continue;
            }

            if ((int) (old * 4f) != (int) (comp.ReviveProgress * 4f))
                Dirty(survivor.Uid, comp);
        }
    }

    private void Revive(ADTArenaHordeRuleComponent rule, EntityUid uid)
    {
        if (!TryComp<DamageableComponent>(uid, out var damageable) || !_prototypes.TryIndex(rule.DamageType, out var type))
            return;

        _damageable.ClearAllDamage((uid, damageable));
        _damageable.TryChangeDamage(uid, new DamageSpecifier(type, FixedPoint2.New(rule.ReviveDamage)), true, false);
        _audio.PlayPvs(rule.ReviveSound, uid);
        _popup.PopupEntity(Loc.GetString("adt-arena-horde-revived"), uid, PopupType.Medium);
    }

    private void UpdateRegen(ADTArenaHordeRuleComponent rule, TimeSpan now)
    {
        foreach (var survivor in _alive)
        {
            if (survivor.Comp.Regen <= 0f || now < survivor.Comp.NextRegen)
                continue;

            survivor.Comp.NextRegen = now + TimeSpan.FromSeconds(1);

            if (TryComp<DamageableComponent>(survivor.Uid, out var damageable) && damageable.TotalDamage > 0)
                Heal(rule, survivor.Uid, survivor.Comp.Regen);
        }
    }
}
