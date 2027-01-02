using System.Linq;
using Content.Server.Antag;
using Content.Server.Chat.Managers;
using Content.Server.EUI;
using Content.Server.Ghost;
using Content.Server.Polymorph.Systems;
using Content.Shared.ADT.Chaplain.Systems;
using Content.Shared.ADT.Devil;
using Content.Shared.ADT.HolyDamage;
using Content.Shared.ADT.Language;
using Content.Shared.ADT.Vampire.Components;
using Content.Shared.Actions;
using Content.Shared.Alert;
using Content.Shared.Antag;
using Content.Shared.Chat;
using Content.Shared.Chemistry;
using Content.Shared.Chemistry.Reaction;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Ghost.Components;
using Content.Shared.Heretic;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Maps;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Physics;
using Content.Shared.Polymorph;
using Content.Shared.Popups;
using Content.Shared.Roles;
using Content.Shared.Roles.Jobs;
using Robust.Server.GameObjects;
using Robust.Server.GameStates;
using Robust.Server.Player;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Devil;

public sealed partial class ADTDevilSystem : EntitySystem
{
    [Dependency] private IChatManager _chatManager = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private AntagSelectionSystem _antags = default!;
    [Dependency] private DamageableSystem _damage = default!;
    [Dependency] private EuiManager _euis = default!;
    [Dependency] private GhostSystem _ghosts = default!;
    [Dependency] private MetaDataSystem _meta = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private PolymorphSystem _polymorph = default!;
    [Dependency] private PvsOverrideSystem _pvs = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedChaplainSystem _chaplain = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedJobSystem _jobs = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedMindSystem _minds = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedRoleSystem _roles = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private TurfSystem _turf = default!;

    private static readonly TimeSpan SpiritRefreshDelay = TimeSpan.FromSeconds(0.2);

    private readonly HashSet<EntityUid> _pendingRebirths = new();
    private readonly Dictionary<ICommonSession, HashSet<EntityUid>> _visibleSpirits = new();
    private TimeSpan _nextSpiritRefresh;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RoleAddedEvent>(OnRoleAdded);
        SubscribeLocalEvent<RoleRemovedEvent>(OnRoleRemoved);
        SubscribeLocalEvent<GhostComponent, MindAddedMessage>(OnGhostMindAdded);
        SubscribeLocalEvent<ADTDevilEconomyComponent, MindGotAddedEvent>(OnDevilMindAdded);
        SubscribeLocalEvent<ADTDevilStatusComponent, MindRemovedMessage>(OnMindRemoved);
        SubscribeLocalEvent<ADTDevilStatusComponent, ComponentStartup>(OnStatusStartup);
        SubscribeLocalEvent<ADTDevilStatusComponent, ComponentShutdown>(OnStatusShutdown);
        SubscribeLocalEvent<ADTDevilStatusComponent, MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<ADTDevilResourcesComponent, MindRemovedMessage>(OnResourcesMindRemoved);
        SubscribeLocalEvent<ADTDevilResourcesComponent, ComponentStartup>(OnResourcesStartup);
        SubscribeLocalEvent<ADTDevilResourcesComponent, ComponentShutdown>(OnResourcesShutdown);

        SubscribeLocalEvent<ADTDevilStatusComponent, ADTDevilPhaseActionEvent>(OnPhase);
        SubscribeLocalEvent<ADTDevilStatusComponent, ADTDevilSightActionEvent>(OnSight);
        SubscribeLocalEvent<ADTDevilStatusComponent, ADTDevilHearingActionEvent>(OnHearing);
        SubscribeLocalEvent<ADTDevilPhaseComponent, PolymorphedEvent>(OnPhasePolymorphed);
        SubscribeLocalEvent<ADTDevilPhaseComponent, InteractionAttemptEvent>(OnPhaseInteraction);
        SubscribeLocalEvent<ADTDevilPhaseComponent, GettingInteractedWithAttemptEvent>(OnPhaseTargeted);

