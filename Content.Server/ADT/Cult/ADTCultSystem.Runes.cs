using System.Linq;
using System.Numerics;
using Content.Server.Administration;
using Content.Server.Chat.Systems;
using Content.Server.Explosion.EntitySystems;
using Content.Shared.ADT.Cult;
using Content.Shared.ADT.Grab;
using Content.Shared.Chat;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Ghost.Components;
using Content.Shared.Gibbing;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Item;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Popups;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Speech;
using Content.Shared.Speech.Components;
using Content.Shared.Verbs;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Player;
using Robust.Shared.Random;

namespace Content.Server.ADT.Cult;

public sealed partial class ADTCultSystem
{
    [Dependency] private ChatSystem _chatSystem = default!;
    [Dependency] private ExplosionSystem _explosion = default!;
    [Dependency] private GibbingSystem _gibbing = default!;
    [Dependency] private PullingSystem _pulling = default!;
    [Dependency] private QuickDialogSystem _dialog = default!;

    private const int InvocationCount = 7;

    private void InitializeRunes()
    {
        SubscribeLocalEvent<ADTCultRuneComponent, InteractHandEvent>(OnRuneInteract);
        SubscribeLocalEvent<ADTCultRuneComponent, ActivateInWorldEvent>(OnRuneActivate);
        SubscribeLocalEvent<ADTCultRuneComponent, ExaminedEvent>(OnRuneExamined);
        SubscribeLocalEvent<ADTCultRuneComponent, GetVerbsEvent<AlternativeVerb>>(OnRuneVerbs);
        SubscribeLocalEvent<ADTCultRuneComponent, ComponentShutdown>(OnRuneShutdown);
        SubscribeLocalEvent<ADTCultRuneComponent, ADTCultHeavenDoAfterEvent>(OnHeavenDoAfter);
    }

    private void OnRuneShutdown(Entity<ADTCultRuneComponent> ent, ref ComponentShutdown args)
    {
        if (TryGetCult(out var cult))
            cult.Comp.Runes.Remove(ent);

        if (ent.Comp.Spawned is { } spawned && !TerminatingOrDeleted(spawned))
            QueueDel(spawned);
    }

    private void OnRuneExamined(Entity<ADTCultRuneComponent> ent, ref ExaminedEvent args)
    {
        if (!CanSeeCult(args.Examiner))
        {
            args.PushMarkup(Loc.GetString(HasComp<BorgChassisComponent>(args.Examiner) || HasComp<StationAiHeldComponent>(args.Examiner)
                ? "adt-cult-rune-examine-silicon"
                : "adt-cult-rune-examine-crew"));
            return;
        }

        args.PushMarkup(Loc.GetString("adt-cult-rune-examine", ("name", Loc.GetString(ent.Comp.RuneName))));

        if (ent.Comp.Kind == ADTCultRuneKind.Teleport)
            args.PushMarkup(Loc.GetString("adt-cult-rune-examine-id", ("id", ent.Comp.TeleportId ?? Loc.GetString("adt-cult-rune-no-id"))));
    }

