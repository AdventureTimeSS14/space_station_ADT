using System.Linq;
using Content.Shared.ADT.Autopsy;
using Content.Shared.ADT.Body.Allergies;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Explosion;
using Content.Shared.FixedPoint;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Projectiles;
using Content.Shared.Rejuvenate;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Autopsy;

public sealed partial class ADTWoundRecordSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTWoundRecordComponent, AttackedEvent>(OnAttacked);
        SubscribeLocalEvent<ADTWoundRecordComponent, ProjectileHitAttemptEvent>(OnProjectileHit);
        SubscribeLocalEvent<ADTWoundRecordComponent, ThrowHitByEvent>(OnThrowHit);
        SubscribeLocalEvent<ADTWoundRecordComponent, BeforeExplodeEvent>(OnBeforeExplode);
        SubscribeLocalEvent<ADTWoundRecordComponent, DamageChangedEvent>(OnDamageChanged);
        SubscribeLocalEvent<ADTWoundRecordComponent, MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<ADTWoundRecordComponent, GetReagentEffectsEvent>(OnReagentMetabolized);
        SubscribeLocalEvent<ADTWoundRecordComponent, RejuvenateEvent>(OnRejuvenate);
    }

    private void OnAttacked(Entity<ADTWoundRecordComponent> ent, ref AttackedEvent args)
    {
        var source = args.Used == args.User ? GetAttackerSource(args.User) : ADTWoundSource.Melee;
        SetPendingHit(ent, source, args.Used, args.User);
    }

    private void OnProjectileHit(Entity<ADTWoundRecordComponent> ent, ref ProjectileHitAttemptEvent args)
    {
        var weapon = args.Projectile;
        if (TryComp<ProjectileComponent>(args.Projectile, out var projectile) && Exists(projectile.Weapon))
            weapon = projectile.Weapon;

        var source = HasComp<MobStateComponent>(weapon) ? ADTWoundSource.Creature : ADTWoundSource.Ranged;
        SetPendingHit(ent, source, weapon, args.Shooter);
    }

    private void OnThrowHit(Entity<ADTWoundRecordComponent> ent, ref ThrowHitByEvent args)
    {
        SetPendingHit(ent, ADTWoundSource.Melee, args.Thrown, args.Component.Thrower);
    }

    private void OnBeforeExplode(Entity<ADTWoundRecordComponent> ent, ref BeforeExplodeEvent args)
    {
        SetPendingHit(ent, ADTWoundSource.Explosion, null, null);
    }

    private void SetPendingHit(Entity<ADTWoundRecordComponent> ent, ADTWoundSource source, EntityUid? weapon, EntityUid? origin)
    {
        ent.Comp.PendingHit = new ADTPendingHit(source, weapon, origin, _timing.CurTick);
    }

    private void OnDamageChanged(Entity<ADTWoundRecordComponent> ent, ref DamageChangedEvent args)
    {
        if (!args.DamageIncreased || args.DamageDelta is not { } delta)
            return;

        if (TryGetHit(ent, args.Origin, out var source, out var weapon) && TryRecordHit(ent, source, weapon, delta))
            return;

        RecordEnvironment(ent, delta);
    }

    private bool TryGetHit(Entity<ADTWoundRecordComponent> ent, EntityUid? origin, out ADTWoundSource source, out EntityUid? weapon)
    {
        source = default;
        weapon = null;

        if (ent.Comp.PendingHit is { } pending)
        {
            var expired = pending.Tick != _timing.CurTick;
            if (expired || pending.Origin == origin)
                ent.Comp.PendingHit = null;

            if (!expired && pending.Origin == origin)
            {
                source = pending.Source;
                weapon = pending.Weapon;
                return true;
            }
        }

        if (origin is not { } attacker || attacker == ent.Owner || !Exists(attacker))
            return false;

        weapon = attacker;

        if (HasComp<MobStateComponent>(attacker))
        {
            source = GetAttackerSource(attacker);
            return source == ADTWoundSource.Creature;
        }

        source = ADTWoundSource.Ranged;
        return HasComp<GunComponent>(attacker);
    }

    private ADTWoundSource GetAttackerSource(EntityUid attacker)
    {
        return HasComp<HumanoidProfileComponent>(attacker) ? ADTWoundSource.Unarmed : ADTWoundSource.Creature;
    }

    private bool TryRecordHit(Entity<ADTWoundRecordComponent> ent, ADTWoundSource source, EntityUid? weapon, DamageSpecifier delta)
    {
        if (GetKind(source, delta) is not { } kind)
            return false;

        var name = GetWeaponName(kind, weapon);
        var record = EnsureRecord(ent, $"{kind.ID}:{name}", kind, name);
        record.Hits++;
        record.LastHit = _timing.CurTime;

        foreach (var (type, amount) in delta.DamageDict)
        {
            AddDamage(record, type, amount);
        }

        return true;
    }

    private void RecordEnvironment(Entity<ADTWoundRecordComponent> ent, DamageSpecifier delta)
    {
        foreach (var (type, amount) in delta.DamageDict)
        {
            if (amount <= FixedPoint2.Zero)
                continue;

            if (!ent.Comp.Wounds.TryGetValue(type.Id, out var record))
            {
                if (GetKind(ADTWoundSource.Environment, delta) is not { } kind)
                    return;

                record = EnsureRecord(ent, type.Id, kind, string.Empty);
            }

            record.LastHit = _timing.CurTime;
            AddDamage(record, type, amount);
        }
    }

    private ADTWoundRecord EnsureRecord(Entity<ADTWoundRecordComponent> ent, string key, ADTWoundKindPrototype kind, string weapon)
    {
        if (ent.Comp.Wounds.TryGetValue(key, out var record))
            return record;

        record = new ADTWoundRecord
        {
            Kind = kind.ID,
            Weapon = weapon,
        };
        ent.Comp.Wounds.Add(key, record);
        return record;
    }

    private void AddDamage(ADTWoundRecord record, ProtoId<DamageTypePrototype> type, FixedPoint2 amount)
    {
        if (amount <= FixedPoint2.Zero)
            return;

        record.TotalDamage += amount;
        record.DamageByType[type] = record.DamageByType.GetValueOrDefault(type) + amount;
    }

    private ADTWoundKindPrototype? GetKind(ADTWoundSource source, DamageSpecifier delta)
    {
        ADTWoundKindPrototype? best = null;
        var bestDamage = FixedPoint2.Zero;

        foreach (var kind in ProtoMan.EnumeratePrototypes<ADTWoundKindPrototype>())
        {
            if (kind.Source != source)
                continue;

            var damage = FixedPoint2.Zero;
            foreach (var (type, amount) in delta.DamageDict)
            {
                if (amount > FixedPoint2.Zero && (kind.DamageTypes.Count == 0 || kind.DamageTypes.Contains(type)))
                    damage += amount;
            }

            if (damage <= FixedPoint2.Zero || damage < bestDamage)
                continue;

            if (best != null && damage == bestDamage && kind.Priority <= best.Priority)
                continue;

            best = kind;
            bestDamage = damage;
        }

        return best;
    }

    private string GetWeaponName(ADTWoundKindPrototype kind, EntityUid? weapon)
    {
        if (weapon is not { } uid || !Exists(uid))
            return string.Empty;

        if (kind.SpeciesVariants
            && TryComp<HumanoidProfileComponent>(uid, out var humanoid)
            && ProtoMan.TryIndex(humanoid.Species, out var species))
            return Loc.GetString(species.Name);

        if (Prototype(uid) is not { } proto)
            return Name(uid);

        var name = GetPrototypeName(kind, proto);
        return string.IsNullOrWhiteSpace(name) ? Name(uid) : name;
    }

    private string GetPrototypeName(ADTWoundKindPrototype kind, EntityPrototype proto)
    {
        return kind.NameOverrides.TryGetValue(proto.ID, out var nameOverride) ? Loc.GetString(nameOverride) : proto.Name;
    }

    public List<string> GetVariants(ADTWoundRecord record)
    {
        if (record.Variants != null)
            return record.Variants;

        record.Variants = new List<string>();

        if (string.IsNullOrWhiteSpace(record.Weapon) || !ProtoMan.TryIndex(record.Kind, out var kind) || kind.VariantCount <= 0)
            return record.Variants;

        var others = GetVariantNames(kind)
            .Where(name => !string.IsNullOrWhiteSpace(name) && name != record.Weapon)
            .Distinct()
            .ToList();
        _random.Shuffle(others);

        record.Variants.Add(record.Weapon);
        record.Variants.AddRange(others.Take(kind.VariantCount - 1));
        _random.Shuffle(record.Variants);
        return record.Variants;
    }

    private IEnumerable<string> GetVariantNames(ADTWoundKindPrototype kind)
    {
        if (kind.SpeciesVariants)
        {
            foreach (var species in ProtoMan.EnumeratePrototypes<SpeciesPrototype>())
            {
                if (species.RoundStart)
                    yield return Loc.GetString(species.Name);
            }
        }

        foreach (var variant in kind.Variants)
        {
            if (ProtoMan.TryIndex(variant, out var proto))
                yield return GetPrototypeName(kind, proto);
        }
    }

    private void OnMobStateChanged(Entity<ADTWoundRecordComponent> ent, ref MobStateChangedEvent args)
    {
        ent.Comp.TimeOfDeath = args.NewMobState == MobState.Dead ? _timing.CurTime : null;
    }

    private void OnReagentMetabolized(Entity<ADTWoundRecordComponent> ent, ref GetReagentEffectsEvent args)
    {
        ent.Comp.ReagentTraces[args.Reagent.Prototype] = _timing.CurTime;
    }

    private void OnRejuvenate(Entity<ADTWoundRecordComponent> ent, ref RejuvenateEvent args)
    {
        ent.Comp.Wounds.Clear();
        ent.Comp.ReagentTraces.Clear();
        ent.Comp.PendingHit = null;
        ent.Comp.TimeOfDeath = null;
    }
}
