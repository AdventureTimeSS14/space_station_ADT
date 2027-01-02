using System.Diagnostics.CodeAnalysis;
using Content.Server.ADT.Segmented;
using Content.Shared.ADT.Segmented.Components;
using Content.Shared.ADT.SpaceWhale;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;

namespace Content.Server.ADT.SpaceWhale;

public sealed partial class ADTSpaceWhaleSystem
{
    [Dependency] private ADTSegmentedSystem _segmented = default!;

    private void InitializeHarpoon()
    {
        SubscribeLocalEvent<ADTSpaceWhaleComponent, DamageModifyEvent>(OnDamageModify);
        SubscribeLocalEvent<ADTSpaceWhaleWoundComponent, ComponentShutdown>(OnWoundShutdown);
    }

    private void OnDamageModify(Entity<ADTSpaceWhaleComponent> ent, ref DamageModifyEvent args)
    {
        if (!args.Damage.AnyPositive())
            return;

        var part = _segmented.ForwardingSegment ?? ent.Owner;
        args.Damage *= HasComp<ADTSpaceWhaleWoundComponent>(part) ? ent.Comp.ExposedFactor : ent.Comp.ArmorFactor;
    }

    private void OnWoundShutdown(Entity<ADTSpaceWhaleWoundComponent> ent, ref ComponentShutdown args)
    {
        if (!TerminatingOrDeleted(ent))
            _appearance.SetData(ent, ADTSpaceWhaleVisuals.Wounded, false);
    }

    private void UpdateWounds()
    {
        var query = EntityQueryEnumerator<ADTSpaceWhaleWoundComponent>();
        while (query.MoveNext(out var uid, out var wound))
        {
            if (_timing.CurTime >= wound.Until)
                RemCompDeferred<ADTSpaceWhaleWoundComponent>(uid);
        }
    }

    private void OpenWound(Entity<ADTSpaceWhaleComponent> ent, EntityUid part)
    {
        var until = _timing.CurTime + ent.Comp.ExposeTime;

        EnsureComp<ADTSpaceWhaleWoundComponent>(part).Until = until;
        _appearance.SetData(part, ADTSpaceWhaleVisuals.Wounded, true);
        _bossBar.Mark(ent, GetBodyPosition(ent, part), until);
    }

    private void CloseWounds(EntityUid whale)
    {
        RemComp<ADTSpaceWhaleWoundComponent>(whale);

        if (!TryComp<ADTSegmentedComponent>(whale, out var segmented))
            return;

        foreach (var spawned in segmented.Spawned)
        {
            if (spawned is { } segment)
                RemComp<ADTSpaceWhaleWoundComponent>(segment);
        }
    }

    private float GetBodyPosition(EntityUid whale, EntityUid part)
    {
        if (!TryComp<ADTSegmentComponent>(part, out var segment)
            || !TryComp<ADTSegmentedComponent>(whale, out var segmented)
            || segmented.Segments.Count == 0)
        {
            return 0f;
        }

        return (segment.Index + 1f) / segmented.Segments.Count;
    }

    public bool TryGetWhale(EntityUid part, [NotNullWhen(true)] out Entity<ADTSpaceWhaleComponent>? whale)
    {
        whale = null;

        var root = TryComp<ADTSegmentComponent>(part, out var segment) ? segment.Root : part;

        if (root is not { } uid || !TryComp<ADTSpaceWhaleComponent>(uid, out var comp))
            return false;

        whale = (uid, comp);
        return true;
    }

    public void HitByHarpoon(Entity<ADTSpaceWhaleComponent> ent, EntityUid part, DamageSpecifier damage, EntityUid? shooter)
    {
        if (ent.Comp.Leaving || _mobState.IsDead(ent))
            return;

        var whale = ent.Comp;

        if (whale.Attack == ADTSpaceWhaleAttack.Spit
            || whale.Attack == ADTSpaceWhaleAttack.Bite && !whale.Passing
            || whale.Attack == ADTSpaceWhaleAttack.Ram && !whale.Executing)
            FinishAttack(ent);

        StartFight(ent.AsNullable(), shooter);
        OpenWound(ent, part);
        whale.SlowedUntil = _timing.CurTime + whale.SlowTime;

        _audio.PlayPvs(whale.HurtSound, ent);
        _segmented.DamageRoot(part, ent, damage, shooter, true);
    }
}
