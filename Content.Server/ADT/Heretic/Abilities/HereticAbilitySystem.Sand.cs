using Content.Server.ADT.Heretic.Systems;
using Content.Shared.ADT.Heretic.Common;
using Content.Shared.ADT.Heretic.Components;
using Content.Shared.ADT.Heretic.Systems;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Heretic;
using Content.Shared.Mobs.Components;
using Content.Shared.Stunnable;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server.Heretic.Abilities;

public sealed partial class HereticAbilitySystem
{
    [Dependency] private readonly SandSystem _sand = default!;

    private static readonly Vector2i[] ScatterOffsets =
    {
        new(1, 0),
        new(-1, 0),
        new(0, 1),
        new(0, -1),
    };

    protected override void SubscribeSand()
    {
        base.SubscribeSand();

        SubscribeLocalEvent<HereticSandReleaseEvent>(OnSandRelease);
        SubscribeLocalEvent<HereticSandStasisEvent>(OnSandStasis);
        SubscribeLocalEvent<HereticSandStepEvent>(OnSandStep);
        SubscribeLocalEvent<HereticSandBurialEvent>(OnSandBurial);
        SubscribeLocalEvent<HereticSandFinalEvent>(OnSandFinal);
        SubscribeLocalEvent<HereticSandSustainEvent>(OnSandSustain);
        SubscribeLocalEvent<HereticAscensionSandEvent>(OnAscensionSand);
    }

    private void OnSandRelease(HereticSandReleaseEvent args)
    {
        var ent = args.Performer;
        if (!_sand.IsSandHeretic(ent, out _, out var sand) || sand.Sand < args.Cost || !TryUseAbility(args))
            return;

        _sand.SpendSand((ent, sand), args.Cost);

        foreach (var target in GetNearbyPeople(ent, args.Radius, SharedSandSystem.SandPath))
        {
            _sand.Hit(ent, target, args.Damage, args.StaminaDamage, true);
        }

        var coords = Transform(ent).Coordinates;
        foreach (var offset in ScatterOffsets)
        {
            _sand.SpawnHourglass(ent, coords.Offset(offset), args.Hourglass);
        }

        Spawn(args.CastEffect, coords);
        _aud.PlayPvs(args.Sound, ent);
    }

    private void OnSandStasis(HereticSandStasisEvent args)
    {
        var ent = args.Performer;
        var target = args.Target;

        if (!_sand.IsSandHeretic(ent, out _, out var sand) || sand.Sand < args.Cost)
            return;

        if (_sand.TryGetStasisImmunity(target, args.ImmunityStatus, out var remaining))
        {
            Popup.PopupEntity(Loc.GetString("sand-stasis-immune", ("seconds", (int) Math.Ceiling(remaining.TotalSeconds))), ent, ent);
            return;
        }

        if (!_sand.LineClear(ent, target, args.Range) ||
            _mobstate.IsDead(target) ||
            !_statusNew.HasStatusEffect(target, sand.DroughtStatus) ||
            !IsDownedOrExhausted(target) ||
            !_sand.CanAffect(target) ||
            !TryUseAbility(args))
            return;

        _sand.SpendSand((ent, sand), args.Cost);
        _sand.QueueStasis(ent, target, args.Range, args.Telegraph, args.Duration, args.Status, args.SealEffect);
        _aud.PlayPvs(args.Sound, ent);
    }

    private bool IsDownedOrExhausted(EntityUid target)
    {
        if (_mobstate.IsIncapacitated(target) || HasComp<StunnedComponent>(target))
            return true;

        return TryComp(target, out StaminaComponent? stamina) && stamina.StaminaDamage >= stamina.CritThreshold;
    }

    private void OnSandStep(HereticSandStepEvent args)
    {
        var ent = args.Performer;
        if (!_sand.IsSandHeretic(ent, out _, out var sand) || sand.Sand < args.Cost)
            return;

        if (!_sand.LineClear(ent, args.Target, args.Range))
            return;

        var origin = Transform(ent).Coordinates;
        if (!_sand.TeleportTo(ent, args.Target) || !TryUseAbility(args))
            return;

        _sand.SpendSand((ent, sand), args.Cost);
        _sand.SpawnHourglass(ent, origin, args.Hourglass);
        Spawn(args.CastEffect, args.Target);
        _aud.PlayPvs(args.Sound, ent);
    }

    private void OnSandBurial(HereticSandBurialEvent args)
    {
        var ent = args.Performer;
        if (!_sand.IsSandHeretic(ent, out _, out var sand) || sand.Sand < args.Cost || !TryUseAbility(args))
            return;

        _sand.SpendSand((ent, sand), args.Cost);
        DoBurial(ent, args.Target, args.Radius, args.Damage, args.KnockdownTime, args.Hourglass, args.DroughtStatus, args.DroughtTime);
        Spawn(args.CastEffect, args.Target);
        _aud.PlayPvs(args.Sound, ent);
    }

    private void OnSandFinal(HereticSandFinalEvent args)
    {
        var ent = args.Performer;
        if (!_sand.IsSandHeretic(ent, out _, out _) || !TryUseAbility(args))
            return;

        DoBurial(ent, args.Target, args.Radius, args.Damage, args.KnockdownTime, args.Hourglass, args.DroughtStatus, args.DroughtTime);
        Spawn(args.SunEffect, args.Target);
        _aud.PlayPvs(args.Sound, ent);
    }

    private void DoBurial(EntityUid ent,
        EntityCoordinates center,
        float radius,
        DamageSpecifier damage,
        TimeSpan knockdown,
        EntProtoId hourglass,
        EntProtoId drought,
        TimeSpan droughtTime)
    {
        foreach (var target in GetNearbyPeople(ent, radius, SharedSandSystem.SandPath, center))
        {
            _dmg.TryChangeDamage(target.Owner, damage, true, origin: ent);
            _stun.TryKnockdown(target.Owner, knockdown, true);
            _statusNew.TryAddStatusEffectDuration(target.Owner, drought, droughtTime);
        }

        var mobs = new HashSet<Entity<MobStateComponent>>();
        for (var y = -2; y <= 2; y++)
        {
            for (var x = -2; x <= 2; x++)
            {
                if ((x + y) % 2 != 0)
                    continue;

                var tile = center.Offset(new Vector2i(x, y));
                if (_sand.SpawnHourglass(ent, tile, hourglass) is not { } glass)
                    continue;

                mobs.Clear();
                Lookup.GetEntitiesInRange(tile, 1f, mobs, LookupFlags.Dynamic);
                foreach (var mob in mobs)
                {
                    if (mob.Owner == ent || !_sand.CanAffect(mob))
                        continue;

                    _sand.RecordTarget(glass, mob);
                    break;
                }
            }
        }
    }

    private void OnSandSustain(HereticSandSustainEvent args)
    {
        if (TryComp(args.Heretic, out SandComponent? sand))
            _sand.SetSustainLevel((args.Heretic, sand), sand.SustainLevel + (args.Negative ? -1 : 1));
    }

    private void OnAscensionSand(HereticAscensionSandEvent args)
    {
        if (TryComp(args.Heretic, out SandComponent? sand))
            _sand.SetAscended((args.Heretic, sand), !args.Negative);
    }
}
