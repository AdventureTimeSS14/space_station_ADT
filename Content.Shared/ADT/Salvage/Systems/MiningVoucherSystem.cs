using Content.Shared.ADT.DeliveryPortal;
using Content.Shared.ADT.Droppods.EntitySystems;
using Content.Shared.ADT.Salvage.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Whitelist;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared.ADT.Salvage.Systems;

public sealed class MiningVoucherSystem : EntitySystem
{
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedPowerReceiverSystem _power = default!;
    [Dependency] private DroppodSystem _droppod = default!;
    [Dependency] private ADTDeliveryPortalSystem _portal = default!;
    [Dependency] private SharedHandsSystem _handsSystem = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MiningVoucherComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<MiningVoucherComponent, MapInitEvent>(OnMapInit);
        Subs.BuiEvents<MiningVoucherComponent>(MiningVoucherUiKey.Key, subs =>
        {
            subs.Event<MiningVoucherSelectMessage>(OnSelect);
        });
    }

    private void OnMapInit(Entity<MiningVoucherComponent> ent, ref MapInitEvent args)
    {
        if (ent.Comp.TypeDropPlace == MiningVoucherTypeDropPlace.ThisPlace)
        {
            if (ent.Comp.Selected is { } index)
            {
                Redeem(ent, index, ent);
            }
        }
    }

    private void OnAfterInteract(Entity<MiningVoucherComponent> ent, ref AfterInteractEvent args)
    {
        if (ent.Comp.TypeDropPlace == MiningVoucherTypeDropPlace.ThisPlace)
            return;

        if (ent.Comp.TypeDropPlace == MiningVoucherTypeDropPlace.InHands)
            return;

        if (args.Target is not { } target)
            return;

        if (ent.Comp.VendorWhitelist != null && _whitelist.IsWhitelistFail(ent.Comp.VendorWhitelist, target))
            return;

        var user = args.User;
        args.Handled = true;

        if (ent.Comp.Selected is not { } index)
        {
            _popup.PopupClient(Loc.GetString("mining-voucher-select-first"), target, user);
            return;
        }

        if (!_power.IsPowered(target))
        {
            _popup.PopupClient(Loc.GetString("mining-voucher-vendor-unpowered", ("vendor", target)), target, user);
            return;
        }

        if (!_timing.IsFirstTimePredicted)
            return;

        _audio.PlayPredicted(ent.Comp.RedeemSound, target, user);
        Redeem(ent, index, user);
    }

    private void OnSelect(Entity<MiningVoucherComponent> ent, ref MiningVoucherSelectMessage args)
    {
        var index = args.Index;
        if (index < 0 || index >= ent.Comp.Kits.Count)
            return;

        var user = args.Actor;
        var kit = _proto.Index(ent.Comp.Kits[index]);
        var name = Loc.GetString(kit.Name);
        _popup.PopupEntity(Loc.GetString("mining-voucher-selected", ("kit", name)), user, user);

        ent.Comp.Selected = index;
        Dirty(ent);

        if (ent.Comp.TypeDropPlace == MiningVoucherTypeDropPlace.ThisPlace ||
            ent.Comp.TypeDropPlace == MiningVoucherTypeDropPlace.InHands)
        {
            Redeem(ent, index, user);
        }
    }

    public void Redeem(Entity<MiningVoucherComponent> ent, int index, EntityUid user)
    {
        if (_net.IsClient || EntityManager.IsQueuedForDeletion(ent))
            return;

        var kit = _proto.Index(ent.Comp.Kits[index]);
        var xform = Transform(user);

        if (ent.Comp.UseSound != null)
            _audio.PlayPvs(ent.Comp.UseSound, user);

        switch (ent.Comp.TypeDrop)
        {
            case MiningVoucherTypeDrop.Default:
                if (ent.Comp.TypeDropPlace == MiningVoucherTypeDropPlace.InHands)
                {
                    QueueDel(ent);
                    foreach (var id in kit.Content)
                    {
                        var item = Spawn(id, xform.Coordinates);
                        _handsSystem.TryPickupAnyHand(user, item);
                    }
                }
                else
                {
                    foreach (var id in kit.Content)
                    {
                        SpawnNextToOrDrop(id, ent, xform);
                    }
                    QueueDel(ent);
                }
                break;

            case MiningVoucherTypeDrop.Rocket:
                _droppod.CreateDroppod(xform.Coordinates, kit.Content);
                QueueDel(ent);
                break;

            case MiningVoucherTypeDrop.Portal:
                _portal.OpenPortal(ent.Comp.Portal, user, kit.Content);
                QueueDel(ent);
                break;
        }
    }
}
