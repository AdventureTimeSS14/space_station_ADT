using System.Linq;
using Content.Shared.ADT.Heretic.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Hands;
using Content.Shared.Heretic;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared.ADT.Heretic.Systems;

public sealed partial class RaggedSwordSystem : EntitySystem
{
    private static readonly ProtoId<DamageGroupPrototype>[] HealGroups = { "Brute", "Burn", "Toxin", "Airloss" };
    private const float HealInterval = 1f;

    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedHereticCombatMarkSystem _combatMark = default!;
    [Dependency] private SharedHereticSystem _heretic = default!;
    [Dependency] private MovementSpeedModifierSystem _movement = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private INetManager _net = default!;

    private float _healAccumulator;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RaggedSwordComponent, GotEquippedHandEvent>(OnEquippedHand);
        SubscribeLocalEvent<RaggedSwordComponent, GotUnequippedHandEvent>(OnUnequippedHand);
        SubscribeLocalEvent<RaggedSwordComponent, ComponentRemove>(OnRemove);
        SubscribeLocalEvent<RaggedSwordComponent, GetMeleeDamageEvent>(OnGetMeleeDamage);
        SubscribeLocalEvent<RaggedSwordComponent, MeleeHitEvent>(OnMeleeHit);
        SubscribeLocalEvent<MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<RaggedSwordWielderComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (!_net.IsServer)
            return;

        _healAccumulator += frameTime;

        if (_healAccumulator < HealInterval)
            return;

        _healAccumulator = 0f;

        var query = EntityQueryEnumerator<RaggedSwordComponent>();
        while (query.MoveNext(out _, out var comp))
        {
            if (comp.User is not { } user || TerminatingOrDeleted(user))
                continue;

            if (_mobState.IsDead(user) || !TryComp<DamageableComponent>(user, out var damageable))
                continue;

            var perGroup = MathF.Min(comp.BaseHealPerGroup + comp.HealPerKill * comp.Kills, comp.MaxHealPerGroup);

            foreach (var group in HealGroups)
                _damageable.HealEvenly((user, damageable), -(FixedPoint2) perGroup, group);
        }
    }

    private void OnEquippedHand(Entity<RaggedSwordComponent> ent, ref GotEquippedHandEvent args)
    {
        if (!_net.IsServer)
            return;

        ent.Comp.User = args.User;
        ApplySpeedBonus(ent.Comp, args.User);
    }

    private void OnUnequippedHand(Entity<RaggedSwordComponent> ent, ref GotUnequippedHandEvent args)
    {
        if (!_net.IsServer)
            return;

        ent.Comp.User = null;
        RemoveSpeedBonus(args.User);
    }

    private void OnRemove(Entity<RaggedSwordComponent> ent, ref ComponentRemove args)
    {
        if (!_net.IsServer || ent.Comp.User is not { } user)
            return;

        ent.Comp.User = null;
        RemoveSpeedBonus(user);
    }

    private void ApplySpeedBonus(RaggedSwordComponent sword, EntityUid user)
    {
        var bonus = MathF.Min(sword.Kills * sword.SpeedPerKill, sword.MaxSpeedBonus);

        if (bonus <= 0f)
        {
            RemoveSpeedBonus(user);
            return;
        }

        var wielder = EnsureComp<RaggedSwordWielderComponent>(user);
        wielder.SpeedBonus = bonus;
        Dirty(user, wielder);

        _movement.RefreshMovementSpeedModifiers(user);
    }

    private void RemoveSpeedBonus(EntityUid user)
    {
        if (!RemComp<RaggedSwordWielderComponent>(user))
            return;

        _movement.RefreshMovementSpeedModifiers(user);
    }

    private void OnRefreshSpeed(Entity<RaggedSwordWielderComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (ent.Comp.SpeedBonus > 0f)
            args.ModifySpeed(1f + ent.Comp.SpeedBonus);
    }

    private void OnGetMeleeDamage(Entity<RaggedSwordComponent> ent, ref GetMeleeDamageEvent args)
    {
        var maxBonus = ent.Comp.MaxDamage - ent.Comp.BaseDamage;
        if (maxBonus <= FixedPoint2.Zero)
            return;

        var bonus = FixedPoint2.Min(ent.Comp.DamagePerKill * ent.Comp.Kills, maxBonus);
        if (bonus <= FixedPoint2.Zero)
            return;

        args.Damage += new DamageSpecifier
        {
            DamageDict =
            {
                { "Slash", bonus },
            },
        };
    }

    private void OnMeleeHit(Entity<RaggedSwordComponent> ent, ref MeleeHitEvent args)
    {
        if (!args.IsHit)
            return;

        if (_heretic.TryGetHereticComponent(args.User, out var heretic, out _))
        {
            foreach (var hit in args.HitEntities)
            {
                if (TryComp<HereticCombatMarkComponent>(hit, out var mark))
                    _combatMark.ApplyMarkEffect(hit, mark, heretic.CurrentPath, args.User, heretic);
            }
        }

        if (!_net.IsServer)
            return;

        var now = _timing.CurTime;
        if (ent.Comp.RecentHits.Count > 0)
        {
            var expired = ent.Comp.RecentHits
                .Where(kv => now - kv.Value.Time > ent.Comp.KillCreditWindow)
                .Select(kv => kv.Key)
                .ToList();

            foreach (var target in expired)
                ent.Comp.RecentHits.Remove(target);
        }

        foreach (var hit in args.HitEntities)
        {
            if (HasComp<MobStateComponent>(hit))
                ent.Comp.RecentHits[hit] = (now, args.User);
        }
    }

    private void OnMobStateChanged(MobStateChangedEvent args)
    {
        if (!_net.IsServer || args.NewMobState != MobState.Dead || args.Origin is not { } killer)
            return;

        var query = EntityQueryEnumerator<RaggedSwordComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (!comp.RecentHits.Remove(args.Target, out var recent))
                continue;

            if (recent.User != killer || _timing.CurTime - recent.Time > comp.KillCreditWindow)
                continue;

            comp.Kills++;
            Dirty(uid, comp);

            if (comp.User is { } user && !TerminatingOrDeleted(user))
                ApplySpeedBonus(comp, user);

            break;
        }
    }
}