using System.Numerics;
using Content.Server.Administration.Logs;
using Content.Server.Chat.Managers;
using Content.Server.Power.Components;
using Content.Server.Power.EntitySystems;
using Content.Server.Power.NodeGroups;
using Content.Server.Research.Systems;
using Content.Server.Station.Systems;
using Content.Shared.ADT.Construction;
using Content.Shared.ADT.Construction.Events;
using Content.Shared.ADT.Research;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Database;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Content.Shared.Power;
using Content.Shared.Research.Components;
using Content.Shared.Stacks;
using Content.Shared.UserInterface;
using Content.Shared.Wires;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Research;

public sealed partial class ExperimentorSystem : EntitySystem
{
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IAdminLogManager _adminLogger = default!;
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedTransformSystem _xform = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedStackSystem _stack = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private SharedWiresSystem _wires = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private ItemSlotsSystem _slots = default!;
    [Dependency] private PowerReceiverSystem _power = default!;
    [Dependency] private BatterySystem _battery = default!;
    [Dependency] private ResearchSystem _research = default!;

    private const string Slot = ExperimentorComponent.Slot;
    private bool _connectionsDirty;

    public override void Initialize()
    {
        base.Initialize();
        InitializeEffects();
        Subs.BuiEvents<ExperimentorComponent>(ExperimentorUiKey.Key, subs =>
        {
            subs.Event<BoundUIOpenedEvent>(OnOpen);
            subs.Event<ExperimentorMessage>(OnAction);
            subs.Event<ExperimentorTakeCopyMessage>(OnTakeCopy);
            subs.Event<ExperimentorEjectMessage>(OnEject);
        });
        SubscribeLocalEvent<ExperimentorComponent, MapInitEvent>(OnMapInit, after: [typeof(ResearchSystem)]);
        SubscribeLocalEvent<ExperimentorComponent, AnchorStateChangedEvent>(OnAnchorChanged, after: [typeof(ResearchSystem)]);
        SubscribeLocalEvent<ResearchClientComponent, EntityUnpausedEvent>(OnClientUnpaused);
        SubscribeLocalEvent<ResearchServerComponent, MapInitEvent>(OnServerChanged, after: [typeof(ResearchSystem)]);
        SubscribeLocalEvent<ResearchServerComponent, EntityUnpausedEvent>(OnServerChanged);
        SubscribeLocalEvent<ResearchServerComponent, ComponentRemove>(OnServerChanged);
        SubscribeLocalEvent<ResearchServerComponent, AnchorStateChangedEvent>(OnServerChanged, after: [typeof(ResearchSystem)]);
        SubscribeLocalEvent<ResearchServerComponent, PowerChangedEvent>(OnServerChanged);
        SubscribeLocalEvent<StationGridAddedEvent>(_ => _connectionsDirty = true);
        SubscribeLocalEvent<StationGridRemovedEvent>(_ => _connectionsDirty = true);
        SubscribeLocalEvent<ExperimentorComponent, ItemSlotInsertAttemptEvent>(OnInsertAttempt);
        SubscribeLocalEvent<ExperimentorComponent, InteractUsingEvent>(OnInteractUsing, after: [typeof(ItemSlotsSystem)]);
        SubscribeLocalEvent<ExperimentorComponent, EntInsertedIntoContainerMessage>(OnInsert);
        SubscribeLocalEvent<ExperimentorComponent, EntRemovedFromContainerMessage>(OnRemove);
        SubscribeLocalEvent<ExperimentorComponent, RefreshPartsEvent>(OnRefreshParts);
        SubscribeLocalEvent<ExperimentorComponent, ExaminedEvent>(OnExamine);
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(OnPrototypesReloaded);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        var now = _timing.CurTime;
        var refresh = _connectionsDirty;
        _connectionsDirty = false;

        var query = EntityQueryEnumerator<ExperimentorComponent>();
        while (query.MoveNext(out var uid, out var machine))
        {
            UpdateWarnings((uid, machine));
            if (machine.AnimationEnd <= now)
            {
                machine.AnimationEnd = null;
                _appearance.SetData(uid, ExperimentorVisuals.Status, ExperimentorStatus.Idle);
            }
            if (refresh)
                RefreshConnection((uid, machine));
        }
    }

    private void OnRefreshParts(Entity<ExperimentorComponent> ent, ref RefreshPartsEvent args)
    {
        var servoTier = args.GetPartRating(MachinePartIds.Servo);
        var lasers = 2 * args.GetPartRating(MachinePartIds.MicroLaser);
        ent.Comp.Cooldown = TimeSpan.FromSeconds(ExperimentorComponent.BaseCooldownSeconds - 2 * (servoTier - 1));
        ent.Comp.PartReduction = (int) (2 * args.GetPartRating(MachinePartIds.ScanningModule) + lasers);
        UpdateUi(ent);
    }

