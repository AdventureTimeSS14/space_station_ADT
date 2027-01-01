//

using Content.Shared.ADT.Heretic.Components.Moon;
using Content.Shared.ADT.Heretic.Systems;
using Content.Shared.Examine;
using Content.Shared.Hands;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Item;

namespace Content.Shared.Heretic.Systems;

public sealed class HereticMagicItemSystem : EntitySystem
{
    [Dependency] private SharedHereticSystem _heretic = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HereticMagicItemComponent, CheckMagicItemEvent>(OnCheckMagicItem);
        SubscribeLocalEvent<HereticMagicItemComponent, HeldRelayedEvent<CheckMagicItemEvent>>(OnCheckMagicItem);
        SubscribeLocalEvent<HereticMagicItemComponent, InventoryRelayedEvent<CheckMagicItemEvent>>(OnCheckMagicItem);
        SubscribeLocalEvent<HereticMagicItemComponent, ExaminedEvent>(OnMagicItemExamine);
        SubscribeLocalEvent<HereticMagicItemComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<HereticMagicItemComponent, GotUnequippedEvent>(OnUnequip);
        SubscribeLocalEvent<HereticMagicItemComponent, GotUnequippedHandEvent>(OnUnequipHand);
        SubscribeLocalEvent<HereticMagicItemComponent, GettingPickedUpAttemptEvent>(OnPickupAttempt);
    }

    private void OnPickupAttempt(Entity<HereticMagicItemComponent> ent, ref GettingPickedUpAttemptEvent args)
    {
        if (ent.Comp.BlockNonHereticPickup &&
            !_heretic.IsHereticOrGhoul(args.User) &&
            !HasComp<MoonLunaticComponent>(args.User))
            args.Cancel();
    }

    private void OnUnequipHand(Entity<HereticMagicItemComponent> ent, ref GotUnequippedHandEvent args)
    {
        RaiseLostFocusEvent(args.User);
    }

    private void OnUnequip(Entity<HereticMagicItemComponent> ent, ref GotUnequippedEvent args)
    {
        RaiseLostFocusEvent(args.EquipTarget);
    }

    private void OnShutdown(Entity<HereticMagicItemComponent> ent, ref ComponentShutdown args)
    {
        var parent = Transform(ent).ParentUid;
        if (TerminatingOrDeleted(parent))
            return;
        RaiseLostFocusEvent(parent);
    }

    private void RaiseLostFocusEvent(EntityUid uid)
    {
        var checkEv = new CheckMagicItemEvent();
        RaiseLocalEvent(uid, checkEv);
        if (checkEv.Handled)
            return;
        var ev = new HereticLostFocusEvent();
        RaiseLocalEvent(uid, ref ev);
    }

    private void OnCheckMagicItem(Entity<HereticMagicItemComponent> ent, ref CheckMagicItemEvent args)
        => args.Handled = true;

    private void OnCheckMagicItem(Entity<HereticMagicItemComponent> ent, ref HeldRelayedEvent<CheckMagicItemEvent> args)
        => args.Args.Handled = true;

    private void OnCheckMagicItem(Entity<HereticMagicItemComponent> ent,
        ref InventoryRelayedEvent<CheckMagicItemEvent> args)
        => args.Args.Handled = true;

    private void OnMagicItemExamine(Entity<HereticMagicItemComponent> ent, ref ExaminedEvent args)
    {
        if (!_heretic.TryGetHereticComponent(args.Examiner, out _, out _))
            return;

        args.PushMarkup(Loc.GetString("heretic-magicitem-examine"));
    }
}
