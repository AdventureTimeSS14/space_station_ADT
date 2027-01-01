using Content.Shared.Actions;
using Content.Shared.ADT.Holograms;
using Content.Shared.ADT.PAI;
using Content.Shared.ADT.PAI.Components;
using Content.Shared.ADT.PAI.Systems;
using Content.Shared.Clothing.EntitySystems;
using Content.Shared.CombatMode;
using Content.Shared.Damage.Events;
using Content.Shared.Damage.Systems;
using Content.Shared.Emp;
using Content.Shared.Hands.Components;
using Content.Shared.Inventory;
using Content.Shared.Item;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Storage.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.ADT.PAI;

public sealed partial class ADTPaiProjectorSystem : SharedADTPaiProjectorSystem
{
    [Dependency] private ClothingSystem _clothing = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedEyeSystem _eye = default!;
    [Dependency] private SharedItemSystem _item = default!;
    [Dependency] private SharedMoverController _mover = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(0.25);

    private TimeSpan _nextUpdate;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTPaiProjectorComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<ADTPaiProjectorComponent, EntityTerminatingEvent>(OnCardTerminating);
        SubscribeLocalEvent<ADTPaiProjectorComponent, PlayerDetachedEvent>(OnPlayerDetached);
        SubscribeLocalEvent<ADTPaiProjectorComponent, EmpPulseEvent>(OnCardEmp);
        SubscribeLocalEvent<ADTPaiProjectorComponent, ADTPaiToggleHoloformEvent>(OnToggleHoloform);
        SubscribeLocalEvent<ADTPaiProjectorComponent, ADTPaiChooseChassisEvent>(OnChooseChassis);

        SubscribeLocalEvent<ADTPaiHologramComponent, EntityTerminatingEvent>(OnHologramTerminating);
        SubscribeLocalEvent<ADTPaiHologramComponent, EmpPulseEvent>(OnHologramEmp);
        SubscribeLocalEvent<ADTPaiHologramComponent, DamageChangedEvent>(OnHologramDamaged);
        SubscribeLocalEvent<ADTPaiHologramComponent, BeforeStaminaDamageEvent>(OnHologramStamina);

        Subs.BuiEvents<ADTPaiProjectorComponent>(ADTPaiUiKey.Chassis, subs =>
        {
            subs.Event<ADTPaiSelectChassisMessage>(OnSelectChassis);
        });

        InitializeVoice();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + UpdateInterval;

