using Content.Shared.ADT.Heretic;
using Content.Shared.ADT.Heretic.Common;
using Content.Shared.ADT.Heretic.Components;
using Content.Shared.ADT.Heretic.Systems;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Heretic;
using Content.Shared.Heretic.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.StatusEffect;
using Content.Shared.Stunnable;
using Content.Shared.Verbs;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server.ADT.Heretic.Systems;

public sealed partial class HereticVoidBlinkSystem : EntitySystem
{
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly DamageableSystem _damage = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly SharedHereticSystem _heretic = default!;
    [Dependency] private readonly SharedHandsSystem _hands = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedStunSystem _stun = default!;
    [Dependency] private readonly SharedTransformSystem _xform = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly EntityLookupSystem _lookup = default!;
    [Dependency] private readonly IGameTiming _timing = default!;

    private const string VoidPath = "Void";
    private static readonly ProtoId<DamageTypePrototype> ColdDamageType = "Cold";
    private static readonly SoundSpecifier BlinkSound = new SoundPathSpecifier("/Audio/ADT/Heretic/voidblink.ogg");

    private const float BlinkDamage = 15f;
    private const float BlinkRadius = 1.5f;
    private const float MaxRequestRange = 25f;
    private const float KnockdownTime = 2f;
    private static readonly TimeSpan BlinkCooldown = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan ConduitBlinkCooldown = TimeSpan.FromSeconds(30);