        InitializeContracts();
        InitializeDisguise();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;

        if (_pendingRebirths.Count > 0)
        {
            foreach (var body in _pendingRebirths.ToArray())
            {
                BeginRebirth(body);
            }

            _pendingRebirths.Clear();
        }

        UpdateSpirits(now);
        UpdateContracts(now);
        UpdateTerms(now);
    }

    public bool IsSoulClaimed(EntityUid? mind)
    {
        return HasComp<ADTDevilClaimedMindComponent>(mind);
    }

    public bool IsSoulClaimed(ICommonSession player)
    {
        return _minds.TryGetMind(player.UserId, out var mind, out _) && IsSoulClaimed(mind);
    }

    public bool SetSouls(EntityUid body, int souls)
    {
        if (GetEconomy(body) is not { } economy)
            return false;

        economy.Souls = souls;
        SyncResources(body, economy);
        return true;
    }

    private ADTDevilEconomyComponent? GetEconomy(EntityUid body)
    {
        if (!HasComp<ADTDevilStatusComponent>(body) && !HasComp<ADTDevilPhaseComponent>(body))
            return null;

        if (!_minds.TryGetMind(body, out var mind, out var state) || state.OwnedEntity != body)
            return null;

        return CompOrNull<ADTDevilEconomyComponent>(mind);
    }

    private ADTDevilRoleComponent? GetRole(ADTDevilEconomyComponent economy)
    {
        return CompOrNull<ADTDevilRoleComponent>(economy.Role);
    }

    private bool TryGetDevil(EntityUid body, out ADTDevilEconomyComponent economy, out ADTDevilRoleComponent role)
    {
        economy = default!;
        role = default!;

        if (GetEconomy(body) is not { } foundEconomy || GetRole(foundEconomy) is not { } foundRole)
            return false;

        economy = foundEconomy;
        role = foundRole;
        return true;
    }

    private void OnRoleAdded(RoleAddedEvent args)
    {
        if (HasComp<ADTDevilEconomyComponent>(args.MindId)
            || !_roles.MindHasRole<ADTDevilRoleComponent>((args.MindId, args.Mind), out var role))
        {
            return;
        }

        var economy = AddComp<ADTDevilEconomyComponent>(args.MindId);
        economy.Role = role.Value.Owner;
        economy.Souls = role.Value.Comp2.StartingSouls;

        if (args.Mind.OwnedEntity is { } body)
        {
            EnsureComp<ADTDevilStatusComponent>(body);
            SyncResources(body, economy);
        }

        if (_players.TryGetSessionById(args.Mind.UserId, out var session))
            _antags.SendBriefing(session, Loc.GetString("adt-devil-role-briefing"), Color.DarkRed, role.Value.Comp2.BriefingSound);
    }

    private void OnRoleRemoved(RoleRemovedEvent args)
    {
        if (_roles.MindHasRole<ADTDevilRoleComponent>(args.MindId)
            || !TryComp<ADTDevilEconomyComponent>(args.MindId, out var economy))
        {
            return;
        }

        if (economy.SuspendedBody is { } suspended && !TerminatingOrDeleted(suspended))
            RemComp<ADTDevilStatusComponent>(suspended);

        if (args.Mind.OwnedEntity is { } body)
        {
            RemComp<ADTDevilStatusComponent>(body);
            RemComp<ADTDevilResourcesComponent>(body);
        }

        ClearDisguiseCopies(economy);
        RemComp<ADTDevilEconomyComponent>(args.MindId);
    }

    private void OnGhostMindAdded(Entity<GhostComponent> ent, ref MindAddedMessage args)
    {
        if (args.TransferEntity is { } previous)
            RememberGhostOrigin(ent, previous);
    }

    private void OnDevilMindAdded(Entity<ADTDevilEconomyComponent> ent, ref MindGotAddedEvent args)
    {
        var body = args.Container.Owner;
        var economy = ent.Comp;

        if (!HasComp<ADTDevilPhaseComponent>(body))
        {
            if (economy.SuspendedBody is { } suspended && suspended != body && !TerminatingOrDeleted(suspended))
                RemComp<ADTDevilStatusComponent>(suspended);

            economy.SuspendedBody = null;
            EnsureComp<ADTDevilStatusComponent>(body);
            SyncCooldowns(body, economy);
        }

        SyncResources(body, economy);
    }

    private void OnMindRemoved(Entity<ADTDevilStatusComponent> ent, ref MindRemovedMessage args)
    {
        if (HasComp<ADTDevilPhaseComponent>(args.TransferEntity)
            && TryComp<ADTDevilEconomyComponent>(args.Mind.Owner, out var economy))
        {
            economy.SuspendedBody = ent.Owner;
            return;
        }

        RemComp<ADTDevilStatusComponent>(ent);
    }

    private void OnResourcesMindRemoved(Entity<ADTDevilResourcesComponent> ent, ref MindRemovedMessage args)
    {
        RemComp<ADTDevilResourcesComponent>(ent);
    }

    private void OnResourcesStartup(Entity<ADTDevilResourcesComponent> ent, ref ComponentStartup args)
    {
        _alerts.ShowAlert((ent.Owner, EnsureComp<AlertsComponent>(ent)), ent.Comp.SoulsAlert);
    }

    private void OnResourcesShutdown(Entity<ADTDevilResourcesComponent> ent, ref ComponentShutdown args)
    {
        if (!TerminatingOrDeleted(ent))
            _alerts.ClearAlert(ent.Owner, ent.Comp.SoulsAlert);
    }

    private void SyncResources(EntityUid body, ADTDevilEconomyComponent economy)
    {
        var resources = EnsureComp<ADTDevilResourcesComponent>(body);
        if (resources.Souls == economy.Souls)
            return;

        resources.Souls = economy.Souls;
        Dirty(body, resources);
    }

    private void OnStatusStartup(Entity<ADTDevilStatusComponent> ent, ref ComponentStartup args)
    {
        if (HasComp<MobStateComponent>(ent))
            _chaplain.SetHolyAffected(ent.Owner, false, true, true);

        var reactive = EnsureComp<ReactiveComponent>(ent);
        reactive.ReactiveGroups ??= new();
        ent.Comp.AddedUnholyReaction = reactive.ReactiveGroups.TryAdd("Unholy", new HashSet<ReactionMethod> { ReactionMethod.Touch });

        EnsureComp<LanguageSpeakerComponent>(ent);
        ent.Comp.AddedUniversalLanguage = !HasComp<UniversalLanguageSpeakerComponent>(ent);
        EnsureComp<UniversalLanguageSpeakerComponent>(ent);
        ent.Comp.AddedAntagVision = !HasComp<ShowAntagIconsComponent>(ent);
        EnsureComp<ShowAntagIconsComponent>(ent);

        if (!TryGetDevil(ent, out var economy, out var role))
            return;

        foreach (var prototype in new[] { role.ContractAction, role.DisguiseAction, role.PhaseAction, role.SightAction, role.HearingAction })
        {
            if (_actions.AddAction(ent, prototype) is not { } action)
                continue;

            ent.Comp.Actions.Add(action);

            if (prototype == role.SightAction)
                _actions.SetToggled(action, economy.SpiritSight);
            else if (prototype == role.HearingAction)
                _actions.SetToggled(action, economy.SpiritHearing);
        }

        SyncCooldowns(ent, economy);
    }

    private void OnStatusShutdown(Entity<ADTDevilStatusComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.AddedUniversalLanguage)
            RemComp<UniversalLanguageSpeakerComponent>(ent);

        if (ent.Comp.AddedAntagVision)
            RemComp<ShowAntagIconsComponent>(ent);

        var vampire = HasComp<VampireComponent>(ent);
        if (ent.Comp.AddedUnholyReaction && !vampire && TryComp<ReactiveComponent>(ent, out var reactive))
            reactive.ReactiveGroups?.Remove("Unholy");

        if (!vampire && !HasComp<HereticComponent>(ent))
            RemComp<HolyAffectedComponent>(ent);

        foreach (var action in ent.Comp.Actions)
        {
            _actions.RemoveAction(ent.Owner, action);
            QueueDel(action);
        }

        ent.Comp.Actions.Clear();
    }

    private void SyncCooldowns(EntityUid body, ADTDevilEconomyComponent economy)
    {
        if (!TryComp<ADTDevilStatusComponent>(body, out var status) || GetRole(economy) is not { } role)
            return;

        foreach (var action in status.Actions)
        {
            if (MetaData(action).EntityPrototype is not { } prototype)
                continue;

            (TimeSpan Start, TimeSpan End)? cooldown = null;
            if (prototype.ID == role.PhaseAction.Id)
                cooldown = (economy.PhaseStartedAt, economy.PhaseReadyAt);
            else if (prototype.ID == role.DisguiseAction.Id)
                cooldown = (economy.DisguiseStartedAt, economy.DisguiseReadyAt);

            if (cooldown is not { } window)
                continue;

            if (window.End > _timing.CurTime)
                _actions.SetCooldown(action, window.Start, window.End);
            else
                _actions.RemoveCooldown(action);
        }
    }

    private void OnMobStateChanged(Entity<ADTDevilStatusComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead || GetEconomy(ent) is not { } economy)
            return;

        if (economy.Souls > 0)
            _pendingRebirths.Add(ent.Owner);
        else
            ClearDisguiseCopies(economy);
    }

    private void OnPhase(Entity<ADTDevilStatusComponent> ent, ref ADTDevilPhaseActionEvent args)
    {
        if (args.Handled
            || !TryGetDevil(ent, out var economy, out var role)
            || economy.PhaseReadyAt > _timing.CurTime
            || !_mobState.IsAlive(ent)
            || Transform(ent).GridUid == null)
        {
            return;
        }

        var origin = _transform.GetMoverCoordinates(ent);
        var configuration = _prototypes.Index(role.JauntPolymorph).Configuration with
        {
            Entity = role.JauntEntity,
            Duration = role.PhaseDuration + economy.Souls,
            RevertOnCrit = false,
            RevertOnDeath = false,
            TransferDamage = false,
        };

        if (_polymorph.PolymorphEntity(ent, configuration) is not { } spirit)
            return;

        PlayCue(origin, role);
        Comp<ADTDevilPhaseComponent>(spirit).Origin = origin;
        economy.PhaseStartedAt = _timing.CurTime;
        economy.PhaseReadyAt = economy.PhaseStartedAt + role.PhaseCooldown + TimeSpan.FromSeconds(economy.Souls);
        SyncCooldowns(ent, economy);
        args.Handled = true;
    }

    private void OnPhasePolymorphed(Entity<ADTDevilPhaseComponent> ent, ref PolymorphedEvent args)
    {
        if (!args.IsRevert)
            return;

        var body = args.NewEntity;
        if (FindPhaseDestination(body, ent.Comp.Origin) is { } destination)
            _transform.SetCoordinates(body, destination);

        if (GetEconomy(body) is not { } economy || GetRole(economy) is not { } role)
            return;

        PlayCue(_transform.GetMoverCoordinates(body), role);

        if (ent.Comp.Rebirth)
            FinishRebirth(body, economy, role);
    }

    private static void OnPhaseInteraction(Entity<ADTDevilPhaseComponent> ent, ref InteractionAttemptEvent args)
    {
        args.Cancelled = true;
    }

    private static void OnPhaseTargeted(Entity<ADTDevilPhaseComponent> ent, ref GettingInteractedWithAttemptEvent args)
    {
        args.Cancelled = true;
    }

    private EntityCoordinates? FindPhaseDestination(EntityUid body, EntityCoordinates origin)
    {
        var current = _transform.GetMoverCoordinates(body);
        var grid = Transform(body).GridUid ?? _transform.GetGrid(origin);
        return FindFreeTile(grid, current) ?? FindFreeTile(_transform.GetGrid(origin), origin);
    }

    private EntityCoordinates? FindFreeTile(EntityUid? grid, EntityCoordinates position)
    {
        if (grid is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var mapGrid))
            return null;

        if (_map.TryGetTileRef(gridUid, mapGrid, position, out var currentTile) && IsTileFree(currentTile))
            return _turf.GetTileCenter(currentTile);

        var index = _map.CoordinatesToTile(gridUid, mapGrid, position);
        TileRef? closest = null;
        var best = float.MaxValue;
        foreach (var tile in _map.GetAllTiles(gridUid, mapGrid))
        {
            var delta = tile.GridIndices - index;
            var distance = (float) delta.X * delta.X + (float) delta.Y * delta.Y;
            if (distance >= best || !IsTileFree(tile))
                continue;

            closest = tile;
            best = distance;
        }

        return closest is { } tileRef ? _turf.GetTileCenter(tileRef) : null;
    }

    private bool IsTileFree(TileRef tile)
    {
        return !tile.Tile.IsEmpty && !_turf.IsTileBlocked(tile, CollisionGroup.MobMask);
    }

    private void BeginRebirth(EntityUid body)
    {
        if (TerminatingOrDeleted(body) || !_mobState.IsDead(body) || !TryGetDevil(body, out var economy, out var role))
            return;

        ClearDisguiseCopies(economy);

        if (economy.Souls <= 0)
            return;

        var origin = _transform.GetMoverCoordinates(body);
        DropEquipment(body, origin);

        var configuration = _prototypes.Index(role.JauntPolymorph).Configuration with
        {
            Entity = role.JauntEntity,
            Duration = role.RebirthDuration,
            TransferDamage = false,
            RevertOnDeath = false,
            RevertOnCrit = false,
            IgnoreAllowRepeatedMorphs = true,
            Cooldown = TimeSpan.Zero,
        };

        if (_polymorph.PolymorphEntity(body, configuration) is not { } spirit)
            return;

        PlayCue(origin, role);
        var phase = Comp<ADTDevilPhaseComponent>(spirit);
        phase.Origin = origin;
        phase.Rebirth = true;
        economy.Souls--;
        SyncResources(spirit, economy);
    }

    private void FinishRebirth(EntityUid previous, ADTDevilEconomyComponent economy, ADTDevilRoleComponent role)
    {
        if (!_minds.TryGetMind(previous, out var mind, out var mindData))
            return;

        var coordinates = _transform.GetMoverCoordinates(previous);
        var candidates = new List<(EntityUid Body, EntProtoId Prototype, HumanoidProfileComponent Appearance)>();
        var query = EntityQueryEnumerator<HumanoidProfileComponent, MobStateComponent>();
        while (query.MoveNext(out var candidate, out var humanoid, out var state))
        {
            if (!_mobState.IsAlive(candidate, state)
                || !_minds.TryGetMind(candidate, out var crewMind, out _)
                || !_jobs.MindTryGetJob(crewMind, out _)
                || !TryGetDisguiseForm(previous, candidate, out var prototype, out _))
            {
                continue;
            }

            candidates.Add((candidate, prototype, humanoid));
        }

        EntityUid body;
        if (candidates.Count > 0)
        {
            var form = _random.Pick(candidates);
            body = SpawnDisguise(form.Body, form.Prototype, form.Appearance, coordinates);
            CopyDisguiseClothing(form.Body, body, economy, role);
        }
        else
        {
            body = SpawnAtPosition(role.RebirthFallback, coordinates);
            _meta.SetEntityName(body, Name(previous));
        }

        if (TryComp<DamageableComponent>(body, out var health))
            _damage.SetDamage((body, health), new DamageSpecifier());

        _minds.TransferTo(mind, body, ghostCheckOverride: true, mind: mindData);
        QueueDel(previous);
    }

    private void OnSight(Entity<ADTDevilStatusComponent> ent, ref ADTDevilSightActionEvent args)
    {
        if (args.Handled || GetEconomy(ent) is not { } economy)
            return;

        economy.SpiritSight = !economy.SpiritSight;
        _actions.SetToggled(args.Action.Owner, economy.SpiritSight);
        _popup.PopupEntity(Loc.GetString(economy.SpiritSight ? "adt-devil-sight-on" : "adt-devil-sight-off"), ent, ent);
        _nextSpiritRefresh = TimeSpan.Zero;
        args.Handled = true;
    }

    private void OnHearing(Entity<ADTDevilStatusComponent> ent, ref ADTDevilHearingActionEvent args)
    {
        if (args.Handled || GetEconomy(ent) is not { } economy)
            return;

        economy.SpiritHearing = !economy.SpiritHearing;
        _actions.SetToggled(args.Action.Owner, economy.SpiritHearing);
        _popup.PopupEntity(Loc.GetString(economy.SpiritHearing ? "adt-devil-hearing-on" : "adt-devil-hearing-off"), ent, ent);
        args.Handled = true;
    }

    public void RelayDeadChat(EntityUid spirit, string message, string wrapped)
    {
        if (!HasComp<GhostComponent>(spirit))
            return;

        var query = EntityQueryEnumerator<ActorComponent>();
        while (query.MoveNext(out var body, out var actor))
        {
            if (!TryGetDevil(body, out var economy, out var role) || !economy.SpiritHearing || !CanSenseSpirits(body))
                continue;

            if (_transform.InRange(body, spirit, role.SpiritRange))
                _chatManager.ChatMessageToOne(ChatChannel.Server, message, wrapped, default, false, actor.PlayerSession.Channel);
        }
    }

    private bool CanSenseSpirits(EntityUid body)
    {
        return HasComp<ADTDevilPhaseComponent>(body) || _mobState.IsAlive(body);
    }

    private void UpdateSpirits(TimeSpan now)
    {
        if (now < _nextSpiritRefresh)
            return;

        _nextSpiritRefresh = now + SpiritRefreshDelay;
        var updated = new HashSet<ICommonSession>();
        var devils = EntityQueryEnumerator<ActorComponent>();
        while (devils.MoveNext(out var body, out var actor))
        {
            if (!TryGetDevil(body, out var economy, out var role) || !economy.SpiritSight || !CanSenseSpirits(body))
                continue;

            var session = actor.PlayerSession;
            updated.Add(session);

            if (!_visibleSpirits.TryGetValue(session, out var previous))
            {
                previous = new HashSet<EntityUid>();
                _visibleSpirits[session] = previous;
            }

            var visible = new HashSet<EntityUid>();
            var spirits = EntityQueryEnumerator<GhostComponent>();
            while (spirits.MoveNext(out var spirit, out _))
            {
                if (!_transform.InRange(body, spirit, role.SpiritRange))
                    continue;

                visible.Add(spirit);
                if (!previous.Remove(spirit))
                    _pvs.AddForceSend(spirit, session);
            }

            foreach (var spirit in previous)
            {
                _pvs.RemoveForceSend(spirit, session);
            }

            _visibleSpirits[session] = visible;
        }

        foreach (var session in _visibleSpirits.Keys.Where(session => !updated.Contains(session)).ToArray())
        {
            foreach (var spirit in _visibleSpirits[session])
            {
                _pvs.RemoveForceSend(spirit, session);
            }

            _visibleSpirits.Remove(session);
        }
    }

    private void PlayCue(EntityCoordinates coordinates, ADTDevilRoleComponent role)
    {
        SpawnAtPosition(role.ContractFlare, coordinates);
        _audio.PlayPvs(role.ContractBurnSound, coordinates);
    }

    private bool OnSameGrid(EntityUid first, EntityUid second)
    {
        return Transform(first).GridUid is { } grid && Transform(second).GridUid == grid;
    }
}
