using Content.Shared.ADT.Body.OrganHealth;
using Content.Shared.ADT.Salvage.Components;
using Content.Shared.Body;
using Content.Shared.Metabolism;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.ADT.Body;

public sealed partial class OrganFunctionsSystem
{
    [Dependency] private MovementSpeedModifierSystem _speed = default!;

    private void OnClusterChanged(EntityUid body, ProtoId<OrganCategoryPrototype> category)
    {
        if (!TerminatingOrDeleted(body) && TryComp<ADTHeartClusterComponent>(body, out var cluster) && cluster.Category == category)
            RefreshCluster((body, cluster));
    }

    private void UpdateHeartClusters(TimeSpan now)
    {
        var query = EntityQueryEnumerator<ADTHeartClusterComponent>();
        while (query.MoveNext(out var uid, out var cluster))
        {
            if (now < cluster.NextUpdate)
                continue;

            cluster.NextUpdate = now + cluster.UpdateInterval;

            var ent = new Entity<ADTHeartClusterComponent>(uid, cluster);
            RefreshCluster(ent);

            if (cluster.Working is not { } working
                || !cluster.Loads.TryGetValue(working, out var load)
                || _mobState.IsDead(uid)
                || HasComp<CursedHeartComponent>(uid))
                continue;

            StrainCluster(ent, load);
        }
    }

    private void RefreshCluster(Entity<ADTHeartClusterComponent> ent)
    {
        var hearts = GetWorkingHearts(ent);
        UpdateHeartMetabolizers(ent, hearts);

        if (ent.Comp.Working == hearts.Count)
            return;

        ent.Comp.Working = hearts.Count;
        ent.Comp.Loads.TryGetValue(hearts.Count, out var load);

        var modifier = load?.SpeedModifier ?? 1f;
        if (MathHelper.CloseTo(ent.Comp.SpeedModifier, modifier))
            return;

        ent.Comp.SpeedModifier = modifier;
        Dirty(ent);
        _speed.RefreshMovementSpeedModifiers(ent.Owner);
    }

    private List<Entity<OrganHealthComponent>> GetWorkingHearts(Entity<ADTHeartClusterComponent> ent)
    {
        var hearts = new List<Entity<OrganHealthComponent>>();
        foreach (var organ in _body.EnumerateOrgans<OrganHealthComponent>(ent.Owner))
        {
            if (organ.Comp1.Category == ent.Comp.Category && organ.Comp2.Stage != OrganStage.Failing)
                hearts.Add((organ.Owner, organ.Comp2));
        }

        return hearts;
    }

    private void UpdateHeartMetabolizers(Entity<ADTHeartClusterComponent> ent, List<Entity<OrganHealthComponent>> working)
    {
        EntityUid? active = null;
        foreach (var heart in working)
        {
            if (!HasComp<MetabolizerComponent>(heart))
                continue;

            active ??= heart.Owner;
            if (HasComp<ADTIdleMetabolizerComponent>(heart))
                continue;

            active = heart.Owner;
            break;
        }

        foreach (var organ in _body.EnumerateOrgans<MetabolizerComponent>(ent.Owner))
        {
            if (organ.Comp1.Category != ent.Comp.Category)
                continue;

            active ??= organ.Owner;
            if (organ.Owner == active)
                RemComp<ADTIdleMetabolizerComponent>(organ.Owner);
            else
                EnsureComp<ADTIdleMetabolizerComponent>(organ.Owner);
        }
    }

    private void StrainCluster(Entity<ADTHeartClusterComponent> ent, ADTHeartLoad load)
    {
        foreach (var heart in GetWorkingHearts(ent))
        {
            var damage = heart.Comp.Damage;
            var limit = heart.Comp.MaxDamage * load.WearLimit;
            if (heart.Comp.Kind != OrganKind.Organic || damage >= limit)
                continue;

            _organHealth.ChangeDamage((heart.Owner, heart.Comp), Math.Min(load.Wear, limit - damage));
        }

        if (load.Damage is { } bodyDamage)
            _damageable.TryChangeDamage(ent.Owner, bodyDamage, ignoreResistances: true, interruptsDoAfters: false);

        if (!_random.Prob(load.SymptomChance))
            return;

        _jittering.DoJitter(ent, load.JitterTime, true);

        if (load.Popup is { } popup && !_mobState.IsIncapacitated(ent))
            _popup.PopupEntity(Loc.GetString(popup), ent, ent, PopupType.SmallCaution);
    }
}
