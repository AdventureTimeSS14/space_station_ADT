using System.Linq;
using Content.Server.Chat.Managers;
using Content.Server.Polymorph.Systems;
using Content.Shared.ADT.Devil;
using Content.Shared.Chat;
using Content.Shared.Ghost.Components;
using Content.Shared.Interaction.Events;
using Content.Shared.Maps;
using Content.Shared.Mobs;
using Content.Shared.Physics;
using Content.Shared.Polymorph;
using Content.Shared.Popups;
using Robust.Server.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Devil;

public sealed partial class ADTDevilSystem
{
    [Dependency] private IPrototypeManager _devilPrototypes = default!;
    [Dependency] private PolymorphSystem _polymorph = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private TurfSystem _turf = default!;
    [Dependency] private PvsOverrideSystem _pvs = default!;
    [Dependency] private IChatManager _devilChat = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    private readonly Dictionary<ICommonSession, HashSet<EntityUid>> _visibleSpirits = new();
    private TimeSpan _nextSpiritRefresh;
    private static readonly ProtoId<PolymorphPrototype> WizardJaunt = "Jaunt";
    private static readonly EntProtoId DevilJaunt = "ADTDevilJaunt";

    private void InitializeAbilities()
    {
        SubscribeLocalEvent<ADTDevilStatusComponent, ADTDevilPhaseActionEvent>(OnPhase);
        SubscribeLocalEvent<ADTDevilStatusComponent, ADTDevilSightActionEvent>(OnSight);
        SubscribeLocalEvent<ADTDevilStatusComponent, ADTDevilHearingActionEvent>(OnHearing);
        SubscribeLocalEvent<ADTDevilStatusComponent, ADTDevilDisguiseActionEvent>(OnDisguise);
        SubscribeLocalEvent<ADTDevilStatusComponent, MobStateChangedEvent>(OnDevilMobStateChanged);
        SubscribeLocalEvent<ADTDevilPhaseComponent, BeforePolymorphRevertEvent>(OnPhaseReverting);
        SubscribeLocalEvent<ADTDevilPhaseComponent, PolymorphedEvent>(OnPhaseReverted);
        SubscribeLocalEvent<ADTDevilPhaseComponent, InteractionAttemptEvent>(OnPhaseInteraction);
        SubscribeLocalEvent<ADTDevilPhaseComponent, GettingInteractedWithAttemptEvent>(OnPhaseTargeted);
    }

    private static void OnPhaseInteraction(Entity<ADTDevilPhaseComponent> ent, ref InteractionAttemptEvent args)
    {
        args.Cancelled = true;
    }

    private static void OnPhaseTargeted(Entity<ADTDevilPhaseComponent> ent, ref GettingInteractedWithAttemptEvent args)
    {
        args.Cancelled = true;
    }

    private void OnPhase(Entity<ADTDevilStatusComponent> ent, ref ADTDevilPhaseActionEvent args)
    {
        if (GetEconomy(ent) is not { } economy || economy.PhaseReadyAt > _timing.CurTime ||
            !_mobState.IsAlive(ent) || Transform(ent).GridUid == null)
            return;

        var origin = _transform.GetMoverCoordinates(ent);
        var configuration = _devilPrototypes.Index(WizardJaunt).Configuration with
        {
            Entity = DevilJaunt,
            Duration = (int) Math.Min(3L + economy.Souls, int.MaxValue),
            RevertOnCrit = false,
            RevertOnDeath = false,
            TransferDamage = false,
        };
        if (_polymorph.PolymorphEntity(ent, configuration) is not { } spirit)
            return;

        PlayDevilCue(origin);
        Comp<ADTDevilPhaseComponent>(spirit).Origin = origin;
        economy.PhaseStartedAt = _timing.CurTime;
        economy.PhaseReadyAt = economy.PhaseStartedAt + TimeSpan.FromSeconds(50d + economy.Souls);
        SyncAbilityCooldowns(ent.Comp, economy);
        args.Handled = true;
    }

    private void OnPhaseReverting(Entity<ADTDevilPhaseComponent> ent, ref BeforePolymorphRevertEvent args)
    {
        if (TerminatingOrDeleted(ent))
            return;

        var destination = FindPhaseDestination(ent, ent.Comp.Origin);
        if (destination is { } position)
            _transform.SetCoordinates(ent, position);
    }

    private EntityCoordinates? FindPhaseDestination(EntityUid body, EntityCoordinates origin)
    {
        var current = _transform.GetMoverCoordinates(body);
        var grid = Transform(body).GridUid ?? _transform.GetGrid(origin);
        return FindPhaseTile(grid, current) ?? FindPhaseTile(_transform.GetGrid(origin), origin);
    }