    private void OnRuneVerbs(Entity<ADTCultRuneComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (ent.Comp.Kind != ADTCultRuneKind.Teleport || ent.Comp.TeleportId == null || !HasComp<GhostComponent>(args.User) || !TryGetCult(out var cult))
            return;

        var linked = GetLinkedRunes(cult, ent);
        if (linked.Count == 0)
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("adt-cult-rune-ghost"),
            Act = () => _transform.SetCoordinates(user, Transform(_random.Pick(linked)).Coordinates),
        });
    }

    private void OnRuneInteract(Entity<ADTCultRuneComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled || !IsCultist(args.User))
            return;

        args.Handled = true;
        TryUseRune(ent, args.User);
    }

    private void OnRuneActivate(Entity<ADTCultRuneComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !IsCultist(args.User))
            return;

        args.Handled = true;
        TryUseRune(ent, args.User);
    }

    public void UseRuneFor(EntityUid rune, EntityUid user)
    {
        if (TryComp<ADTCultRuneComponent>(rune, out var comp))
            TryUseRune((rune, comp), user);
    }

    private void TryUseRune(Entity<ADTCultRuneComponent> ent, EntityUid user)
    {
        if (!TryGetCult(out var cult) || !_mobState.IsAlive(user))
            return;

        if (HasComp<MumbleAccentComponent>(user))
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-rune-muzzled"), user, user);
            return;
        }

        if (!CanUseRune(cult, ent, user))
            return;

        _chatSystem.TrySendInGameICMessage(user, Loc.GetString($"adt-cult-rune-invocation-{_random.Next(1, InvocationCount + 1)}"), InGameICChatType.Speak, false);

        if (!UseRune(cult, ent, user))
            return;

        FinishRune(cult, ent);
    }

    private void FinishRune(Entity<ADTCultRuleComponent> cult, Entity<ADTCultRuneComponent> ent)
    {
        if (ent.Comp.SingleUse || !cult.Comp.Techs.Contains(ADTCultTech.ReusableRunes))
            QueueDel(ent);
    }

    private bool CanUseRune(Entity<ADTCultRuleComponent> cult, Entity<ADTCultRuneComponent> ent, EntityUid user)
    {
        switch (ent.Comp.Kind)
        {
            case ADTCultRuneKind.Heaven:
                return cult.Comp.Heaven != null;
            case ADTCultRuneKind.FromHeaven:
                return ent.Comp.Destination != null;
            case ADTCultRuneKind.Teleport:
                if (ent.Comp.TeleportId == null)
                {
                    AskTeleportId(cult, ent, user);
                    return false;
                }

                if (GetLinkedRunes(cult, ent).Count > 0)
                    return true;

                Popup.PopupEntity(Loc.GetString("adt-cult-rune-no-link", ("id", ent.Comp.TeleportId)), user, user);
                return false;
            case ADTCultRuneKind.Capture:
                return CanCapture(cult, ent, user);
            case ADTCultRuneKind.Beacon:
                return false;
            case ADTCultRuneKind.Future:
                if (IsInHeaven(ent))
                {
                    Popup.PopupEntity(Loc.GetString("adt-cult-rune-future-heaven"), user, user);
                    return false;
                }

                if (GetHumanoidOn(ent) != null)
                    return true;

                Popup.PopupEntity(Loc.GetString("adt-cult-rune-future-empty"), user, user);
                return false;
            case ADTCultRuneKind.ItemTeleport:
                if (EntityQuery<ADTCultAltarComponent>().Any())
                    return true;

                Popup.PopupEntity(Loc.GetString("adt-cult-rune-no-altar"), user, user);
                return false;
            case ADTCultRuneKind.BloodBoil:
                if (GetAcolytes(ent, 1.5f).Count < 3)
                {
                    Popup.PopupEntity(Loc.GetString("adt-cult-rune-boil-acolytes"), user, user);
                    return false;
                }

                if (GetHeretics(ent, 5f).Count > 0)
                    return true;

                Popup.PopupEntity(Loc.GetString("adt-cult-rune-boil-nobody"), user, user);
                return false;
            case ADTCultRuneKind.ChargePylons:
                if (GetPylonsAround(ent, 1.5f).Count > 0)
                    return true;

                Popup.PopupEntity(Loc.GetString("adt-cult-rune-no-pylons"), user, user);
                return false;
            default:
                return true;
        }
    }

    private bool UseRune(Entity<ADTCultRuleComponent> cult, Entity<ADTCultRuneComponent> ent, EntityUid user)
    {
        switch (ent.Comp.Kind)
        {
            case ADTCultRuneKind.Heaven:
                var delay = cult.Comp.Techs.Contains(ADTCultTech.CooldownReduction) ? ent.Comp.Delay / 2 : ent.Comp.Delay;
                _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, user, delay, new ADTCultHeavenDoAfterEvent(), ent, ent)
                {
                    BreakOnMove = true,
                    NeedHand = false,
                });
                return false;
            case ADTCultRuneKind.FromHeaven:
                CultTeleport(user, ent.Comp.Destination!.Value, GrabStage.Hard, out _);
                return true;
            case ADTCultRuneKind.Teleport:
                Popup.PopupEntity(Loc.GetString("adt-cult-rune-teleport-popup", ("name", user)), user, PopupType.LargeCaution);
                CultTeleport(user, Transform(_random.Pick(GetLinkedRunes(cult, ent))).Coordinates, GrabStage.Hard, out _);
                return true;
            case ADTCultRuneKind.Capture:
                StartCapture(cult, ent, user);
                return false;
            case ADTCultRuneKind.Future:
                if (GetHumanoidOn(ent) is { } seer)
                    ShowFuture(ent, seer);

                return true;
            case ADTCultRuneKind.ItemTeleport:
                TeleportItems(ent, user);
                return true;
            case ADTCultRuneKind.Wall:
                return ToggleWall(ent, user);
            case ADTCultRuneKind.BloodBoil:
                BoilBlood(ent);
                return true;
            case ADTCultRuneKind.ChargePylons:
                foreach (var pylon in GetPylonsAround(ent, 1.5f))
                {
                    ChargePylon(pylon);
                }

                Popup.PopupEntity(Loc.GetString("adt-cult-rune-pylons"), ent, PopupType.MediumCaution);
                return true;
        }

        return false;
    }

    public void CultTeleport(EntityUid user, EntityCoordinates target, GrabStage stage, out EntityUid? companion)
    {
        companion = null;

        if (_pulling.GetPulling(user) is { } pulled
            && HasComp<MobStateComponent>(pulled)
            && TryComp<GrabIntentComponent>(user, out var grab)
            && grab.GrabStage >= stage)
            companion = pulled;

        TeleportEntity(user, target);

        if (companion is not { } mob)
            return;

        TeleportEntity(mob, target);
        _pulling.TryStartPull(user, mob);
    }

    private void TeleportEntity(EntityUid uid, EntityCoordinates target)
    {
        if (TryComp<PullerComponent>(uid, out var puller) && puller.Pulling is { } pulling && TryComp<PullableComponent>(pulling, out var pulledComp))
            _pulling.TryStopPull(pulling, pulledComp);

        if (TryComp<PullableComponent>(uid, out var pullable))
            _pulling.TryStopPull(uid, pullable);

        _buckle.TryUnbuckle(uid, uid, popup: false);

        var from = Transform(uid).Coordinates;
        _transform.SetCoordinates(uid, target);

        if (!TryGetCult(out var cult))
            return;

        _audio.PlayPvs(cult.Comp.TeleportOutSound, from);
        Spawn(cult.Comp.BloodOutEffect, from);
        _audio.PlayPvs(cult.Comp.TeleportInSound, target);
        Spawn(cult.Comp.BloodInEffect, target);
    }

    private void OnHeavenDoAfter(Entity<ADTCultRuneComponent> ent, ref ADTCultHeavenDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || !TryGetCult(out var cult))
            return;

        args.Handled = true;

        if (GetHeavenDestination(cult) is not { } target)
            return;

        var user = args.User;
        var origin = Transform(ent).Coordinates;
        CultTeleport(user, target, GrabStage.Hard, out var companion);
        CreateReturnRune(cult, ent, user, target, origin);
        CreateAnomalies(cult);

        if (companion != null)
        {
            CreateReturnRune(cult, ent, user, target.Offset(_random.NextAngle().ToVec()), origin);
            CreateAnomalies(cult);
        }

        FinishRune(cult, ent);
    }

    private void CreateReturnRune(Entity<ADTCultRuleComponent> cult, Entity<ADTCultRuneComponent> source, EntityUid user, EntityCoordinates target, EntityCoordinates origin)
    {
        if (source.Comp.FromHeavenRune is not { } proto || _turf.GetTileRef(target) is not { } tile || _turf.IsSpace(tile))
            return;

        var center = _turf.GetTileCenter(tile);
        foreach (var existing in _lookup.GetEntitiesInRange<ADTCultRuneComponent>(center, 0.4f))
        {
            if (existing.Comp.Kind == ADTCultRuneKind.FromHeaven)
                return;
        }

        var rune = SpawnRune(cult, proto, user, center);
        Comp<ADTCultRuneComponent>(rune).Destination = origin;
    }

    private List<Entity<ADTCultRuneComponent>> GetLinkedRunes(Entity<ADTCultRuleComponent> cult, Entity<ADTCultRuneComponent> ent)
    {
        return GetTeleportRunes(cult, ent).Where(rune => rune.Comp.TeleportId == ent.Comp.TeleportId).ToList();
    }

    private List<Entity<ADTCultRuneComponent>> GetTeleportRunes(Entity<ADTCultRuleComponent> cult, EntityUid except)
    {
        var runes = new List<Entity<ADTCultRuneComponent>>();
        foreach (var uid in cult.Comp.Runes)
        {
            if (uid != except && TryComp<ADTCultRuneComponent>(uid, out var rune) && rune.Kind == ADTCultRuneKind.Teleport && rune.TeleportId != null)
                runes.Add((uid, rune));
        }

        return runes;
    }

    private void AskTeleportId(Entity<ADTCultRuleComponent> cult, Entity<ADTCultRuneComponent> ent, EntityUid user)
    {
        if (!TryComp<ActorComponent>(user, out var actor))
            return;

        var known = GetTeleportRunes(cult, ent).Select(rune => rune.Comp.TeleportId!).Distinct().ToList();
        var hint = known.Count == 0
            ? Loc.GetString("adt-cult-rune-id-hint")
            : Loc.GetString("adt-cult-rune-id-hint-known", ("ids", string.Join(", ", known)));
        Popup.PopupEntity(hint, user, user, PopupType.Large);

        var uid = ent.Owner;
        _dialog.OpenDialog(actor.PlayerSession, Loc.GetString("adt-cult-rune-id-title"), Loc.GetString("adt-cult-rune-id-prompt"), (string id) =>
        {
            id = id.Trim();

            if (id.Length == 0 || !TryComp<ADTCultRuneComponent>(uid, out var rune) || !IsCultist(user) || rune.TeleportId != null)
                return;

            rune.TeleportId = id.Length > 32 ? id[..32] : id;
            Popup.PopupEntity(Loc.GetString("adt-cult-rune-id-set", ("id", rune.TeleportId)), user, user);
        });
    }

    private EntityUid? GetHumanoidOn(EntityUid uid)
    {
        foreach (var mob in _lookup.GetEntitiesInRange<HumanoidProfileComponent>(Transform(uid).Coordinates, 0.5f))
        {
            return mob;
        }

        return null;
    }

    private void ShowFuture(EntityUid rune, EntityUid seer)
    {
        if (!TryComp<ActorComponent>(seer, out var actor) || Transform(rune).GridUid is not { } grid)
            return;

        var walls = new List<NetCoordinates>();
        var floors = new List<NetCoordinates>();

        for (var x = -3; x <= 3; x++)
        {
            for (var y = -3; y <= 3; y++)
            {
                if (_turf.GetTileRef(Transform(rune).Coordinates.Offset(new Vector2(x, y))) is not { } tile || _turf.IsSpace(tile))
                    continue;

                var center = GetNetCoordinates(_turf.GetTileCenter(tile));
                if (GetWall(grid, tile.GridIndices) != null)
                    walls.Add(center);
                else
                    floors.Add(center);
            }
        }

        RaiseNetworkEvent(new ADTCultFutureEvent(walls, floors), actor.PlayerSession);
    }

    private void TeleportItems(Entity<ADTCultRuneComponent> ent, EntityUid user)
    {
        var altars = EntityQuery<ADTCultAltarComponent, TransformComponent>().Select(pair => pair.Item2).ToList();
        var target = _random.Pick(altars).Coordinates;

        foreach (var item in _lookup.GetEntitiesInRange<PhysicsComponent>(Transform(ent).Coordinates, 0.5f, LookupFlags.Uncontained))
        {
            if (Transform(item).Anchored || item.Comp.BodyType == BodyType.Static || HasComp<MindContainerComponent>(item) || HoldsMob(item))
                continue;

            _transform.SetCoordinates(item, target.Offset(_random.NextVector2(0.3f)));
        }

        _audio.PlayPvs(ent.Comp.ItemSound, target);
        Popup.PopupEntity(Loc.GetString("adt-cult-rune-items"), ent, PopupType.Medium);
    }

    private bool HoldsMob(EntityUid uid)
    {
        if (HasComp<MobStateComponent>(uid))
            return true;

        return TryComp<ContainerManagerComponent>(uid, out var manager)
            && manager.Containers.Values.Any(container => container.ContainedEntities.Any(HasComp<MobStateComponent>));
    }

    private bool ToggleWall(Entity<ADTCultRuneComponent> ent, EntityUid user)
    {
        Damage(user, 2, 0);

        if (ent.Comp.Spawned is { } wall && !TerminatingOrDeleted(wall))
        {
            QueueDel(wall);
            ent.Comp.Spawned = null;
            Popup.PopupEntity(Loc.GetString("adt-cult-rune-wall-off"), user, user);
            return true;
        }

        if (ent.Comp.SpawnedPrototype is { } proto)
            ent.Comp.Spawned = Spawn(proto, Transform(ent).Coordinates);

        Popup.PopupEntity(Loc.GetString("adt-cult-rune-wall-on"), user, user);
        return false;
    }

    private void BoilBlood(Entity<ADTCultRuneComponent> ent)
    {
        var acolytes = GetAcolytes(ent, 1.5f);
        var heretics = GetHeretics(ent, 5f);

        if (heretics.Count == 0 || acolytes.Count == 0)
            return;

        var damage = Math.Min(ent.Comp.HereticDamage / heretics.Count, ent.Comp.MaxHereticDamage);

        foreach (var acolyte in acolytes)
        {
            _chatSystem.TrySendInGameICMessage(acolyte, Loc.GetString("adt-cult-rune-boil-invocation"), InGameICChatType.Speak, false);
            Damage(acolyte, ent.Comp.CultistDamage / acolytes.Count, 0);
        }

        foreach (var heretic in heretics)
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-rune-boil-victim"), heretic, heretic, PopupType.LargeCaution);
            Damage(heretic, damage, damage, ent);

            if (_random.Prob(ent.Comp.GibChance))
                _gibbing.Gib(heretic);
        }

        foreach (var rune in _lookup.GetEntitiesInRange<ADTCultRuneComponent>(Transform(ent).Coordinates, 7f))
        {
            if (_random.Prob(0.1f))
                _explosion.QueueExplosion(_transform.GetMapCoordinates(rune), "Default", 15f, 3f, 5f, ent, canCreateVacuum: false);
        }
    }
}
