using System.Numerics;
using Content.Server.ADT.Heretic.Systems.Moon;
using Content.Shared.ADT.Deafness;
using Content.Shared.ADT.Heretic.Components.Moon;
using Content.Shared.ADT.Heretic.Moon;
using Content.Shared.Body;
using Content.Shared.Coordinates.Helpers;
using Content.Shared.Heretic;
using Content.Shared.Humanoid;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Robust.Shared.Map;

namespace Content.Server.Heretic.Abilities;

public sealed partial class HereticAbilitySystem
{
    [Dependency] private readonly HereticMoonSystem _moon = default!;
    [Dependency] private readonly SharedVisualBodySystem _visualBody = default!;
    [Dependency] private readonly MetaDataSystem _meta = default!;

    protected override void SubscribeMoon()
    {
        base.SubscribeMoon();

        SubscribeLocalEvent<EventHereticMindGate>(OnMindGate);
        SubscribeLocalEvent<EventHereticLunarParade>(OnLunarParade);
        SubscribeLocalEvent<EventHereticRingleadersRise>(OnRingleader);
        SubscribeLocalEvent<EventHereticMoonlightEcho>(OnMoonlightEcho);
        SubscribeLocalEvent<EventHereticTouchOfMadness>(OnTouchOfMadness);
        SubscribeLocalEvent<HereticAscensionMoonEvent>(OnAscensionMoon);
    }

    private void OnMindGate(EventHereticMindGate args)
    {
        var performer = args.Performer;
        var target = args.Target;
        if (target == performer || !HasComp<MobStateComponent>(target) || _moon.IsHereticOrLunatic(target))
            return;

        if (!TryUseAbility(args))
            return;

        _dmg.TryChangeDamage(performer, args.SelfDamage, origin: performer);

        var sanity = EnsureComp<HereticSanityComponent>(target);
        var duration = TimeSpan.FromSeconds(args.MinDuration + (sanity.Max - sanity.Current) / sanity.Max * args.MaxExtraDuration);

        _aud.PlayPvs(args.Sound, target);
        foreach (var status in args.Statuses)
        {
            _moon.TryAddMoonStatus(target, status, duration);
        }

        var deaf = EnsureComp<ADTDeafenedComponent>(target);
        deaf.Severity = Math.Max(deaf.Severity, (float) duration.TotalSeconds * args.DeafnessPerSecond);
        Dirty(target, deaf);

        _dmg.TryChangeDamage(target, args.TargetDamage, true, false, origin: performer);
        _moon.AdjustSanity(target, -args.SanityDamage);
        _moon.CauseHallucinations(target, args.Hallucinations, 15f, true);

        if (sanity.Current < args.KnockdownSanity)
            _stun.TryKnockdown(target, args.KnockdownTime, true);

        if (TryComp(performer, out MoonPassiveComponent? passive) && passive.AmuletEquipped)
            _moon.ChannelAmulet(performer, target);
    }

    private void OnLunarParade(EventHereticLunarParade args)
    {
        var performer = args.Performer;
        var from = _transform.GetMapCoordinates(performer);
        var to = _transform.ToMapCoordinates(args.Target);
        if (to.MapId != from.MapId || !TryUseAbility(args))
            return;

        var dir = to.Position - from.Position;
        dir = dir.LengthSquared() < 0.01f ? Vector2.UnitX : Vector2.Normalize(dir);

        var projectile = Spawn(args.Projectile, new MapCoordinates(from.Position + dir * 0.6f, from.MapId));
        _aud.PlayPvs(args.Sound, performer);
        _gun.ShootProjectile(projectile, dir, Vector2.Zero, performer, performer, args.ProjectileSpeed);
    }

    private void OnRingleader(EventHereticRingleadersRise args)
    {
        if (!TryUseAbility(args))
            return;

        var performer = args.Performer;
        _aud.PlayPvs(args.Sound, performer);

        var description = MetaData(performer).EntityDescription;
        foreach (var victim in Lookup.GetEntitiesInRange<MobStateComponent>(Transform(performer).Coordinates, args.Radius))
        {
            if (victim.Owner == performer || _mobstate.IsDead(victim) || _moon.IsHereticOrLunatic(victim))
                continue;

            var illusion = Spawn(args.Illusion, _transform.GetMapCoordinates(victim));
            EnsureComp<MoonIllusionComponent>(illusion).Caster = performer;
            _meta.SetEntityName(illusion, Name(performer));
            _meta.SetEntityDescription(illusion, description);

            if (HasComp<BodyComponent>(performer) && HasComp<BodyComponent>(illusion))
                _visualBody.CopyAppearanceFrom(performer, illusion);
        }
    }