    private EntityCoordinates? FindPhaseTile(EntityUid? grid, EntityCoordinates position)
    {
        if (!TryComp<MapGridComponent>(grid, out var mapGrid))
            return null;

        var gridUid = grid.Value;
        if (_map.TryGetTileRef(gridUid, mapGrid, position, out var currentTile) && IsPhaseTileFree(currentTile))
            return _turf.GetTileCenter(currentTile);

        var index = _map.CoordinatesToTile(gridUid, mapGrid, position);
        TileRef? closest = null;
        var best = float.MaxValue;
        foreach (var tile in _map.GetAllTiles(gridUid, mapGrid))
        {
            var delta = tile.GridIndices - index;
            var distance = (float) delta.X * delta.X + (float) delta.Y * delta.Y;
            if (distance >= best || !IsPhaseTileFree(tile))
                continue;

            closest = tile;
            best = distance;
        }

        return closest is { } tileRef ? _turf.GetTileCenter(tileRef) : null;
    }

    private bool IsPhaseTileFree(TileRef tile)
    {
        return !tile.Tile.IsEmpty && !_turf.IsTileBlocked(tile, CollisionGroup.MobMask);
    }

    private void OnSight(Entity<ADTDevilStatusComponent> ent, ref ADTDevilSightActionEvent args)
    {
        if (GetEconomy(ent) is not { } economy)
            return;

        economy.SpiritSight = !economy.SpiritSight;
        _actions.SetToggled(args.Action.Owner, economy.SpiritSight);
        _popup.PopupEntity(Loc.GetString(economy.SpiritSight ? "adt-devil-sight-on" : "adt-devil-sight-off"), ent, ent);
        _nextSpiritRefresh = TimeSpan.Zero;
        args.Handled = true;
    }

    private void OnHearing(Entity<ADTDevilStatusComponent> ent, ref ADTDevilHearingActionEvent args)
    {
        if (GetEconomy(ent) is not { } economy)
            return;

        economy.SpiritHearing = !economy.SpiritHearing;
        _actions.SetToggled(args.Action.Owner, economy.SpiritHearing);
        _popup.PopupEntity(Loc.GetString(economy.SpiritHearing ? "adt-devil-hearing-on" : "adt-devil-hearing-off"), ent, ent);
        args.Handled = true;
    }

    public void RelayNearbyDeadChat(EntityUid spirit, string message, string wrapped)
    {
        if (!HasComp<GhostComponent>(spirit))
            return;

        var query = EntityQueryEnumerator<ActorComponent>();
        while (query.MoveNext(out var body, out var actor))
        {
            if (body != spirit && !HasComp<GhostComponent>(body) && GetEconomy(body)?.SpiritHearing == true &&
                CanSenseSpirits(body) && SpiritInRange(body, spirit))
                _devilChat.ChatMessageToOne(ChatChannel.Server, message, wrapped, default, false, actor.PlayerSession.Channel);
        }
    }

    private bool CanSenseSpirits(EntityUid body) =>
        HasComp<ADTDevilPhaseComponent>(body) || _mobState.IsAlive(body);

    private bool SpiritInRange(EntityUid first, EntityUid second)
    {
        return Transform(first).Coordinates.TryDistance(EntityManager, Transform(second).Coordinates, out var distance) &&
            distance <= 2f;
    }

    private void UpdateAbilities(TimeSpan now)
    {
        if (now < _nextSpiritRefresh)
            return;

        _nextSpiritRefresh = now + TimeSpan.FromSeconds(0.2);
        var updated = new HashSet<ICommonSession>();
        var devils = EntityQueryEnumerator<ActorComponent>();
        while (devils.MoveNext(out var body, out var actor))
        {
            if (GetEconomy(body)?.SpiritSight != true || !CanSenseSpirits(body))
                continue;

            var session = actor.PlayerSession;
            updated.Add(session);
            if (!_visibleSpirits.TryGetValue(session, out var previous))
                _visibleSpirits.Add(session, previous = new HashSet<EntityUid>());

            var visible = new HashSet<EntityUid>();
            var spirits = EntityQueryEnumerator<GhostComponent>();
            while (spirits.MoveNext(out var spirit, out _))
            {
                if (!SpiritInRange(body, spirit))
                    continue;

                visible.Add(spirit);
                if (!previous.Remove(spirit))
                    _pvs.AddForceSend(spirit, session);
            }

            foreach (var spirit in previous)
                _pvs.RemoveForceSend(spirit, session);
            _visibleSpirits[session] = visible;
        }

        foreach (var session in _visibleSpirits.Keys.Where(session => !updated.Contains(session)).ToArray())
        {
            foreach (var spirit in _visibleSpirits[session])
                _pvs.RemoveForceSend(spirit, session);
            _visibleSpirits.Remove(session);
        }
    }

    private void OnDevilMobStateChanged(Entity<ADTDevilStatusComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead || GetEconomy(ent) is not { } economy)
            return;

        if (economy.Souls > 0)
            economy.RebirthPending = true;
        else
            ClearDisguiseCopies(economy);
    }
}
