using System.Numerics;
using Content.Server.ADT.Heretic.Systems;
using Content.Shared.ADT.Heretic.Common;
using Content.Shared.ADT.Heretic.Components;
using Content.Shared.ADT.Heretic.Systems;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Examine;
using Content.Shared.Heretic;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Stunnable;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.Heretic.Abilities;

public sealed partial class HereticAbilitySystem
{
    [Dependency] private readonly SandSystem _sand = default!;
    [Dependency] private readonly SharedSandSystem _sandShared = default!;
    [Dependency] private readonly ExamineSystemShared _sandExamine = default!;
    [Dependency] private readonly IGameTiming _sandTiming = default!;

    private static readonly TimeSpan DroughtDuration = TimeSpan.FromSeconds(8);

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
        if (!TryUseAbility(args))
            return;

        var ent = args.Performer;
        if (!_sandShared.IsSandHeretic(ent, out _, out var sand) || !_sandShared.SpendSand((ent, sand), args.Cost))
            return;

        var coords = Transform(ent).Coordinates;
        var blunt = args.Damage.DamageDict.TryGetValue("Blunt", out var b) ? b.Float() : 20f;

        foreach (var pookie in GetNearbyPeople(ent, args.Radius, "Sand"))
        {
            _sandShared.Hit(ent, pookie.Owner, blunt, args.StaminaDamage, true);
        }

        foreach (var offset in new[] { new Vector2i(1, 0), new Vector2i(-1, 0), new Vector2i(0, 1), new Vector2i(0, -1) })
        {
            _sand.SpawnHourglass(coords.Offset(offset), ent, 32f, args.Hourglass);
        }

