using Content.Server.Administration.Logs;
using Content.Server.Cargo.Systems;
using Content.Shared.ActionBlocker;
using Content.Shared.Actions;
using Content.Shared.ADT.Conjurer;
using Content.Shared.Cargo;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Database;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Maps;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Robust.Server.Audio;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Spawners;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Conjurer;

public sealed partial class ConjurerSystem : EntitySystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IComponentFactory _factory = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private MapSystem _map = default!;
    [Dependency] private PricingSystem _pricing = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private TurfSystem _turf = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private const int MaxPrototypeLength = 128;
    private static readonly TimeSpan MinCooldown = TimeSpan.FromSeconds(0.5);
    private static readonly TimeSpan CatalogSendDelay = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan RequestDelay = TimeSpan.FromSeconds(0.1);

    public override void Initialize()
    {
        base.Initialize();

        InitializeCatalog();

        SubscribeLocalEvent<ConjurerComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<ConjurerComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<ConjurerComponent, ConjurerActionEvent>(OnAction);

        Subs.BuiEvents<ConjurerComponent>(ConjurerUiKey.Key, subs =>
        {
            subs.Event<BoundUIOpenedEvent>(OnUiOpened);
            subs.Event<ConjurerCatalogRequestMessage>(OnCatalogRequest);
            subs.Event<ConjurerSpawnMessage>(OnSpawnMessage);
        });

        SubscribeLocalEvent<ConjuredComponent, ComponentShutdown>(OnConjuredShutdown);
        SubscribeLocalEvent<ConjuredComponent, PriceCalculationEvent>(OnConjuredPrice);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        UpdateCatalogJobs();
    }

    private void OnMapInit(Entity<ConjurerComponent> ent, ref MapInitEvent args)
    {
        _actions.AddAction(ent, ref ent.Comp.ActionEntity, ent.Comp.Action);
        _ui.SetUi(ent.Owner, ConjurerUiKey.Key, new InterfaceData("ConjurerBoundUserInterface", -1f));
        TryGetCatalog(ent, out _);
    }

    private void OnShutdown(Entity<ConjurerComponent> ent, ref ComponentShutdown args)
    {
        _actions.RemoveAction(ent.Owner, ent.Comp.ActionEntity);
        _ui.CloseUi(ent.Owner, ConjurerUiKey.Key);

        foreach (var spawned in ent.Comp.Spawned)
        {
            if (TerminatingOrDeleted(spawned))
                continue;

            if (ent.Comp.DeleteOnRemove)
                QueueDel(spawned);
            else if (TryComp<ConjuredComponent>(spawned, out var conjured))
                conjured.Conjurer = null;
        }

        ent.Comp.Spawned.Clear();
        ForgetCatalog(ent);
    }

    private void OnAction(Entity<ConjurerComponent> ent, ref ConjurerActionEvent args)
    {
        if (args.Handled || args.Performer != ent.Owner)
            return;

        args.Handled = true;
        _ui.TryToggleUi(ent.Owner, ConjurerUiKey.Key, ent.Owner);
    }

    private void OnUiOpened(Entity<ConjurerComponent> ent, ref BoundUIOpenedEvent args)
    {
        if (args.Actor != ent.Owner)
        {
            _ui.CloseUi(ent.Owner, ConjurerUiKey.Key, args.Actor);
            return;
        }

        UpdateUi(ent);
    }

    private void OnCatalogRequest(Entity<ConjurerComponent> ent, ref ConjurerCatalogRequestMessage args)
    {
        if (args.Actor != ent.Owner || _timing.CurTime < ent.Comp.NextCatalogSend)
            return;

        ent.Comp.NextCatalogSend = _timing.CurTime + CatalogSendDelay;

        if (TryGetCatalog(ent, out var catalog, true))
            SendCatalog(ent, catalog);

        UpdateUi(ent);
    }

    private void SendCatalog(Entity<ConjurerComponent> ent, ConjurerCatalog catalog)
    {
        if (catalog.NetEntries == null || catalog.NetCost != ent.Comp.Cost || !catalog.NetMultiplier.Equals(ent.Comp.PriceCostMultiplier))
        {
            var entries = new List<ConjurerCatalogEntry>(catalog.Items.Count);
            foreach (var (id, item) in catalog.Items)
            {
                entries.Add(new ConjurerCatalogEntry(id, item.Info.IsItem, GetCost(ent.Comp, item), item.Groups));
            }

            catalog.NetEntries = entries;
            catalog.NetCost = ent.Comp.Cost;
            catalog.NetMultiplier = ent.Comp.PriceCostMultiplier;
        }

        _ui.ServerSendUiMessage(ent.Owner, ConjurerUiKey.Key, new ConjurerCatalogMessage(catalog.NetEntries), ent.Owner);
    }

    private void OnSpawnMessage(Entity<ConjurerComponent> ent, ref ConjurerSpawnMessage args)
    {
        if (args.Actor != ent.Owner || _timing.CurTime < ent.Comp.NextRequest)
            return;

        ent.Comp.NextRequest = _timing.CurTime + RequestDelay;

        if (!IsValidPrototypeId(args.Prototype) || !Enum.IsDefined(args.Mode))
            return;

        if (!TryConjure(ent, args.Prototype, args.Mode, out var reason))
            _popup.PopupEntity(Loc.GetString(reason), ent.Owner, ent.Owner);

        UpdateUi(ent);
    }

    private static bool IsValidPrototypeId(string? id)
    {
        if (string.IsNullOrEmpty(id) || id.Length > MaxPrototypeLength)
            return false;

        foreach (var c in id)
        {
            if (!char.IsAsciiLetterOrDigit(c) && c != '_' && c != '-' && c != '.')
                return false;
        }

        return true;
    }

    public bool TryConjure(Entity<ConjurerComponent> ent, string prototype, ConjurerSpawnMode mode, out string reason)
    {
        var user = ent.Owner;
        var comp = ent.Comp;
        reason = "conjurer-fail-generic";

        if (mode == ConjurerSpawnMode.Hand && !comp.AllowHands || mode == ConjurerSpawnMode.Nearby && !comp.AllowNearby)
        {
            reason = "conjurer-fail-mode";
            return false;
        }

        if (_timing.CurTime < comp.NextSpawn)
        {
            reason = "conjurer-fail-cooldown";
            return false;
        }

        if (!_actionBlocker.CanInteract(user, null) || _container.IsEntityOrParentInContainer(user))
        {
            reason = "conjurer-fail-cannot";
            return false;
        }

        if (!TryGetCatalog(ent, out var catalog))
        {
            reason = "conjurer-fail-loading";
            return false;
        }

        if (!catalog.Items.TryGetValue(prototype, out var item))
        {
            Log.Warning($"{ToPrettyString(user)} tried to conjure {prototype} which is not in their catalog.");
            comp.NextSpawn = _timing.CurTime + MinCooldown;
            reason = "conjurer-fail-forbidden";
            return false;
        }

        if (!CheckLimits(comp, prototype, out reason) || !CheckGroups(comp, catalog, item, out reason))
            return false;

        if (mode == ConjurerSpawnMode.Hand && (!item.Info.IsItem || !HasComp<HandsComponent>(user)))
        {
            reason = "conjurer-fail-hands";
            return false;
        }

        if (!TryGetSpawnCoordinates(user, comp, mode, out var coords))
        {
            reason = "conjurer-fail-space";
            return false;
        }

        if (!TryPay(ent, prototype, item))
        {
            reason = "conjurer-fail-payment";
            return false;
        }

        comp.NextSpawn = _timing.CurTime + (comp.Cooldown > MinCooldown ? comp.Cooldown : MinCooldown);
        comp.SpawnedTotal++;

        foreach (var index in item.Groups)
        {
            if (index >= comp.Groups.Count)
                continue;

            var group = comp.Groups[index];
            var progress = GetGroupProgress(comp, group);
            progress.Total++;
            progress.NextSpawn = _timing.CurTime + group.Cooldown;
        }

        var spawned = SpawnAtPosition(prototype, coords.Value);
        var conjured = EnsureComp<ConjuredComponent>(spawned);
        conjured.Conjurer = user;
        conjured.Worthless = comp.Worthless;
        comp.Spawned.Add(spawned);

        if (comp.Lifetime is { } lifetime)
            EnsureComp<TimedDespawnComponent>(spawned).Lifetime = (float) lifetime.TotalSeconds;

        if (mode == ConjurerSpawnMode.Hand)
            _hands.TryPickupAnyHand(user, spawned);

        if (comp.Effect is { } effect)
            SpawnAtPosition(effect, coords.Value);

        _audio.PlayPvs(comp.Sound, coords.Value);

        _adminLog.Add(LogType.EntitySpawn,
            LogImpact.Medium,
            $"{ToPrettyString(user):user} conjured {ToPrettyString(spawned):entity} with mode {mode}");

        reason = string.Empty;
        return true;
    }

    private bool CheckLimits(ConjurerComponent comp, string prototype, out string reason)
    {
        reason = string.Empty;
        comp.Spawned.RemoveAll(uid => TerminatingOrDeleted(uid));

        if (comp.MaxTotal is { } maxTotal && comp.SpawnedTotal >= maxTotal)
        {
            reason = "conjurer-fail-total";
            return false;
        }

        if (comp.MaxAlive is { } maxAlive && comp.Spawned.Count >= maxAlive)
        {
            reason = "conjurer-fail-alive";
            return false;
        }

        if (comp.MaxPerPrototype is { } maxPer)
        {
            var count = 0;
            foreach (var spawned in comp.Spawned)
            {
                if (MetaData(spawned).EntityPrototype?.ID == prototype)
                    count++;
            }

            if (count >= maxPer)
            {
                reason = "conjurer-fail-prototype";
                return false;
            }
        }

        return true;
    }

    private bool CheckGroups(ConjurerComponent comp, ConjurerCatalog catalog, ConjurerCatalogItem item, out string reason)
    {
        reason = string.Empty;

        foreach (var index in item.Groups)
        {
            if (index >= comp.Groups.Count)
                continue;

            var group = comp.Groups[index];
            var progress = GetGroupProgress(comp, group);

            if (_timing.CurTime < progress.NextSpawn)
            {
                reason = "conjurer-fail-group-cooldown";
                return false;
            }

            if (group.MaxTotal is { } maxTotal && progress.Total >= maxTotal)
            {
                reason = "conjurer-fail-group-total";
                return false;
            }

            if (group.MaxAlive is { } maxAlive && CountGroupAlive(comp, catalog, index) >= maxAlive)
            {
                reason = "conjurer-fail-group-alive";
                return false;
            }
        }

        return true;
    }

    private int CountGroupAlive(ConjurerComponent comp, ConjurerCatalog catalog, int index)
    {
        var count = 0;
        foreach (var spawned in comp.Spawned)
        {
            if (MetaData(spawned).EntityPrototype is not { } proto || !catalog.Items.TryGetValue(proto.ID, out var item))
                continue;

            if (Array.IndexOf(item.Groups, index) >= 0)
                count++;
        }

        return count;
    }

    private static ConjurerGroupProgress GetGroupProgress(ConjurerComponent comp, ConjurerLimitGroup group)
    {
        if (!comp.GroupProgress.TryGetValue(group.Id, out var progress))
        {
            progress = new ConjurerGroupProgress();
            comp.GroupProgress[group.Id] = progress;
        }

        return progress;
    }

    private bool TryGetSpawnCoordinates(
        EntityUid user,
        ConjurerComponent comp,
        ConjurerSpawnMode mode,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out EntityCoordinates? coords)
    {
        var origin = _transform.GetMoverCoordinates(user);
        coords = origin;

        if (mode == ConjurerSpawnMode.Hand)
            return true;

        if (_transform.GetGrid(origin) is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
            return true;

        var center = _map.TileIndicesFor(gridUid, grid, origin);
        var radius = Math.Clamp(comp.Radius, 0f, 5f);
        var range = (int) MathF.Ceiling(radius);
        var candidates = new List<EntityCoordinates>();

        for (var x = -range; x <= range; x++)
        {
            for (var y = -range; y <= range; y++)
            {
                if (x * x + y * y > radius * radius)
                    continue;

                var indices = center + new Vector2i(x, y);
                var tile = _map.GetTileRef(gridUid, grid, indices);
                if (tile.Tile.IsEmpty)
                    continue;

                if (_turf.IsTileBlocked(tile, CollisionGroup.Impassable | CollisionGroup.MobLayer))
                    continue;

                var tileCoords = _map.GridTileToLocal(gridUid, grid, indices);
                if (!_interaction.InRangeUnobstructed(user, tileCoords, radius + 1f))
                    continue;

                candidates.Add(tileCoords);
            }
        }

        if (candidates.Count == 0)
        {
            coords = null;
            return false;
        }

        coords = _random.Pick(candidates);
        return true;
    }

    private FixedPoint2 GetCost(ConjurerComponent comp, ConjurerCatalogItem item)
    {
        var cost = comp.Cost + FixedPoint2.New(item.Info.Price * comp.PriceCostMultiplier);
        return cost > FixedPoint2.Zero ? cost : FixedPoint2.Zero;
    }

    private bool TryPay(Entity<ConjurerComponent> ent, string prototype, ConjurerCatalogItem item)
    {
        var cost = GetCost(ent.Comp, item);
        if (cost <= FixedPoint2.Zero)
            return true;

        if (ent.Comp.Currency is not { } currency)
            return false;

        var ev = new ConjurerPaymentAttemptEvent(ent.Owner, prototype, currency, cost);
        RaiseLocalEvent(ent.Owner, ref ev);
        return ev.Handled && ev.Paid;
    }

    private void UpdateUi(Entity<ConjurerComponent> ent)
    {
        if (!_ui.IsUiOpen(ent.Owner, ConjurerUiKey.Key))
            return;

        ent.Comp.Spawned.RemoveAll(uid => TerminatingOrDeleted(uid));

        TryGetCatalog(ent, out var catalog);
        var groups = new List<ConjurerGroupState>(ent.Comp.Groups.Count);
        for (var i = 0; i < ent.Comp.Groups.Count; i++)
        {
            var group = ent.Comp.Groups[i];
            var progress = GetGroupProgress(ent.Comp, group);
            var alive = catalog == null ? 0 : CountGroupAlive(ent.Comp, catalog, i);
            groups.Add(new ConjurerGroupState(group.Id, alive, group.MaxAlive, progress.Total, group.MaxTotal, progress.NextSpawn));
        }

        var state = new ConjurerBoundUserInterfaceState(
            ent.Comp.AllowHands,
            ent.Comp.AllowNearby,
            ent.Comp.Spawned.Count,
            ent.Comp.MaxAlive,
            ent.Comp.SpawnedTotal,
            ent.Comp.MaxTotal,
            ent.Comp.NextSpawn,
            ent.Comp.Currency,
            groups);

        _ui.SetUiState(ent.Owner, ConjurerUiKey.Key, state);
    }

    private void OnConjuredShutdown(Entity<ConjuredComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.Conjurer is not { } conjurer || !TryComp<ConjurerComponent>(conjurer, out var comp))
            return;

        comp.Spawned.Remove(ent.Owner);

        if (!TerminatingOrDeleted(conjurer))
            UpdateUi((conjurer, comp));
    }

    private void OnConjuredPrice(Entity<ConjuredComponent> ent, ref PriceCalculationEvent args)
    {
        if (!ent.Comp.Worthless)
            return;

        args.Price = 0;
        args.Handled = true;
    }
}
