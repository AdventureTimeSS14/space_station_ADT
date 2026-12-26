using Content.Server.ADT.DeliveryPortal;
using Content.Shared.ADT.DeliveryPortal;
using Content.Shared.ADT.Storage.Components;
using Content.Shared.Destructible;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Storage.System;

public sealed partial class SuitStorageSystem
{
    [Dependency] private ADTDeliveryPortalSystem _portal = default!;

    private void InitializeVoucher()
    {
        SubscribeLocalEvent<SuitStorageComponent, DestructionEventArgs>(OnDestruction);
        SubscribeLocalEvent<SuitStorageDeliveryComponent, ADTDeliveryPortalEjectEvent>(OnDeliveryEject);
    }

    private void OnDestruction(Entity<SuitStorageComponent> ent, ref DestructionEventArgs args)
    {
        if (ent.Comp.Portal != null || ent.Comp.Options.Count == 0)
            return;

        var voucher = Spawn(ent.Comp.Voucher, Transform(ent.Owner).Coordinates);
        if (!TryComp<SuitStorageComponent>(voucher, out var storage))
            return;

        storage.Options = new List<ProtoId<EntityPrototype>>(ent.Comp.Options);
        Dirty(voucher, storage);
    }

    private void RedeemVoucher(
        Entity<SuitStorageComponent> voucher,
        EntProtoId portalProto,
        EntityUid user,
        ProtoId<EntityPrototype> suit,
        EntProtoId? storageModule)
    {
        if (EntityManager.IsQueuedForDeletion(voucher))
            return;

        var items = new List<EntProtoId>
        {
            suit.Id,
        };

        var portal = _portal.OpenPortal(portalProto, user, items);
        EnsureComp<SuitStorageDeliveryComponent>(portal).StorageModule = storageModule;
        QueueDel(voucher);
    }

    private void OnDeliveryEject(Entity<SuitStorageDeliveryComponent> ent, ref ADTDeliveryPortalEjectEvent args)
    {
        TryFitStorageModule(args.Item, ent.Comp.StorageModule);
    }
}
