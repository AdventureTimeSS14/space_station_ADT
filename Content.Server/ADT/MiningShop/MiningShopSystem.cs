using Content.Shared.ADT.MiningShop;
using Content.Shared.GameTicking;
using Robust.Server.GameObjects;
using Content.Server.Spawners.Components;
using Content.Server.Spawners.EntitySystems;
using Robust.Shared.Prototypes;
using System.Linq;
using Content.Shared.ADT.Droppods.EntitySystems;

namespace Content.Server.ADT.MiningShop;

public sealed class MiningShopSystem : SharedMiningShopSystem
{
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private DroppodSystem _droppod = default!;

    private readonly Dictionary<EntProtoId, int> _bought = new();
    private readonly List<EntProtoId> _soldOut = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MiningShopComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);
    }

    private void OnMapInit(Entity<MiningShopComponent> vendor, ref MapInitEvent args)
    {
        if (_soldOut.Count == 0)
            return;

        vendor.Comp.SoldOut = new List<EntProtoId>(_soldOut);
        Dirty(vendor);
    }

    private void OnRoundRestart(RoundRestartCleanupEvent args)
    {
        _bought.Clear();
        _soldOut.Clear();
    }

    protected override void OnBought(MiningShopEntry entry)
    {
        if (entry.RoundLimit is not { } limit)
            return;

        var bought = _bought.GetValueOrDefault(entry.Id) + 1;
        _bought[entry.Id] = bought;

        if (bought < limit)
            return;

        _soldOut.Add(entry.Id);

        var query = EntityQueryEnumerator<MiningShopComponent>();
        while (query.MoveNext(out var uid, out var shop))
        {
            shop.SoldOut.Add(entry.Id);
            Dirty(uid, shop);
        }
    }

    protected override void OnVendBui(Entity<MiningShopComponent> vendor, ref MiningShopBuiMsg args)
    {
        base.OnVendBui(vendor, ref args);

        var msg = new MiningShopRefreshBuiMsg();
        _ui.ServerSendUiMessage(vendor.Owner, args.UiKey, msg, args.Actor);
    }

    protected override void OnVendBuiExpress(Entity<MiningShopComponent> vendor, ref MiningShopExpressDeliveryBuiMsg args)
    {
        base.OnVendBuiExpress(vendor, ref args);

        var msg = new MiningShopExpressDeliveryBuiMsg();
        _ui.ServerSendUiMessage(vendor.Owner, args.UiKey, msg, args.Actor);

        var actor = args.Actor;
        if (vendor.Comp.OrderList.Count <= 0)
            return;
        if (!TryComp(actor, out TransformComponent? xform))
            return;

        List<EntProtoId> ids = vendor.Comp.OrderList.Select(entry => entry.Id).ToList();

        _droppod.CreateDroppod(xform.Coordinates, ids);
        vendor.Comp.OrderList.Clear();
        Dirty(vendor.Owner, vendor.Comp);
        _ui.ServerSendUiMessage(vendor.Owner, args.UiKey, new MiningShopRefreshBuiMsg(), args.Actor);
    }
}
