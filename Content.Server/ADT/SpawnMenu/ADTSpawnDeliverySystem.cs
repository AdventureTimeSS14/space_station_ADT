using Content.Server.Administration.Logs;
using Content.Server.Sandbox;
using Content.Shared.ADT.DeliveryPortal;
using Content.Shared.ADT.Droppods.EntitySystems;
using Content.Shared.ADT.SpawnMenu;
using Content.Shared.Database;
using Robust.Server.Console;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.SpawnMenu;

public sealed partial class ADTSpawnDeliverySystem : EntitySystem
{
    [Dependency] private IConGroupController _permissions = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private SandboxSystem _sandbox = default!;
    [Dependency] private ADTDeliveryPortalSystem _portals = default!;
    [Dependency] private DroppodSystem _droppods = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<ADTSpawnDeliveryRequest>(OnDeliveryRequest);
    }

    private void OnDeliveryRequest(ADTSpawnDeliveryRequest ev, EntitySessionEventArgs args)
    {
        var session = args.SenderSession;
        if (session.AttachedEntity == null || (!_sandbox.IsSandboxEnabled && !_permissions.CanAdminPlace(session)))
            return;

        if (!Enum.IsDefined(ev.Kind) || ev.Items is not { Length: > 0 })
            return;

        var target = GetCoordinates(ev.Target);
        if (!target.IsValid(EntityManager) || Transform(target.EntityId).MapID == MapId.Nullspace ||
            !HasComp<MapGridComponent>(target.EntityId) && !HasComp<MapComponent>(target.EntityId))
            return;

        foreach (var item in ev.Items)
        {
            if (string.IsNullOrEmpty(item.Id) || !_prototypes.TryIndex(item, out var prototype) ||
                prototype.Abstract || prototype.HideSpawnMenu)
                return;
        }

        if (ev.Kind == ADTSpawnDeliveryKind.Portal)
            _portals.OpenPortalAt(ADTSpawnDeliveryPrototypes.Portal, target, ev.Items);
        else
            _droppods.CreateDroppod(target, ev.Items, ADTSpawnDeliveryPrototypes.Droppod);

        _adminLog.Add(LogType.EntitySpawn, LogImpact.Medium,
            $"{session:actor} requested {ev.Kind} delivery at {target} with {string.Join(", ", ev.Items)}");
    }
}
