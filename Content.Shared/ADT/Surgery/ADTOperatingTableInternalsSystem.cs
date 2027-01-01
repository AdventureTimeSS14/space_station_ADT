using Content.Shared.ADT.Surgery.Components;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Buckle.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Inventory;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Surgery;

public sealed class ADTOperatingTableInternalsSystem : EntitySystem
{
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedInternalsSystem _internals = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTOperatingTableInternalsComponent, GetVerbsEvent<AlternativeVerb>>(OnGetVerbs);
        SubscribeLocalEvent<ADTOperatingTableInternalsComponent, UnstrappedEvent>(OnUnstrapped);
        SubscribeLocalEvent<ADTOperatingTableInternalsComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<ADTOperatingTableInternalsComponent, EntInsertedIntoContainerMessage>(OnInserted);
        SubscribeLocalEvent<ADTOperatingTableInternalsComponent, EntRemovedFromContainerMessage>(OnRemoved);
    }

    private void OnStartup(Entity<ADTOperatingTableInternalsComponent> ent, ref ComponentStartup args)
    {
        UpdateTankVisual(ent, _itemSlots.GetItemOrNull(ent.Owner, ent.Comp.TankSlot));
    }

    private void OnInserted(Entity<ADTOperatingTableInternalsComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID == ent.Comp.TankSlot)
            UpdateTankVisual(ent, args.Entity);
    }

    private void UpdateTankVisual(Entity<ADTOperatingTableInternalsComponent> ent, EntityUid? tank)
    {
        var state = tank == null ? string.Empty : "holder_generic";
        if (tank is { } item && MetaData(item).EntityPrototype is { } prototype)
        {
            // Filled tanks inherit the holder of their closest matching base tank.
            foreach (var (id, _) in _prototypes.EnumerateAllParents<EntityPrototype>(prototype.ID, includeSelf: true))
            {
                if (!ent.Comp.TankStates.TryGetValue(id, out var mapped))
                    continue;

                state = mapped;
                break;
            }
        }

        _appearance.SetData(ent.Owner, ADTOperatingTableVisuals.Tank, state);
    }

    private void OnGetVerbs(Entity<ADTOperatingTableInternalsComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || GetPatient(ent) is not { } patient)
            return;

        var user = args.User;

        if (ent.Comp.Patient == patient)
        {
            args.Verbs.Add(new AlternativeVerb
            {
                Text = Loc.GetString("adt-optable-internals-disconnect"),
                Priority = 10,
                Act = () => Disconnect(ent, user),
            });
            return;
        }

        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("adt-optable-internals-connect"),
            Priority = 10,
            Act = () => Connect(ent, user, patient),
        });
    }

    private void Connect(Entity<ADTOperatingTableInternalsComponent> ent, EntityUid user, EntityUid patient)
    {
        if (_itemSlots.GetItemOrNull(ent.Owner, ent.Comp.TankSlot) is not { } tank)
        {
            _popup.PopupClient(Loc.GetString("adt-optable-internals-no-tank"), ent, user);
            return;
        }

        if (!TryComp<InternalsComponent>(patient, out var internals))
        {
            _popup.PopupClient(Loc.GetString("adt-optable-internals-cant"), ent, user);
            return;
        }

        var breathTools = internals.BreathTools;
        if (breathTools.Count == 0 && !TryPutOnMask(ent, user, patient))
            return;

        if (!_internals.TryConnectTank((patient, internals), tank))
        {
            _popup.PopupClient(Loc.GetString("adt-optable-internals-cant"), ent, user);
            return;
        }

        ent.Comp.Patient = patient;
        Dirty(ent);
        _popup.PopupClient(Loc.GetString("adt-optable-internals-connected"), ent, user);
    }

    private bool TryPutOnMask(Entity<ADTOperatingTableInternalsComponent> ent, EntityUid user, EntityUid patient)
    {
        if (!_itemSlots.TryGetSlot(ent.Owner, ent.Comp.MaskSlot, out var slot) || slot.Item is not { } mask)
        {
            _popup.PopupClient(Loc.GetString("adt-optable-internals-no-mask"), ent, user);
            return false;
        }

        if (_inventory.TryGetSlotEntity(patient, ent.Comp.PatientMaskSlot, out _))
        {
            _popup.PopupClient(Loc.GetString("adt-optable-internals-face-covered"), ent, user);
            return false;
        }

        if (slot.ContainerSlot is not { } container || !_container.Remove(mask, container))
            return false;

        if (!_inventory.TryEquip(user, patient, mask, ent.Comp.PatientMaskSlot, silent: true, force: true, predicted: true))
        {
            _itemSlots.TryInsert(ent.Owner, ent.Comp.MaskSlot, mask, null);
            _popup.PopupClient(Loc.GetString("adt-optable-internals-cant"), ent, user);
            return false;
        }

        ent.Comp.Mask = mask;
        return true;
    }

    private void Disconnect(Entity<ADTOperatingTableInternalsComponent> ent, EntityUid? user)
    {
        if (ent.Comp.Patient is not { } patient)
            return;

        var tank = _itemSlots.GetItemOrNull(ent.Owner, ent.Comp.TankSlot);
        if (TryComp<InternalsComponent>(patient, out var internals) && internals.GasTankEntity != null && internals.GasTankEntity == tank)
            _internals.DisconnectTank((patient, internals));

        ReturnMask(ent, patient);

        ent.Comp.Patient = null;
        ent.Comp.Mask = null;
        Dirty(ent);

        if (user != null)
            _popup.PopupClient(Loc.GetString("adt-optable-internals-disconnected"), ent, user.Value);
    }

    private void ReturnMask(Entity<ADTOperatingTableInternalsComponent> ent, EntityUid patient)
    {
        if (ent.Comp.Mask is not { } mask
            || !_inventory.TryGetSlotEntity(patient, ent.Comp.PatientMaskSlot, out var worn)
            || worn != mask)
            return;

        if (!_inventory.TryUnequip(patient, ent.Comp.PatientMaskSlot, silent: true, force: true, predicted: true))
            return;

        _itemSlots.TryInsert(ent.Owner, ent.Comp.MaskSlot, mask, null);
    }

    private void OnUnstrapped(Entity<ADTOperatingTableInternalsComponent> ent, ref UnstrappedEvent args)
    {
        if (ent.Comp.Patient == args.Buckle.Owner)
            Disconnect(ent, null);
    }

    private void OnRemoved(Entity<ADTOperatingTableInternalsComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID != ent.Comp.TankSlot)
            return;

        UpdateTankVisual(ent, null);
        if (ent.Comp.Patient is not { } patient)
            return;

        if (TryComp<InternalsComponent>(patient, out var internals) && internals.GasTankEntity == args.Entity)
            _internals.DisconnectTank((patient, internals));
    }

    private EntityUid? GetPatient(EntityUid table)
    {
        if (!TryComp<StrapComponent>(table, out var strap))
            return null;

        var buckled = strap.BuckledEntities;
        foreach (var entity in buckled)
        {
            if (HasComp<InternalsComponent>(entity))
                return entity;
        }

        return null;
    }
}