    private void OnExamine(Entity<ExperimentorComponent> ent, ref ExaminedEvent args)
    {
        if (args.IsInDetailsRange)
            args.PushMarkup(Loc.GetString("adt-experimentor-examine", ("reduction", ent.Comp.Reduction),
                ("seconds", ent.Comp.Cooldown.TotalSeconds)));
    }

    private bool CanOperate(EntityUid machine) => _power.IsPowered(machine) && !_wires.IsPanelOpen(machine);

    private void OnInsertAttempt(Entity<ExperimentorComponent> ent, ref ItemSlotInsertAttemptEvent args)
    {
        if (args.Cancelled || args.Slot.ID != Slot)
            return;

        args.Cancelled = !CanOperate(ent) || InsertionError(args.Item, ent.Comp.CloneNext) != null;
    }

    private void OnInteractUsing(Entity<ExperimentorComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !CanOperate(ent) || _slots.GetItemOrNull(ent.Owner, Slot) != null)
            return;

        if (InsertionError(args.Used, ent.Comp.CloneNext) is { } reason)
            _popup.PopupEntity(Loc.GetString(reason), ent.Owner, args.User);
    }

    private void OnInsert(Entity<ExperimentorComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID != Slot)
            return;

        if (ent.Comp.CloneNext && InsertionError(args.Entity, true) == null)
        {
            ent.Comp.CloneNext = false;
            ent.Comp.Copies = ent.Comp.Reduction;
            _popup.PopupEntity(Loc.GetString("adt-experimentor-cloning"), ent.Owner);
        }
        Animate(ent, ExperimentorStatus.Loading, TimeSpan.FromSeconds(0.7));
        UpdateUi(ent);
    }

    private void OnRemove(Entity<ExperimentorComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID != Slot || TerminatingOrDeleted(ent))
            return;
        ent.Comp.Copies = 0;
        Animate(ent, ExperimentorStatus.Unloading, TimeSpan.FromSeconds(0.8));
        UpdateUi(ent);
    }

    private void Animate(Entity<ExperimentorComponent> ent, ExperimentorStatus status, TimeSpan duration)
    {
        ent.Comp.AnimationEnd = _timing.CurTime + duration;
        _appearance.SetData(ent, ExperimentorVisuals.Status, status);
    }

    private ExperimentType GetReaction(ExperimentorComponent machine, string sampleId)
    {
        if (machine.Reactions.TryGetValue(sampleId, out var type))
            return type;

        type = (ExperimentType) _random.Next((int) ExperimentType.Discover);
        machine.Reactions.Add(sampleId, type);
        return type;
    }

    private void OnServerChanged<T>(Entity<ResearchServerComponent> ent, ref T args) => _connectionsDirty = true;

    private void OnClientUnpaused(Entity<ResearchClientComponent> ent, ref EntityUnpausedEvent args)
    {
        if (HasComp<ExperimentorComponent>(ent))
            _connectionsDirty = true;
    }

    private void OnMapInit(Entity<ExperimentorComponent> ent, ref MapInitEvent args) => RefreshConnection(ent);

    private void OnAnchorChanged(Entity<ExperimentorComponent> ent, ref AnchorStateChangedEvent args) => RefreshConnection(ent);

    private void OnOpen(Entity<ExperimentorComponent> ent, ref BoundUIOpenedEvent args) => RefreshConnection(ent);

    private void UpdateUi(Entity<ExperimentorComponent> ent)
    {
        if (!_ui.IsUiOpen(ent.Owner, ExperimentorUiKey.Key))
            return;

        var server = ConnectedServer(ent);
        var item = _slots.GetItemOrNull(ent.Owner, Slot);
        Origin? origin = null;
        var points = 0;
        if (item is { } sample)
        {
            origin = GetOrigin(sample, out var sampleId);
            if (server is { } id && (!TryComp<ExperimentorHistoryComponent>(id, out var history) ||
                                     !history.Researched.Contains(sampleId)))
                points = origin?.Points ?? 0;
        }
        _ui.SetUiState(ent.Owner, ExperimentorUiKey.Key, new ExperimentorState(GetNetEntity(item),
            server != null, ent.Comp.ReadyAt, ent.Comp.CloneNext, ent.Comp.Copies, ent.Comp.Reduction,
            points, origin is { } data ? ProtoMan.Index(data.Discipline).Name : null, origin?.Tier ?? 0,
            item is { } loaded && IsRelic(loaded)));
    }

    private EntityUid? GetRequestedSample(Entity<ExperimentorComponent> ent, NetEntity expected)
    {
        if (!CanOperate(ent) ||
            _slots.GetItemOrNull(ent.Owner, Slot) is not { } item || GetNetEntity(item) != expected ||
            TerminatingOrDeleted(item) || EntityManager.IsQueuedForDeletion(item))
            return null;

        return item;
    }

    private void OnTakeCopy(Entity<ExperimentorComponent> ent, ref ExperimentorTakeCopyMessage msg)
    {
        if (GetRequestedSample(ent, msg.Item) is { } item)
            TakeCopy(ent, item);
    }

    private void OnEject(Entity<ExperimentorComponent> ent, ref ExperimentorEjectMessage msg)
    {
        if (ent.Comp.Copies == 0 && GetRequestedSample(ent, msg.Item) != null)
            EjectOriginal(ent);
    }

    private void OnAction(Entity<ExperimentorComponent> ent, ref ExperimentorMessage msg)
    {
        if (GetRequestedSample(ent, msg.Item) is not { } item)
            return;

        var type = msg.Type;
        var machine = ent.Comp;
        var relic = IsRelic(item);
        if (!Enum.IsDefined(type) || type == ExperimentType.Discover && !relic ||
            machine.Copies > 0 || machine.ReadyAt > _timing.CurTime || ConnectedServer(ent) is not { } server ||
            GetOrigin(item, out var sampleId) is not { } origin)
            return;

        var user = msg.Actor;
        machine.ReadyAt = _timing.CurTime + machine.Cooldown;
        var matched = relic || GetReaction(machine, sampleId) == type;
        _adminLogger.Add(LogType.Action, $"{ToPrettyString(user)} ran {type} at {ToPrettyString(ent.Owner)} on {ToPrettyString(item)} (matched: {matched})");
        ConsumePower(ent, 750);
        LocId? result = "adt-experimentor-failed";
        if (matched)
        {
            Research(ent, server, sampleId, origin);
            result = RunReaction(ent, item, type, user);
        }

        if (HasSample(ent, item))
            result = GlobalReaction(ent, sampleId, user, Risk(ent)) ?? result;
        if (TerminatingOrDeleted(ent))
            return;

        if (result is { } message)
            _popup.PopupEntity(Loc.GetString(message), ent.Owner,
                message == ExplosionWarning ? PopupType.LargeCaution : PopupType.Small);
        Animate(ent, ExperimentorStatus.Working, machine.Cooldown);
        UpdateUi(ent);
    }

    private bool HasSample(Entity<ExperimentorComponent> ent, EntityUid item) =>
        !TerminatingOrDeleted(item) && _slots.GetItemOrNull(ent.Owner, Slot) == item;

    private void ConsumePower(Entity<ExperimentorComponent> ent, float joules)
    {
        if (!TryComp<ApcPowerReceiverComponent>(ent, out var receiver) || receiver.Provider?.Net is not ApcNet net)
            return;
        foreach (var apc in net.Apcs)
        {
            joules += _battery.UseCharge(apc.Owner, joules);
            if (joules <= 0)
                break;
        }
    }

    private EntityCoordinates Output(EntityUid uid)
    {
        var position = Transform(uid).Coordinates;
        var output = position.Offset(Vector2.UnitX);
        return _turf.GetTileRef(output) is { } tile && !_turf.IsSpace(tile) && !_turf.IsTileBlocked(tile, CollisionGroup.Impassable)
            ? output
            : position;
    }

    private void Eject(Entity<ExperimentorComponent> ent)
    {
        if (ent.Comp.Copies == 0)
            EjectOriginal(ent);
        else if (_slots.GetItemOrNull(ent.Owner, Slot) is { } item)
            TakeCopy(ent, item);
    }

    private void TakeCopy(Entity<ExperimentorComponent> ent, EntityUid item)
    {
        if (ent.Comp.Copies <= 0 || Prototype(item) is not { } proto)
            return;

        var copy = SpawnAtPosition(proto.ID, Output(ent));
        if (TryComp<StackComponent>(copy, out var stack))
            _stack.SetCount((copy, stack), 1);
        ent.Comp.Copies--;
        _popup.PopupEntity(Loc.GetString("adt-experimentor-copy"), ent.Owner);
        Animate(ent, ExperimentorStatus.Unloading, TimeSpan.FromSeconds(0.8));
        UpdateUi(ent);
    }

    private void EjectOriginal(Entity<ExperimentorComponent> ent)
    {
        if (_slots.TryEject(ent.Owner, Slot, null, out var ejected))
            _xform.SetCoordinates(ejected.Value, Output(ent));
    }

    private void DestroySample(Entity<ExperimentorComponent> ent)
    {
        if (_slots.TryEject(ent.Owner, Slot, null, out var item))
            QueueDel(item.Value);
    }
}
