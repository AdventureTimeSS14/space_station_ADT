using Content.Shared.ADT.Body.Necrosis;
using Content.Shared.ADT.Surgery.Components;
using Content.Shared.Body;
using Content.Shared.Damage.Components;
using Content.Shared.Examine;
using Content.Shared.Rejuvenate;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Body.OrganHealth;

public sealed class OrganHealthSystem : EntitySystem
{
    [Dependency] private BodySystem _body = default!;
    [Dependency] private ADTLimbNecrosisSystem _necrosis = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<OrganHealthComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<OrganHealthComponent, RejuvenateEvent>(OnRejuvenate);
        SubscribeLocalEvent<BodyComponent, RejuvenateEvent>(OnBodyRejuvenate);
    }

    private void OnRejuvenate(Entity<OrganHealthComponent> ent, ref RejuvenateEvent args)
    {
        SetDamage((ent, ent.Comp), 0f);
        SetOperated((ent, ent.Comp), false);
    }

    private void OnBodyRejuvenate(Entity<BodyComponent> ent, ref RejuvenateEvent args)
    {
        foreach (var organ in _body.EnumerateOrgans<OrganHealthComponent>(ent.Owner))
        {
            SetDamage((organ.Owner, organ.Comp2), 0f);
            SetOperated((organ.Owner, organ.Comp2), false);
        }

        _necrosis.ReviveAll(ent.Owner);
    }

    private void OnExamined(Entity<OrganHealthComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        var robotic = ent.Comp.Kind == OrganKind.Robotic;
        var message = ent.Comp.Stage switch
        {
            OrganStage.Failing => robotic ? "organ-health-examine-failing-robotic" : "organ-health-examine-failing",
            OrganStage.Damaged => robotic ? "organ-health-examine-damaged-robotic" : "organ-health-examine-damaged",
            _ => null,
        };

        if (message != null)
            args.PushMarkup(Loc.GetString(message));
    }

    public bool TryGetOrgan(EntityUid body, ProtoId<OrganCategoryPrototype> category, out Entity<OrganHealthComponent> organ)
    {
        return TryPickOrgan(body, category, false, out organ);
    }

    public bool TryGetWorstOrgan(EntityUid body, ProtoId<OrganCategoryPrototype> category, out Entity<OrganHealthComponent> organ)
    {
        return TryPickOrgan(body, category, true, out organ);
    }

    private bool TryPickOrgan(EntityUid body, ProtoId<OrganCategoryPrototype> category, bool worst, out Entity<OrganHealthComponent> organ)
    {
        organ = default;
        OrganHealthComponent? picked = null;

        foreach (var candidate in _body.EnumerateOrgans<OrganHealthComponent>(body))
        {
            if (candidate.Comp1.Category != category)
                continue;

            if (picked != null)
            {
                var difference = CompareDamage(candidate.Comp2, picked);
                if (worst ? difference <= 0 : difference >= 0)
                    continue;
            }

            picked = candidate.Comp2;
            organ = (candidate.Owner, candidate.Comp2);
        }

        return picked != null;
    }

    private static int CompareDamage(OrganHealthComponent first, OrganHealthComponent second)
    {
        var stage = first.Stage.CompareTo(second.Stage);
        return stage != 0 ? stage : (first.Damage / first.MaxDamage).CompareTo(second.Damage / second.MaxDamage);
    }

    public int CountMissing(EntityUid body, ProtoId<OrganCategoryPrototype> category)
    {
        var missing = 1;
        if (TryComp<ADTSurgicalAnatomyComponent>(body, out var anatomy) && anatomy.OrganCounts.TryGetValue(category, out var count))
            missing = count;

        foreach (var organ in _body.EnumerateOrgans<OrganComponent>(body))
        {
            if (organ.Comp1.Category == category)
                missing--;
        }

        return Math.Max(0, missing);
    }

    public bool HasRoom(EntityUid body, ProtoId<OrganCategoryPrototype> category)
    {
        return CountMissing(body, category) > 0;
    }

    public bool ChangeDamage(Entity<OrganHealthComponent?> organ, float amount, OrganKind? kind = null)
    {
        if (!Resolve(organ, ref organ.Comp, false) || amount == 0f)
            return false;

        if (kind != null && organ.Comp.Kind != kind)
            return false;

        if (amount > 0f
            && CompOrNull<OrganComponent>(organ)?.Body is { } body
            && HasComp<GodmodeComponent>(body))
            return false;

        return SetDamage(organ, organ.Comp.Damage + amount);
    }

    public bool ChangeDamage(EntityUid body, ProtoId<OrganCategoryPrototype> category, float amount, OrganKind? kind = null)
    {
        if (amount <= 0f)
            return TryGetWorstOrgan(body, category, out var worst) && ChangeDamage((worst.Owner, worst.Comp), amount, kind);

        var targets = new List<Entity<OrganHealthComponent?>>();
        foreach (var organ in _body.EnumerateOrgans<OrganHealthComponent>(body))
        {
            if (organ.Comp1.Category != category
                || kind != null && organ.Comp2.Kind != kind
                || organ.Comp2.Stage == OrganStage.Failing)
                continue;

            targets.Add((organ.Owner, organ.Comp2));
        }

        var changed = false;
        foreach (var target in targets)
        {
            changed |= ChangeDamage(target, amount / targets.Count);
        }

        return changed;
    }

    public void Rot(Entity<OrganHealthComponent?> organ, float amount)
    {
        if (!Resolve(organ, ref organ.Comp, false))
            return;

        ChangeDamage(organ, amount);
        organ.Comp.Rotten = organ.Comp.Stage == OrganStage.Failing;
    }

    public void SetOperated(Entity<OrganHealthComponent?> organ, bool operated)
    {
        if (!Resolve(organ, ref organ.Comp, false) || organ.Comp.Operated == operated)
            return;

        organ.Comp.Operated = operated;
        Dirty(organ);
    }

    public bool SetDamage(Entity<OrganHealthComponent?> organ, float damage)
    {
        if (!Resolve(organ, ref organ.Comp, false))
            return false;

        damage = Math.Clamp(damage, 0f, organ.Comp.MaxDamage);
        if (MathHelper.CloseTo(damage, organ.Comp.Damage))
            return false;

        organ.Comp.Damage = damage;

        var oldStage = organ.Comp.Stage;
        organ.Comp.Stage = GetStage(organ.Comp);
        if (organ.Comp.Stage == OrganStage.Healthy)
            organ.Comp.Operated = false;

        if (organ.Comp.Stage != OrganStage.Failing)
            organ.Comp.Rotten = false;

        Dirty(organ);

        if (oldStage == organ.Comp.Stage)
            return true;

        var body = CompOrNull<OrganComponent>(organ)?.Body;
        var ev = new OrganStageChangedEvent(body, oldStage, organ.Comp.Stage);
        RaiseLocalEvent(organ, ref ev);
        return true;
    }

    public static bool CanRegenerate(OrganHealthComponent comp)
    {
        return comp.Kind == OrganKind.Organic
               && comp.Damage > 0f
               && comp.Damage <= comp.MaxDamage * comp.RegenThreshold;
    }

    public static OrganStage GetStage(OrganHealthComponent comp)
    {
        if (comp.Damage >= comp.MaxDamage)
            return OrganStage.Failing;

        if (comp.Damage > comp.MaxDamage * comp.HighThreshold)
            return OrganStage.Damaged;

        if (comp.Damage > comp.MaxDamage * comp.LowThreshold)
            return OrganStage.Bruised;

        return OrganStage.Healthy;
    }
}
