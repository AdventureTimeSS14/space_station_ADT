using System.Linq;
using Content.Server.Ghost.Roles.Components;
using Content.Shared.ADT.Cult;
using Content.Shared.Body.Systems;
using Content.Shared.Chat;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Doors.Systems;
using Content.Shared.Follower;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Utility;

namespace Content.Server.ADT.Cult;

public sealed partial class ADTCultSystem
{
    [Dependency] private FollowerSystem _follower = default!;
    [Dependency] private SharedBloodstreamSystem _bloodstream = default!;
    [Dependency] private SharedDoorSystem _door = default!;
    [Dependency] private SharedStaminaSystem _stamina = default!;

    private const string FollowPrefix = "follow:";
    private const string CommandPrefix = "command:";
    private const string NominateSelf = "nominate-self";
    private const string NominateGhosts = "nominate-ghosts";
    private static readonly string[] Commands = { "rally", "regroup", "avoid", "reinforce" };

    private void InitializeEminence()
    {
        SubscribeLocalEvent<ADTCultEminenceComponent, MapInitEvent>(OnEminenceInit);
        SubscribeLocalEvent<ADTCultEminenceComponent, ComponentShutdown>(OnEminenceShutdown);
        SubscribeLocalEvent<ADTCultEminenceComponent, ADTCultEminenceHelpEvent>(OnEminenceHelp);
        SubscribeLocalEvent<ADTCultEminenceComponent, ADTCultEminenceAltarEvent>(OnEminenceAltar);
        SubscribeLocalEvent<ADTCultEminenceComponent, ADTCultEminenceStationEvent>(OnEminenceStation);
        SubscribeLocalEvent<ADTCultEminenceComponent, ADTCultEminenceTomeEvent>(OnEminenceTome);
        SubscribeLocalEvent<ADTCultEminenceComponent, ADTCultEminenceResearchEvent>(OnEminenceResearch);
        SubscribeLocalEvent<ADTCultEminenceComponent, ADTCultEminenceEraseEvent>(OnEminenceErase);
        SubscribeLocalEvent<ADTCultEminenceComponent, ADTCultEminenceFollowEvent>(OnEminenceFollow);
        SubscribeLocalEvent<ADTCultEminenceComponent, ADTCultEminenceCommandEvent>(OnEminenceCommand);
        SubscribeLocalEvent<ADTCultEminenceComponent, EntitySpokeEvent>(OnEminenceSpoke);
        SubscribeLocalEvent<ADTCultEminenceComponent, GetVerbsEvent<InnateVerb>>(OnEminenceVerbs);
        SubscribeLocalEvent<ADTCultDoorComponent, ActivateInWorldEvent>(OnDoorActivate);
        SubscribeLocalEvent<ADTCultAltarComponent, ActivateInWorldEvent>(OnAltarActivate);
        SubscribeLocalEvent<ADTCultForgeComponent, ActivateInWorldEvent>(OnForgeActivate);
        SubscribeLocalEvent<ADTCultTortureTableComponent, ActivateInWorldEvent>(OnTableActivate);
        SubscribeLocalEvent<ADTCultSpireComponent, InteractHandEvent>(OnSpireInteract);
        SubscribeLocalEvent<ADTCultSpireComponent, ADTCultRadialSelectMessage>(OnSpireSelected);
        SubscribeLocalEvent<ADTCultSpireComponent, TakeGhostRoleEvent>(OnSpireTaken);
    }

    private void OnEminenceInit(Entity<ADTCultEminenceComponent> ent, ref MapInitEvent args)
    {
        if (TryGetCult(out var cult))
            cult.Comp.Eminence = ent;
    }

    private void OnEminenceShutdown(Entity<ADTCultEminenceComponent> ent, ref ComponentShutdown args)
    {
        if (TryGetCult(out var cult) && cult.Comp.Eminence == ent.Owner)
            cult.Comp.Eminence = null;
    }

    private void OnEminenceHelp(Entity<ADTCultEminenceComponent> ent, ref ADTCultEminenceHelpEvent args)
    {
        args.Handled = true;
        _antag.SendBriefing(ent, Loc.GetString("adt-cult-eminence-help"), Color.FromHex("#a10808"), null);
    }