        var query = EntityQueryEnumerator<ADTPaiHologramComponent>();
        while (query.MoveNext(out var uid, out var hologram))
        {
            if (!TryGetProjector((uid, hologram), out var card))
                continue;

            if (IsEnclosed(card))
            {
                Recall(card);
                continue;
            }

            UpdateBeam(card, uid);
            UpdateLeash(card, uid);
            UpdateRelativeGrid(card, uid);
        }
    }

    private void OnMapInit(Entity<ADTPaiProjectorComponent> ent, ref MapInitEvent args)
    {
        _actions.AddAction(ent, ref ent.Comp.ToggleActionEntity, ent.Comp.ToggleAction);
        _actions.AddAction(ent, ref ent.Comp.ChassisActionEntity, ent.Comp.ChassisAction);
        _actions.AddAction(ent, ref ent.Comp.RestActionEntity, ent.Comp.RestAction);
    }

    private void OnCardTerminating(Entity<ADTPaiProjectorComponent> ent, ref EntityTerminatingEvent args)
    {
        Recall(ent);
    }

    private void OnPlayerDetached(Entity<ADTPaiProjectorComponent> ent, ref PlayerDetachedEvent args)
    {
        Recall(ent);
    }

    private void OnCardEmp(Entity<ADTPaiProjectorComponent> ent, ref EmpPulseEvent args)
    {
        args.Affected = true;
        Disrupt(ent);
    }

    private void OnToggleHoloform(Entity<ADTPaiProjectorComponent> ent, ref ADTPaiToggleHoloformEvent args)
    {
        if (args.Handled)
            return;

        if (ent.Comp.Hologram != null)
            Recall(ent);
        else
            TryProject(ent);
    }

    private void OnChooseChassis(Entity<ADTPaiProjectorComponent> ent, ref ADTPaiChooseChassisEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = _ui.TryToggleUi(ent.Owner, ADTPaiUiKey.Chassis, args.Performer);
    }

    private void OnSelectChassis(Entity<ADTPaiProjectorComponent> ent, ref ADTPaiSelectChassisMessage args)
    {
        if (args.Actor != ent.Owner || !_proto.HasIndex(args.Chassis))
            return;

        ent.Comp.Chassis = args.Chassis;
        _ui.CloseUi(ent.Owner, ADTPaiUiKey.Chassis, args.Actor);

        if (TryComp<ADTPaiHologramComponent>(ent.Comp.Hologram, out var hologram))
            SetChassis((ent.Comp.Hologram.Value, hologram), args.Chassis);
    }

    private void OnHologramTerminating(Entity<ADTPaiHologramComponent> ent, ref EntityTerminatingEvent args)
    {
        if (TryGetProjector(ent, out var card))
            Recall(card);
    }

    private void OnHologramEmp(Entity<ADTPaiHologramComponent> ent, ref EmpPulseEvent args)
    {
        if (!TryGetProjector(ent, out var card))
            return;

        args.Affected = true;
        Disrupt(card);
    }

    private void OnHologramStamina(Entity<ADTPaiHologramComponent> ent, ref BeforeStaminaDamageEvent args)
    {
        args.Cancelled = true;

        if (TryGetProjector(ent, out var card) && args.Value >= card.Comp.DisruptStamina)
            Disrupt(card);
    }

    private void OnHologramDamaged(Entity<ADTPaiHologramComponent> ent, ref DamageChangedEvent args)
    {
        if (!args.DamageIncreased || !TryGetProjector(ent, out var card))
            return;

        ent.Comp.LastHit = _timing.CurTime;
        Dirty(ent);

        if (GetDamageFraction(card, ent) < 1f)
            return;

        Disrupt(card);
    }

    protected override void OnForbidden(Entity<ADTPaiProjectorComponent> ent)
    {
        Recall(ent);
    }

    private bool TryProject(Entity<ADTPaiProjectorComponent> ent)
    {
        if (ent.Comp.Hologram != null || !HasComp<ActorComponent>(ent))
            return false;

        if (!ent.Comp.Allowed)
        {
            _popup.PopupEntity(Loc.GetString("adt-pai-holoform-forbidden"), ent, ent);
            return false;
        }

        if (IsEnclosed(ent))
        {
            _popup.PopupEntity(Loc.GetString("adt-pai-holoform-enclosed"), ent, ent);
            return false;
        }

        var uid = Spawn(ent.Comp.HologramPrototype, _transform.GetMoverCoordinates(GetSource(ent)));
        var hologram = EnsureComp<ADTPaiHologramComponent>(uid);
        hologram.Card = ent;
        hologram.Color = ent.Comp.Color;
        hologram.ProjectedAt = _timing.CurTime;

        ent.Comp.Hologram = uid;
        Dirty(ent);

        _metaData.SetEntityName(uid, Name(ent));
        SetChassis((uid, hologram), ent.Comp.Chassis);
        SyncVoice(ent, uid);
        UpdateBeam(ent, uid);

        ent.Comp.AddedMover = !HasComp<InputMoverComponent>(ent);
        EnsureComp<InputMoverComponent>(ent);
        _mover.SetRelay(ent, uid);
        _eye.SetTarget(ent, uid);
        EnsureComp<CombatModeComponent>(ent);

        _actions.SetCooldown(ent.Comp.ToggleActionEntity, ent.Comp.ToggleCooldown);
        _audio.PlayPvs(ent.Comp.ProjectSound, uid);
        return true;
    }

    private void Recall(Entity<ADTPaiProjectorComponent> ent, TimeSpan? cooldown = null)
    {
        if (ent.Comp.Hologram is not { } hologram)
            return;

        var repair = ent.Comp.RepairCooldown * GetDamageFraction(ent, hologram);
        ent.Comp.Hologram = null;

        if (!TerminatingOrDeleted(ent))
        {
            Dirty(ent);
            RemoveCombatMode(ent);
            RemComp<RelayInputMoverComponent>(ent);

            if (ent.Comp.AddedMover)
                RemComp<InputMoverComponent>(ent);

            if (HasComp<EyeComponent>(ent))
                _eye.SetTarget(ent, null);

            var wait = cooldown ?? ent.Comp.ToggleCooldown;
            _actions.SetCooldown(ent.Comp.ToggleActionEntity, repair > wait ? repair : wait);
            _actions.SetToggled(ent.Comp.RestActionEntity, false);
        }

        if (!TerminatingOrDeleted(hologram))
            QueueDel(hologram);
    }

    private void RemoveCombatMode(EntityUid card)
    {
        if (!TryComp<CombatModeComponent>(card, out var combat))
            return;

        var action = combat.CombatToggleActionEntity;
        RemComp<CombatModeComponent>(card);
        QueueDel(action);
    }

    private void Disrupt(Entity<ADTPaiProjectorComponent> ent)
    {
        if (ent.Comp.Hologram == null)
        {
            _actions.SetIfBiggerCooldown(ent.Comp.ToggleActionEntity, ent.Comp.DisruptCooldown);
            return;
        }

        Recall(ent, ent.Comp.DisruptCooldown);
        _popup.PopupEntity(Loc.GetString("adt-pai-holoform-disrupted"), ent, ent, PopupType.MediumCaution);
    }

    private float GetDamageFraction(Entity<ADTPaiProjectorComponent> ent, EntityUid hologram)
    {
        if (TerminatingOrDeleted(hologram))
            return 0f;

        return Math.Clamp(_damageable.GetTotalDamage(hologram).Float() / ent.Comp.Durability, 0f, 1f);
    }

    private void SetChassis(Entity<ADTPaiHologramComponent> ent, ProtoId<ADTPaiChassisPrototype> id)
    {
        var prefix = _proto.Index(id).HeldPrefix;
        ent.Comp.Chassis = id;
        Dirty(ent);

        _item.SetHeldPrefix(ent, prefix);
        _clothing.SetEquippedPrefix(ent, prefix);

        if (prefix == null && IsCarried(ent))
            _container.TryRemoveFromContainer(ent.Owner, true);
    }

    private void UpdateBeam(EntityUid card, EntityUid hologram)
    {
        var beam = EnsureComp<ADTHoloBeamComponent>(hologram);
        var source = GetSource(card);

        if (beam.Source == source)
            return;

        beam.Source = source;

        if (TryComp<ADTPaiProjectorComponent>(card, out var projector))
            beam.Color = projector.Color;

        Dirty(hologram, beam);
    }

    private void UpdateLeash(Entity<ADTPaiProjectorComponent> card, EntityUid hologram)
    {
        if (_transform.GetMapCoordinates(card.Owner).InRange(_transform.GetMapCoordinates(hologram), card.Comp.Range))
            return;

        if (_container.IsEntityInContainer(hologram))
            _container.TryRemoveFromContainer(hologram, true);

        _transform.SetCoordinates(hologram, _transform.GetMoverCoordinates(GetSource(card)));
        _popup.PopupEntity(Loc.GetString("adt-pai-holoform-leash"), hologram, card);
    }

    private void UpdateRelativeGrid(EntityUid card, EntityUid hologram)
    {
        var xform = Transform(hologram);
        var relative = xform.GridUid ?? xform.MapUid;

        if (!TryComp<InputMoverComponent>(card, out var mover) || mover.RelativeEntity == relative)
            return;

        mover.RelativeEntity = relative;
        Dirty(card, mover);
    }

    private EntityUid GetSource(EntityUid card)
    {
        return _container.TryGetOuterContainer(card, Transform(card), out var container)
            ? container.Owner
            : card;
    }

    private bool IsCarried(EntityUid uid)
    {
        return _container.TryGetContainingContainer((uid, null, null), out var container)
               && (HasComp<HandsComponent>(container.Owner) || HasComp<InventoryComponent>(container.Owner));
    }

    private bool IsEnclosed(EntityUid uid)
    {
        if (Transform(uid).MapID == MapId.Nullspace)
            return true;

        for (var current = uid; current.IsValid(); current = Transform(current).ParentUid)
        {
            if (HasComp<InsideEntityStorageComponent>(current))
                return true;
        }

        return false;
    }

    private bool TryGetProjector(Entity<ADTPaiHologramComponent> ent, out Entity<ADTPaiProjectorComponent> card)
    {
        card = default;

        if (!TryComp<ADTPaiProjectorComponent>(ent.Comp.Card, out var projector) || projector.Hologram != ent.Owner)
            return false;

        card = (ent.Comp.Card.Value, projector);
        return true;
    }
}
