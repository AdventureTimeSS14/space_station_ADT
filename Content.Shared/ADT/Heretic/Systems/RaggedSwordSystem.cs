using Content.Shared.ADT.Heretic.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Hands;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Heretic;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared.ADT.Heretic.Systems;

public sealed partial class RaggedSwordSystem : EntitySystem
{
    [Dependency] private readonly DamageableSystem _damageable = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly SharedHereticCombatMarkSystem _combatMark = default!;
    [Dependency] private readonly SharedHereticSystem _heretic = default!;
    [Dependency] private readonly MovementSpeedModifierSystem _movement = default!;
    [Dependency] private readonly SharedHandsSystem _hands = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly INetManager _net = default!;

    private readonly List<EntityUid> _expired = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RaggedSwordComponent, GotEquippedHandEvent>(OnEquippedHand);
        SubscribeLocalEvent<RaggedSwordComponent, GotUnequippedHandEvent>(OnUnequippedHand);
        SubscribeLocalEvent<RaggedSwordComponent, GetMeleeDamageEvent>(OnGetMeleeDamage);
        SubscribeLocalEvent<RaggedSwordComponent, MeleeHitEvent>(OnMeleeHit);
        SubscribeLocalEvent<RaggedSwordComponent, HeldRelayedEvent<RefreshMovementSpeedModifiersEvent>>(OnRefreshSpeed);
        SubscribeLocalEvent<MobStateChangedEvent>(OnMobStateChanged);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_net.IsClient)
            return;

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<RaggedSwordComponent>();
        while (query.MoveNext(out _, out var comp))
        {
            if (comp.User is not { } user || now < comp.NextHeal)
                continue;

            comp.NextHeal = now + comp.HealInterval;

            if (TerminatingOrDeleted(user) || _mobState.IsDead(user))
                continue;

            var perGroup = MathF.Min(comp.BaseHealPerGroup + comp.HealPerKill * comp.Kills, comp.MaxHealPerGroup);
            foreach (var group in comp.HealGroups)
            {
                _damageable.HealEvenly(user, -(FixedPoint2) perGroup, group);
            }
        }
    }

    private void OnEquippedHand(Entity<RaggedSwordComponent> ent, ref GotEquippedHandEvent args)
    {
        ent.Comp.User = args.User;
        _movement.RefreshMovementSpeedModifiers(args.User);
    }

    private void OnUnequippedHand(Entity<RaggedSwordComponent> ent, ref GotUnequippedHandEvent args)
    {
        ent.Comp.User = null;
        _movement.RefreshMovementSpeedModifiers(args.User);
    }

    private void OnRefreshSpeed(Entity<RaggedSwordComponent> ent, ref HeldRelayedEvent<RefreshMovementSpeedModifiersEvent> args)
    {
        var bonus = MathF.Min(ent.Comp.Kills * ent.Comp.SpeedPerKill, ent.Comp.MaxSpeedBonus);
        if (bonus > 0f)
            args.Args.ModifySpeed(1f + bonus);
    }

    private void OnGetMeleeDamage(Entity<RaggedSwordComponent> ent, ref GetMeleeDamageEvent args)
    {
        var bonus = FixedPoint2.Min(ent.Comp.DamagePerKill * ent.Comp.Kills, ent.Comp.MaxBonusDamage);
        if (bonus <= FixedPoint2.Zero)
            return;

        args.Damage += new DamageSpecifier
        {
            DamageDict =
            {
                { ent.Comp.BonusDamageType, bonus },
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

        if (_net.IsClient)
            return;

        var now = _timing.CurTime;
        _expired.Clear();
        foreach (var (target, time) in ent.Comp.RecentHits)
        {
            if (now - time > ent.Comp.KillCreditWindow)
                _expired.Add(target);
        }

        foreach (var target in _expired)
        {
            ent.Comp.RecentHits.Remove(target);
        }

        foreach (var hit in args.HitEntities)
        {
            if (HasComp<MobStateComponent>(hit))
                ent.Comp.RecentHits[hit] = now;
        }
    }

    private void OnMobStateChanged(MobStateChangedEvent args)
    {
        if (_net.IsClient || args.NewMobState != MobState.Dead || args.Origin is not { } killer)
            return;

        foreach (var held in _hands.EnumerateHeld(killer))
        {
            if (!TryComp<RaggedSwordComponent>(held, out var comp))
                continue;

            if (!comp.RecentHits.Remove(args.Target, out var time) || _timing.CurTime - time > comp.KillCreditWindow)
                continue;

            comp.Kills++;
            Dirty(held, comp);
            _movement.RefreshMovementSpeedModifiers(killer);
            return;
        }
    }
}