    private readonly Dictionary<EntityUid, Dictionary<EntityUid, TimeSpan>> _blinkCooldowns = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HereticCombatMarkComponent, GetVerbsEvent<AlternativeVerb>>(OnAltVerbs);
        SubscribeLocalEvent<VoidConduitComponent, GetVerbsEvent<AlternativeVerb>>(OnConduitAltVerbs);
        SubscribeNetworkEvent<HereticVoidBlinkRequestEvent>(OnBlinkRequest);
    }

    private void OnBlinkRequest(HereticVoidBlinkRequestEvent msg, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is not { } user)
            return;

        if (!CanBlink(user))
            return;

        var target = GetEntity(msg.Target);
        var coords = GetCoordinates(msg.Coordinates);

        if (!IsInRequestRange(user, coords))
            return;

        if (TerminatingOrDeleted(target) || !IsInRequestRange(user, Transform(target).Coordinates))
            target = EntityUid.Invalid;

        BlinkToBestTarget(user, target, coords);
    }

    private bool IsInRequestRange(EntityUid user, EntityCoordinates coords)
    {
        return coords.IsValid(EntityManager) && _xform.InRange(Transform(user).Coordinates, coords, MaxRequestRange);
    }

    private void OnAltVerbs(Entity<HereticCombatMarkComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess)
            return;

        if (ent.Comp.Path != VoidPath)
            return;

        var user = args.User;
        var target = args.Target;

        if (!CanBlink(user))
            return;

        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("heretic-void-blink-verb"),
            Priority = 2,
            Act = () => BlinkTarget(user, target),
        });
    }

    private void OnConduitAltVerbs(Entity<VoidConduitComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess)
            return;

        if (ent.Comp.Owner != args.User)
            return;

        var user = args.User;
        var target = args.Target;

        if (!CanBlink(user))
            return;

        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("heretic-void-blink-verb"),
            Priority = 2,
            Act = () => BlinkTarget(user, target),
        });
    }

    public bool CanBlink(EntityUid user)
    {
        if (TerminatingOrDeleted(user))
            return false;

        if (!_heretic.TryGetHereticComponent(user, out var heretic, out _))
            return false;

        if (heretic.CurrentPath != VoidPath)
            return false;

        if (!TryComp<HandsComponent>(user, out var hands))
            return false;

        if (_hands.TryGetHeldItem((user, hands), hands.ActiveHandId, out var held))
        {
            if (!HasComp<HereticBladeComponent>(held.Value))
                return false;
        }

        return true;
    }

    public void Blink(EntityUid user, EntityUid target)
    {
        BlinkTarget(user, target);
    }

    public void BlinkToBestTarget(EntityUid user, EntityUid target, EntityCoordinates coords)
    {
        if (IsValidBlinkTarget(user, target) && !IsOnCooldown(user, target))
        {
            BlinkTarget(user, target);
            return;
        }

        var userMapCoords = _xform.ToMapCoordinates(Transform(user).Coordinates);
        var searchMapCoords = coords.IsValid(EntityManager)
            ? _xform.ToMapCoordinates(coords)
            : userMapCoords;

        if (searchMapCoords.MapId != userMapCoords.MapId)
        {
            _popup.PopupEntity(Loc.GetString("heretic-void-blink-none"), user, user);
            return;
        }

        EntityUid? best = null;
        var bestDist = float.MaxValue;

        foreach (var entity in _lookup.GetEntitiesInRange(searchMapCoords, 3.0f))
        {
            if (!IsValidBlinkTarget(user, entity) || IsOnCooldown(user, entity))
                continue;

            var dist = (_xform.ToMapCoordinates(Transform(entity).Coordinates).Position - searchMapCoords.Position).LengthSquared();
            if (dist < bestDist)
            {
                bestDist = dist;
                best = entity;
            }
        }

        if (best == null)
        {
            bestDist = float.MaxValue;
            foreach (var entity in _lookup.GetEntitiesInRange(searchMapCoords, 16.0f))
            {
                if (!IsValidBlinkTarget(user, entity) || IsOnCooldown(user, entity))
                    continue;

                var dist = (_xform.ToMapCoordinates(Transform(entity).Coordinates).Position - searchMapCoords.Position).LengthSquared();
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = entity;
                }
            }
        }

        if (best != null)
        {
            BlinkTarget(user, best.Value);
        }
        else
        {
            _popup.PopupEntity(Loc.GetString("heretic-void-blink-none"), user, user);
        }
    }

    public void BlinkTarget(EntityUid user, EntityUid target)
    {
        if (!IsValidBlinkTarget(user, target))
        {
            _popup.PopupEntity(Loc.GetString("heretic-void-blink-none"), user, user);
            return;
        }

        if (IsOnCooldown(user, target))
        {
            _popup.PopupEntity(Loc.GetString("heretic-void-blink-cooldown"), user, user);
            return;
        }

        var dest = Transform(target).Coordinates;

        _audio.PlayPvs(BlinkSound, user);
        _xform.SetCoordinates(user, dest);
        _audio.PlayPvs(BlinkSound, user);

        if (!_blinkCooldowns.TryGetValue(user, out var targets))
            _blinkCooldowns[user] = targets = new Dictionary<EntityUid, TimeSpan>();

        targets[target] = _timing.CurTime + (HasComp<VoidConduitComponent>(target) ? ConduitBlinkCooldown : BlinkCooldown);

        var spec = new DamageSpecifier();
        spec.DamageDict.Add(_proto.Index<DamageTypePrototype>(ColdDamageType), BlinkDamage);

        foreach (var mob in _lookup.GetEntitiesInRange<MobStateComponent>(dest, BlinkRadius))
        {
            if (mob.Owner == user)
                continue;

            if (_heretic.TryGetHereticComponent(mob.Owner, out var heretic, out _) && heretic.CurrentPath == VoidPath)
                continue;

            if (HasComp<GhoulComponent>(mob.Owner) || !HasComp<StatusEffectsComponent>(mob.Owner))
                continue;

            var touch = new BeforeCastTouchSpellEvent(mob.Owner, false);
            RaiseLocalEvent(mob.Owner, touch, true);
            if (touch.Cancelled)
                continue;

            _damage.TryChangeDamage(mob.Owner, spec, ignoreResistances: true, origin: user);
            _stun.TryKnockdown((mob.Owner, null), TimeSpan.FromSeconds(KnockdownTime), true, drop: false);
        }
    }

    private bool IsOnCooldown(EntityUid user, EntityUid target)
    {
        if (!_blinkCooldowns.TryGetValue(user, out var targets))
            return false;

        if (!targets.TryGetValue(target, out var next))
            return false;

        if (_timing.CurTime < next)
            return true;

        targets.Remove(target);
        if (targets.Count == 0)
            _blinkCooldowns.Remove(user);

        return false;
    }

    private bool IsValidBlinkTarget(EntityUid user, EntityUid uid)
    {
        if (!uid.IsValid() || TerminatingOrDeleted(uid))
            return false;

        if (TryComp<VoidConduitComponent>(uid, out var conduit))
            return conduit.Owner == user;

        if (!HasMark(uid))
            return false;

        if (IsImprisoned(uid))
            return false;

        if (!HasComp<MobStateComponent>(uid) || _mobState.IsDead(uid))
            return false;

        return true;
    }

    private bool HasMark(EntityUid uid)
    {
        return TryComp<HereticCombatMarkComponent>(uid, out var mark) && mark.Path == VoidPath;
    }

    private bool IsImprisoned(EntityUid uid)
    {
        return HasComp<VoidPrisonComponent>(uid);
    }
}
