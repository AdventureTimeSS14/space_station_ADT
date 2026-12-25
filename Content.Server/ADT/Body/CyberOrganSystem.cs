using Content.Server.Body.Systems;
using Content.Shared.ADT.Body.OrganHealth;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Emp;
using Content.Shared.FixedPoint;
using Content.Shared.Jittering;
using Content.Shared.Medical;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Body;

public sealed class CyberOrganSystem : EntitySystem
{
    private static readonly TimeSpan DecayStep = TimeSpan.FromSeconds(1);
    private static readonly ProtoId<DamageTypePrototype> Poison = "Poison";

    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private BodySystem _body = default!;
    [Dependency] private OrganHealthSystem _organHealth = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedJitteringSystem _jittering = default!;
    [Dependency] private VomitSystem _vomit = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BodyComponent, EmpPulseEvent>(OnBodyEmpPulse);
        SubscribeLocalEvent<CyberOrganComponent, BodyRelayedEvent<EmpPulseEvent>>(OnEmpPulse);
        SubscribeLocalEvent<CyberOrganComponent, OrganGotInsertedEvent>(OnInserted);
        SubscribeLocalEvent<CyberOrganComponent, OrganGotRemovedEvent>(OnRemoved);
    }

    private void OnBodyEmpPulse(Entity<BodyComponent> ent, ref EmpPulseEvent args)
    {
        _body.RelayEvent(ent, ref args);
    }

    private void OnEmpPulse(Entity<CyberOrganComponent> ent, ref BodyRelayedEvent<EmpPulseEvent> args)
    {
        var body = args.Body.Owner;
        var comp = ent.Comp;

        if (_timing.CurTime >= comp.NextEffect)
        {
            comp.NextEffect = _timing.CurTime + comp.EffectCooldown;

            if (comp.EmpDamage != null)
                _damageable.TryChangeDamage(body, comp.EmpDamage, ignoreResistances: true, interruptsDoAfters: false);

            if (comp.EmpJitter > TimeSpan.Zero)
                _jittering.DoJitter(body, comp.EmpJitter, true);

            if (comp.EmpVomit)
                _vomit.Vomit(body);
        }

        if (comp.EmpOrganDamage > 0f && _random.Prob(comp.EmpOrganDamageChance))
            _organHealth.ChangeDamage(ent.Owner, comp.EmpOrganDamage);

        if (!comp.Decaying && _random.Prob(comp.EmpFailureChance))
            comp.Decaying = true;

        var ev = args.Args;
        ev.Affected = true;
        args.Args = ev;
    }

    private void OnInserted(Entity<CyberOrganComponent> ent, ref OrganGotInsertedEvent args)
    {
        ApplyStaminaCooldown(ent, args.Target, ent.Comp.StaminaCooldownMultiplier);
    }

    private void OnRemoved(Entity<CyberOrganComponent> ent, ref OrganGotRemovedEvent args)
    {
        if (ent.Comp.StaminaCooldownMultiplier > 0f)
            ApplyStaminaCooldown(ent, args.Target, 1f / ent.Comp.StaminaCooldownMultiplier);
    }

    private void ApplyStaminaCooldown(Entity<CyberOrganComponent> ent, EntityUid body, float multiplier)
    {
        if (MathHelper.CloseTo(multiplier, 1f) || multiplier <= 0f || !TryComp<StaminaComponent>(body, out var stamina))
            return;

        stamina.Cooldown *= multiplier;
        Dirty(body, stamina);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<CyberOrganComponent, OrganHealthComponent, OrganComponent>();
        while (query.MoveNext(out var uid, out var cyber, out var health, out var organ))
        {
            if (organ.Body is not { } body || _timing.CurTime < cyber.NextDecay)
                continue;

            cyber.NextDecay = _timing.CurTime + DecayStep;
            var seconds = (float) DecayStep.TotalSeconds;

            if (cyber.Decaying)
                _organHealth.ChangeDamage((uid, health), health.MaxDamage * (float) (DecayStep / cyber.DecayDuration));

            if (cyber.SelfRepairRate > 0f && health.Damage > 0f && !HasToxins(body))
                _organHealth.ChangeDamage((uid, health), -cyber.SelfRepairRate * seconds);

            if (cyber.FilteredReagents.Count > 0 && cyber.FilterRate > FixedPoint2.Zero)
                FilterGases(uid, cyber);

            if (cyber.PoisonHealRate > 0f && health.Stage < OrganStage.Damaged && HasToxins(body))
                HealPoison(body, cyber.PoisonHealRate * seconds);
        }
    }

    private void HealPoison(EntityUid body, float amount)
    {
        var heal = new DamageSpecifier();
        heal.DamageDict[Poison] = FixedPoint2.New(-amount);
        _damageable.TryChangeDamage(body, heal, ignoreResistances: true, interruptsDoAfters: false);
    }

    private bool HasToxins(EntityUid body)
    {
        if (!TryComp<DamageableComponent>(body, out var damageable))
            return false;

        var damage = _damageable.GetAllDamage((body, damageable));
        return damage.DamageDict.TryGetValue(Poison, out var poison) && poison > FixedPoint2.Zero;
    }

    private void FilterGases(EntityUid organ, CyberOrganComponent cyber)
    {
        if (!TryComp<LungComponent>(organ, out var lung))
            return;

        var solution = lung.Solution;
        if (solution is not { } lungSolution)
            return;

        foreach (var reagent in cyber.FilteredReagents)
        {
            _solution.RemoveReagent(lungSolution, reagent.Id, cyber.FilterRate);
        }
    }
}