    private void OnMoonlightEcho(EventHereticMoonlightEcho args)
    {
        if (!TryUseAbility(args))
            return;

        var performer = args.Performer;
        var target = FindEchoTarget(performer);
        if (target == null)
        {
            Popup.PopupEntity(Loc.GetString("heretic-moon-echo-lost"), performer, performer);
            return;
        }

        var ours = _transform.GetMapCoordinates(performer);
        var theirs = _transform.GetMapCoordinates(target.Value);
        if (ours.MapId != theirs.MapId)
        {
            Popup.PopupEntity(Loc.GetString("heretic-moon-echo-far"), performer, performer);
            return;
        }

        var delta = theirs.Position - ours.Position;
        var length = delta.Length();
        var dist = length < args.NearDistance
            ? "heretic-moon-echo-near"
            : length < args.MidDistance
                ? "heretic-moon-echo-mid"
                : "heretic-moon-echo-far";

        var dir = delta.ToWorldAngle().GetDir() switch
        {
            Direction.North => "heretic-moon-echo-dir-n",
            Direction.NorthEast => "heretic-moon-echo-dir-ne",
            Direction.East => "heretic-moon-echo-dir-e",
            Direction.SouthEast => "heretic-moon-echo-dir-se",
            Direction.South => "heretic-moon-echo-dir-s",
            Direction.SouthWest => "heretic-moon-echo-dir-sw",
            Direction.West => "heretic-moon-echo-dir-w",
            _ => "heretic-moon-echo-dir-nw",
        };

        Popup.PopupEntity(Loc.GetString("heretic-moon-echo-full", ("dir", Loc.GetString(dir)), ("dist", Loc.GetString(dist))), performer, performer);
    }

    private EntityUid? FindEchoTarget(EntityUid performer)
    {
        if (TryComp<MoonLunaticComponent>(performer, out var lunatic))
            return lunatic.Master is { } master && !TerminatingOrDeleted(master) ? master : null;

        if (!Heretic.TryGetHereticComponent(performer, out _, out _))
            return null;

        var ours = _transform.GetMapCoordinates(performer);
        EntityUid? best = null;
        var bestDist = float.MaxValue;

        var query = EntityQueryEnumerator<MoonLunaticComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var comp, out var xform))
        {
            if (comp.Master != performer || xform.MapID != ours.MapId)
                continue;

            var dist = (_transform.GetWorldPosition(xform) - ours.Position).Length();
            if (dist >= bestDist)
                continue;

            bestDist = dist;
            best = uid;
        }

        return best;
    }

    private void OnTouchOfMadness(EventHereticTouchOfMadness args)
    {
        var performer = args.Performer;
        var target = args.Target;
        if (target == performer || !HasComp<MobStateComponent>(target) || _moon.IsHereticOrLunatic(target))
            return;

        if (!TryUseAbility(args))
            return;

        _moon.AdjustSanity(target, -args.SanityDamage);
        _stun.TryKnockdown(target, args.KnockdownTime, true);
        _moon.CauseHallucinations(target, 1, 15f, false);

        var coords = Transform(target).Coordinates;
        for (var i = 0; i < args.FogCount; i++)
        {
            Spawn(args.Fog, coords.Offset(_random.NextVector2(-args.FogRadius, args.FogRadius)).SnapToGrid(EntityManager));
        }
    }

    private void OnAscensionMoon(HereticAscensionMoonEvent args)
    {
        if (args.Negative)
            return;

        var heretic = args.Heretic;
        var aura = EnsureComp<MoonAscensionAuraComponent>(heretic);
        _transform.SetParent(Spawn(aura.AuraEffect, Transform(heretic).Coordinates), heretic);

        var candidates = new List<EntityUid>();
        var query = EntityQueryEnumerator<MobStateComponent, HumanoidProfileComponent>();
        while (query.MoveNext(out var uid, out var state, out _))
        {
            if (uid != heretic && state.CurrentState == MobState.Alive && !_moon.IsHereticOrLunatic(uid))
                candidates.Add(uid);
        }

        _random.Shuffle(candidates);
        var count = Math.Max(1, candidates.Count / args.ConvertDivisor);
        for (var i = 0; i < count && i < candidates.Count; i++)
        {
            _moon.ConvertToLunatic(candidates[i], heretic);
        }
    }
}