        Spawn(args.CastEffect, coords);
        _aud.PlayPvs(args.Sound, ent);
    }

    private void OnSandStasis(HereticSandStasisEvent args)
    {
        if (!TryUseAbility(args))
            return;

        var ent = args.Performer;
        var target = args.Target;

        if (TryComp<SandStasisImmunityComponent>(target, out var immunity) && immunity.Expires > _sandTiming.CurTime)
        {
            var seconds = (int) Math.Ceiling((immunity.Expires - _sandTiming.CurTime).TotalSeconds);
            Popup.PopupEntity(Loc.GetString("sand-stasis-immune", ("seconds", seconds)), ent, ent);
            return;
        }

        if (!_sandShared.IsSandHeretic(ent, out _, out var sand) ||
            !_sandExamine.InRangeUnOccluded(ent, target, args.Range) ||
            _mobstate.IsDead(target) ||
            !_statusNew.HasStatusEffect(target, SharedSandSystem.DroughtStatus) ||
            !IsDownedOrExhausted(target) ||
            !_sandShared.CanAffect(ent, target))
            return;

        var targetCoords = _transform.GetMapCoordinates(target);

        if (!_sandShared.SpendSand((ent, sand), args.Cost))
            return;

        _aud.PlayPvs(args.Sound, ent);

        Timer.Spawn(args.Telegraph, () =>
        {
            if (!Exists(ent) || TerminatingOrDeleted(ent) ||
                !Exists(target) || TerminatingOrDeleted(target) ||
                !_sandShared.CanUse(ent) ||
                !_sandExamine.InRangeUnOccluded(ent, target, args.Range) ||
                _mobstate.IsDead(target) ||
                !_statusNew.HasStatusEffect(target, SharedSandSystem.DroughtStatus) ||
                !IsDownedOrExhausted(target) ||
                !_sandShared.CanAffect(ent, target) ||
                TryComp<SandStasisImmunityComponent>(target, out var immunity) && immunity.Expires > _sandTiming.CurTime)
                return;

            var currentCoords = _transform.GetMapCoordinates(target);
            var targetTile = new Vector2i((int) MathF.Floor(targetCoords.Position.X), (int) MathF.Floor(targetCoords.Position.Y));
            var currentTile = new Vector2i((int) MathF.Floor(currentCoords.Position.X), (int) MathF.Floor(currentCoords.Position.Y));
            if (currentCoords.MapId != targetCoords.MapId || currentTile != targetTile)
                return;

            if (!_statusNew.TryAddStatusEffectDuration(target, args.Status, args.Duration))
                return;

            var stasis = EnsureComp<SandStasisComponent>(target);
            stasis.Heretic = ent;
            Dirty(target, stasis);
            Spawn(args.SealEffect, Transform(target).Coordinates);
        });
    }

    private bool IsDownedOrExhausted(EntityUid target)
    {
        if (_mobstate.IsIncapacitated(target))
            return true;

        if (TryComp(target, out StaminaComponent? stamina) && stamina.StaminaDamage >= stamina.CritThreshold)
            return true;

        return TryComp(target, out StunnedComponent? stunned);
    }

    private void OnSandStep(HereticSandStepEvent args)
    {
        if (!TryUseAbility(args))
            return;

        var ent = args.Performer;
        if (!_sandShared.IsSandHeretic(ent, out _, out var sand) ||
            !_sandExamine.InRangeUnOccluded(ent, args.Target, args.Range))
            return;

        var ev = new TeleportAttemptEvent();
        RaiseLocalEvent(ent, ref ev);
        if (ev.Cancelled)
            return;

        if (!_sandShared.SpendSand((ent, sand), args.Cost))
            return;

        var origin = Transform(ent).Coordinates;
        _sand.SpawnHourglass(origin, ent, 32f, args.Hourglass);

        _transform.SetCoordinates(ent, args.Target);
        Spawn(args.CastEffect, args.Target);
        _aud.PlayPvs(args.Sound, ent);
    }

    private void OnSandBurial(HereticSandBurialEvent args)
    {
        if (!TryUseAbility(args))
            return;

        var ent = args.Performer;
        if (!_sandShared.IsSandHeretic(ent, out _, out var sand) || !_sandShared.SpendSand((ent, sand), args.Cost))
            return;

        DoBurial(ent, args.Target, args.Radius, args.Damage, args.StaminaDamage, 32f, args.Hourglass, args.DroughtStatus);
        Spawn(args.CastEffect, args.Target);
        _aud.PlayPvs(args.Sound, ent);
    }

    private void OnSandFinal(HereticSandFinalEvent args)
    {
        if (!TryUseAbility(args))
            return;

        var ent = args.Performer;
        if (!_sandShared.IsSandHeretic(ent, out _, out _))
            return;

        DoBurial(ent, args.Target, args.Radius, args.Damage, args.StaminaDamage, args.HourglassDamage, args.Hourglass, args.DroughtStatus);
        Spawn(args.SunEffect, args.Target);
        _aud.PlayPvs(args.Sound, ent);
    }

    private void DoBurial(EntityUid ent,
        EntityCoordinates center,
        float radius,
        DamageSpecifier damage,
        float stamina,
        float hourglassDamage,
        EntProtoId hourglass,
        EntProtoId drought)
    {
        var blunt = damage.DamageDict.TryGetValue("Blunt", out var b) ? b.Float() : 28f;

        foreach (var pookie in GetNearbyPeople(ent, radius, "Sand", center))
        {
            _dmg.TryChangeDamage(pookie.Owner, damage, true, origin: ent);
            _stun.TryKnockdown(pookie.Owner, TimeSpan.FromSeconds(1.5), true);
            _statusNew.TryAddStatusEffectDuration(pookie.Owner, drought, DroughtDuration);
        }

        for (var y = -2; y <= 2; y++)
        {
            for (var x = -2; x <= 2; x++)
            {
                if ((x + y) % 2 != 0)
                    continue;

                var tile = center.Offset(new Vector2i(x, y));
                var glass = _sand.SpawnHourglass(tile, ent, hourglassDamage, hourglass);
                if (!TryComp(glass, out SandHourglassComponent? comp))
                    continue;

                foreach (var mob in Lookup.GetEntitiesInRange<MobStateComponent>(tile, 1f, LookupFlags.Dynamic))
                {
                    if (mob.Owner == ent || !_sandShared.CanAffect(ent, mob.Owner))
                        continue;

                    _sand.RecordTarget((glass, comp), mob.Owner);
                    break;
                }
            }
        }
    }

    private void OnSandSustain(HereticSandSustainEvent args)
    {
        if (!TryComp(args.Heretic, out SandComponent? sand))
            return;

        sand.SustainLevel = args.Negative
            ? Math.Max(0, sand.SustainLevel - 1)
            : Math.Min(3, sand.SustainLevel + 1);
        _sandShared.UpdateCapacity((args.Heretic, sand));
    }

    private void OnAscensionSand(HereticAscensionSandEvent args)
    {
        if (!TryComp(args.Heretic, out SandComponent? sand))
            return;

        sand.AscensionActive = !args.Negative;
        _sandShared.UpdateCapacity((args.Heretic, sand));
    }
}