    private void JumpEminence(EntityUid uid, EntityCoordinates target)
    {
        _transform.SetCoordinates(uid, target);
        _transform.AttachToGridOrMap(uid);

        if (TryComp<ADTCultEminenceComponent>(uid, out var eminence))
            _audio.PlayGlobal(eminence.JumpSound, uid);
    }

    private void OnEminenceAltar(Entity<ADTCultEminenceComponent> ent, ref ADTCultEminenceAltarEvent args)
    {
        if (args.Handled)
            return;

        var altars = EntityQuery<ADTCultAltarComponent, TransformComponent>().Select(pair => pair.Item2.Coordinates).ToList();
        if (altars.Count == 0)
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-rune-no-altar"), ent, ent);
            return;
        }

        args.Handled = true;
        JumpEminence(ent, _random.Pick(altars));
    }

    private void OnEminenceStation(Entity<ADTCultEminenceComponent> ent, ref ADTCultEminenceStationEvent args)
    {
        if (args.Handled || !TryGetCult(out var cult))
            return;

        var runes = cult.Comp.Runes.Where(rune => !TerminatingOrDeleted(rune) && !IsInHeaven(rune)).ToList();
        if (runes.Count == 0)
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-eminence-no-runes"), ent, ent);
            return;
        }

        args.Handled = true;
        JumpEminence(ent, Transform(_random.Pick(runes)).Coordinates);
    }

    private void OnEminenceTome(Entity<ADTCultEminenceComponent> ent, ref ADTCultEminenceTomeEvent args)
    {
        if (args.Handled || !TryComp<ADTCultTomeComponent>(ent, out var tome))
            return;

        args.Handled = true;
        RemComp<ADTCultPlacementComponent>(ent);
        OpenTome((ent, tome), ent);
    }

    private void OnEminenceResearch(Entity<ADTCultEminenceComponent> ent, ref ADTCultEminenceResearchEvent args)
    {
        if (args.Handled || !TryGetCult(out var cult))
            return;

        args.Handled = true;
        cult.Comp.ResearchForbidden = !cult.Comp.ResearchForbidden;
        SendMessage(cult, Loc.GetString(cult.Comp.ResearchForbidden ? "adt-cult-eminence-forbid" : "adt-cult-eminence-allow"));
    }

    private void OnEminenceErase(Entity<ADTCultEminenceComponent> ent, ref ADTCultEminenceEraseEvent args)
    {
        args.Handled = true;
        DeleteRunes(ent);
    }

    private void OnEminenceFollow(Entity<ADTCultEminenceComponent> ent, ref ADTCultEminenceFollowEvent args)
    {
        if (args.Handled)
            return;

        var icon = new SpriteSpecifier.Rsi(new ResPath("/Textures/ADT/Cult/actions.rsi"), "eminence_teleport");
        var options = GetMembers()
            .Where(member => member != ent.Owner && HasComp<MobStateComponent>(member))
            .Select(member => new ADTCultRadialOption(FollowPrefix + GetNetEntity(member).Id,
                _mobState.IsDead(member) ? Loc.GetString("adt-cult-eminence-dead", ("name", member)) : Name(member),
                icon))
            .ToList();

        if (options.Count == 0)
            return;

        args.Handled = true;
        OpenRadial(ent, ent, options);
    }

    private void OnEminenceCommand(Entity<ADTCultEminenceComponent> ent, ref ADTCultEminenceCommandEvent args)
    {
        if (args.Handled || _timing.CurTime < ent.Comp.NextCommand)
            return;

        ent.Comp.CommandTarget = args.Target;
        OpenRadial(ent, ent, Commands
            .Select(command => new ADTCultRadialOption(CommandPrefix + command,
                Loc.GetString($"adt-cult-eminence-command-{command}"),
                new SpriteSpecifier.Rsi(new ResPath("/Textures/ADT/Cult/actions.rsi"), command == "regroup" ? "eminence_rally" : $"eminence_{command}")))
            .ToList());
    }

    private bool TryEminenceSelected(EntityUid uid, string id)
    {
        if (!TryComp<ADTCultEminenceComponent>(uid, out var eminence))
            return false;

        if (id.StartsWith(FollowPrefix))
        {
            if (int.TryParse(id[FollowPrefix.Length..], out var number) && TryGetEntity(new NetEntity(number), out var member) && IsCultist(member.Value))
                JumpEminence(uid, Transform(member.Value).Coordinates);

            return true;
        }

        if (!id.StartsWith(CommandPrefix))
            return false;

        var command = id[CommandPrefix.Length..];
        if (Commands.Contains(command) && eminence.CommandTarget is { } target && _timing.CurTime >= eminence.NextCommand)
            IssueCommand((uid, eminence), command, target);

        return true;
    }

    private void IssueCommand(Entity<ADTCultEminenceComponent> ent, string command, EntityCoordinates target)
    {
        if (!TryGetCult(out var cult))
            return;

        ent.Comp.NextCommand = _timing.CurTime + ent.Comp.CommandCooldown;
        ent.Comp.CommandTarget = null;
        Spawn($"ADTEffectCultCommand{char.ToUpperInvariant(command[0])}{command[1..]}", target);

        var area = _areas.TryGetArea(target, out var areaId) ? GetAreaName(areaId.Value.Id) : Loc.GetString("adt-cult-eminence-marker");
        SendMessage(cult, Loc.GetString($"adt-cult-eminence-order-{command}", ("area", area)), ent.Comp.CommandSound, 18);

        foreach (var member in GetAcolytesAt(target, ent.Comp.CommandRange))
        {
            foreach (var effect in ent.Comp.RemovedEffects)
            {
                _status.TryRemoveStatusEffect(member, effect);
            }

            Stun.TryUnstun(member);
            Stun.TryStanding(member);

            if (TryComp<StaminaComponent>(member, out var stamina))
                _stamina.TakeStaminaDamage(member, -stamina.StaminaDamage, stamina, visual: false);

            _damageable.HealEvenly(member, -200, "Airloss");
            _bloodstream.FlushChemicals(member, 1000);
            _bloodstream.TryModifyBloodLevel(member, 1000);
        }
    }

    private List<EntityUid> GetAcolytesAt(EntityCoordinates coordinates, float range)
    {
        return _lookup.GetEntitiesInRange<ADTCultistComponent>(coordinates, range)
            .Where(member => HasComp<MobStateComponent>(member) && !_mobState.IsDead(member))
            .Select(member => member.Owner)
            .ToList();
    }

    private void OnEminenceSpoke(Entity<ADTCultEminenceComponent> ent, ref EntitySpokeEvent args)
    {
        if (!TryGetCult(out var cult) || !cult.Comp.NarsieRisen)
            return;

        Popup.PopupCoordinates(Loc.GetString("adt-cult-eminence-voice", ("message", args.OriginalMessage)), Transform(ent).Coordinates, PopupType.LargeCaution);
        _audio.PlayPvs(ent.Comp.VoiceSound, Transform(ent).Coordinates);
    }

    private void OnEminenceVerbs(Entity<ADTCultEminenceComponent> ent, ref GetVerbsEvent<InnateVerb> args)
    {
        if (args.Target == ent.Owner || !HasComp<MobStateComponent>(args.Target))
            return;

        var target = args.Target;
        args.Verbs.Add(new InnateVerb
        {
            Text = Loc.GetString("verb-follow-text"),
            Icon = new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/VerbIcons/open.svg.192dpi.png")),
            Act = () => _follower.StartFollowingEntity(ent, target),
        });
    }

    private void OnDoorActivate(Entity<ADTCultDoorComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !HasComp<ADTCultEminenceComponent>(args.User))
            return;

        args.Handled = _door.TryToggleDoor(ent, user: args.User);
    }

    private void UpdateEminence()
    {
        if (!TryGetCult(out var cult) || !TryComp<ADTCultEminenceComponent>(cult.Comp.Eminence, out var eminence))
            return;

        var uid = cult.Comp.Eminence.Value;

        if (HasComp<ActorComponent>(uid) || HasComp<GhostRoleComponent>(uid))
        {
            eminence.AbandonedSince = null;
            return;
        }

        eminence.AbandonedSince ??= _timing.CurTime;

        if (_timing.CurTime < eminence.AbandonedSince + (HasMind(uid) ? eminence.DisconnectedDelay : eminence.GhostedDelay))
            return;

        eminence.AbandonedSince = null;
        var role = EnsureComp<GhostRoleComponent>(uid);
        role.RoleName = Loc.GetString("adt-cult-eminence-role");
        role.RoleDescription = Loc.GetString("adt-cult-eminence-role-description");
        role.RoleRules = Loc.GetString("ghost-role-information-familiar-rules");
        EnsureComp<GhostTakeoverAvailableComponent>(uid);
        _ghostRole.RegisterGhostRole((uid, role));
    }

    private void OnAltarActivate(Entity<ADTCultAltarComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !HasComp<ADTCultEminenceComponent>(args.User))
            return;

        args.Handled = true;
        OpenAltar(ent, args.User);
    }

    private void OnForgeActivate(Entity<ADTCultForgeComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !HasComp<ADTCultEminenceComponent>(args.User))
            return;

        args.Handled = true;
        OpenRadial(ent, args.User, GetProducts(ADTCultProductCategory.Forge).Select(product => GetProductOption(product)).ToList());
    }

    private void OnTableActivate(Entity<ADTCultTortureTableComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || ent.Comp.Charged || !HasComp<ADTCultEminenceComponent>(args.User))
            return;

        args.Handled = true;
        ChargeTortureTable(ent);
    }

    private void OnSpireInteract(Entity<ADTCultSpireComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        var user = args.User;

        if (!IsCultist(user))
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-spire-heretic"), user, user);
            return;
        }

        if (ent.Comp.Polling || !TryGetCult(out var cult) || !TryComp<ActorComponent>(user, out var actor))
            return;

        if (cult.Comp.Eminence is { } eminence && !TerminatingOrDeleted(eminence))
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-spire-exists"), user, user);
            return;
        }

        if (ent.Comp.Nominee == null && !ent.Comp.Ghosts)
        {
            OpenRadial(ent, user, new List<ADTCultRadialOption>
            {
                new(NominateSelf, Loc.GetString("adt-cult-spire-self"), new SpriteSpecifier.Rsi(new ResPath("/Textures/ADT/Cult/structures.rsi"), "eminence")),
                new(NominateGhosts, Loc.GetString("adt-cult-spire-ghosts"), new SpriteSpecifier.Rsi(new ResPath("/Textures/ADT/Cult/constructs.rsi"), "shade")),
            });
            return;
        }

        var uid = ent.Owner;
        var cancel = ent.Comp.Nominee == user;
        AskChoice(actor.PlayerSession,
            Loc.GetString("adt-cult-spire-title"),
            Loc.GetString(cancel ? "adt-cult-spire-cancel-question" : "adt-cult-spire-object-question"),
            accepted =>
            {
                if (accepted && TryComp<ADTCultSpireComponent>(uid, out var spire))
                    CancelNomination((uid, spire), user, cancel);
            });
    }

    private void CancelNomination(Entity<ADTCultSpireComponent> ent, EntityUid user, bool cancel)
    {
        if (ent.Comp.Nominee == null && !ent.Comp.Ghosts || ent.Comp.Polling || !TryGetCult(out var cult))
            return;

        ent.Comp.Nominee = null;
        ent.Comp.Ghosts = false;
        SendMessage(cult, Loc.GetString(cancel ? "adt-cult-spire-cancelled" : "adt-cult-spire-objected", ("name", user)), ent.Comp.HitSound);
    }

    private void OnSpireSelected(Entity<ADTCultSpireComponent> ent, ref ADTCultRadialSelectMessage args)
    {
        _ui.CloseUi(ent.Owner, ADTCultRadialUiKey.Key, args.Actor);

        if (!IsCultist(args.Actor) || ent.Comp.Nominee != null || ent.Comp.Ghosts || ent.Comp.Polling || !TryGetCult(out var cult) || cult.Comp.Eminence != null)
            return;

        switch (args.Id)
        {
            case NominateSelf:
                ent.Comp.Nominee = args.Actor;
                SendMessage(cult, Loc.GetString("adt-cult-spire-nominated", ("name", args.Actor)), ent.Comp.HitSound);
                break;
            case NominateGhosts:
                ent.Comp.Ghosts = true;
                SendMessage(cult, Loc.GetString("adt-cult-spire-nominated-ghosts", ("name", args.Actor)), ent.Comp.HitSound);
                break;
            default:
                return;
        }

        ent.Comp.EndTime = _timing.CurTime + ent.Comp.NominationTime;
    }

    private void UpdateSpires()
    {
        var query = EntityQueryEnumerator<ADTCultSpireComponent>();
        while (query.MoveNext(out var uid, out var spire))
        {
            if (spire.Nominee == null && !spire.Ghosts || _timing.CurTime < spire.EndTime || !TryGetCult(out var cult))
                continue;

            if (spire.Polling)
            {
                spire.Polling = false;
                spire.Ghosts = false;
                RemComp<GhostRoleComponent>(uid);
                SendMessage(cult, Loc.GetString("adt-cult-spire-no-ghosts"), spire.StopSound);
                continue;
            }

            if (spire.Ghosts)
            {
                spire.Polling = true;
                spire.EndTime = _timing.CurTime + spire.PollTime;
                var role = EnsureComp<GhostRoleComponent>(uid);
                role.RoleName = Loc.GetString("adt-cult-eminence-role");
                role.RoleDescription = Loc.GetString("adt-cult-eminence-role-description");
                role.RoleRules = Loc.GetString("ghost-role-information-familiar-rules");
                _ghostRole.RegisterGhostRole((uid, role));
                SendMessage(cult, Loc.GetString("adt-cult-spire-polling"));
                continue;
            }

            var nominee = spire.Nominee!.Value;
            spire.Nominee = null;

            if (TerminatingOrDeleted(nominee) || !_mobState.IsAlive(nominee) || !_mind.TryGetMind(nominee, out var mindId, out var mind) || !HasComp<ActorComponent>(nominee))
            {
                SendMessage(cult, Loc.GetString("adt-cult-spire-nominee-lost"), spire.StopSound);
                continue;
            }

            var eminence = Spawn(spire.Eminence, Transform(uid).Coordinates);
            SendMessage(cult, Loc.GetString("adt-cult-spire-chosen", ("name", nominee)), spire.ReadySound, 20);
            Popup.PopupCoordinates(Loc.GetString("adt-cult-spire-consumed", ("name", nominee)), Transform(nominee).Coordinates, PopupType.LargeCaution);
            _mind.TransferTo(mindId, eminence, true, false, mind);
            DropEverything(nominee);
            Spawn(spire.Remains, Transform(nominee).Coordinates);
            QueueDel(nominee);
            _antag.SendBriefing(eminence, Loc.GetString("adt-cult-eminence-help"), cult.Comp.MessageColor, null);
        }
    }

    private void OnSpireTaken(Entity<ADTCultSpireComponent> ent, ref TakeGhostRoleEvent args)
    {
        if (args.TookRole || !ent.Comp.Polling || !TryGetCult(out var cult) || cult.Comp.Eminence != null)
            return;

        ent.Comp.Polling = false;
        ent.Comp.Ghosts = false;

        var eminence = Spawn(ent.Comp.Eminence, Transform(ent).Coordinates);
        _ghostRole.GhostRoleInternalCreateMindAndTransfer(args.Player, ent, eminence);
        args.TookRole = true;
        RemCompDeferred<GhostRoleComponent>(ent);
        SendMessage(cult, Loc.GetString("adt-cult-spire-chosen-ghost"), ent.Comp.ReadySound, 20);
        _antag.SendBriefing(eminence, Loc.GetString("adt-cult-eminence-help"), cult.Comp.MessageColor, null);
    }

    private void UpdateEminenceTrail(Entity<ADTCultRuleComponent> cult)
    {
        if (!TryComp<ADTCultEminenceComponent>(cult.Comp.Eminence, out var eminence))
            return;

        var xform = Transform(cult.Comp.Eminence.Value);
        if (xform.GridUid is { } gridUid && TryComp<MapGridComponent>(gridUid, out var grid))
            ReligifyCircle(cult, (gridUid, grid), xform.LocalPosition, eminence.ConvertRange, eminence.ConvertChance, eminence.ConvertChance, eminence.ConvertFalloff);
    }
}
