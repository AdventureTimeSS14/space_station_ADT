using Content.Server.Administration.Logs;
using Content.Server.Sandbox;
using Content.Shared.ADT.DeliveryPortal;
using Content.Shared.ADT.Droppods.EntitySystems;
using Content.Shared.ADT.SpawnMenu;
using Content.Shared.Database;
using Robust.Server.Console;
using Robust.Server.Player;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.ADT.SpawnMenu;

public sealed partial class ADTSpawnDeliverySystem : EntitySystem
{
    [Dependency] private IConGroupController _permissions = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private SandboxSystem _sandbox = default!;
    [Dependency] private ADTDeliveryPortalSystem _portals = default!;
    [Dependency] private DroppodSystem _droppods = default!;

    private readonly Dictionary<NetUserId, TimeSpan> _nextBatchDelivery = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<ADTSpawnDeliveryRequest>(OnDeliveryRequest);
        _players.PlayerStatusChanged += OnPlayerStatusChanged;
    }

    public override void Shutdown()
    {
        _players.PlayerStatusChanged -= OnPlayerStatusChanged;
        base.Shutdown();
    }

    private void OnPlayerStatusChanged(object? sender, SessionStatusEventArgs args)
    {
        if (args.NewStatus == SessionStatus.Disconnected)
            _nextBatchDelivery.Remove(args.Session.UserId);
    }

    private void OnDeliveryRequest(ADTSpawnDeliveryRequest ev, EntitySessionEventArgs args)
    {
        var session = args.SenderSession;
        if (session.AttachedEntity == null || (!_sandbox.IsSandboxEnabled && !_permissions.CanAdminPlace(session)))
            return;

        if (!Enum.IsDefined(ev.Kind) || ev.Items is not { Length: > 0 and <= ADTSpawnDeliveryRules.MaxItems })
            return;

        var batch = ADTSpawnDeliveryRules.RequiresCooldown(ev.Items.Length);
        var now = _timing.CurTime;
        if (batch && _nextBatchDelivery.TryGetValue(session.UserId, out var next) && now < next)
            return;

        var target = GetCoordinates(ev.Target);
        if (!target.IsValid(EntityManager) || Transform(target.EntityId).MapID == MapId.Nullspace ||
            !HasComp<MapGridComponent>(target.EntityId) && !HasComp<MapComponent>(target.EntityId))
            return;

        foreach (var item in ev.Items)
        {
            if (string.IsNullOrEmpty(item.Id) || !_prototypes.TryIndex(item, out var prototype) ||
                !ADTSpawnDeliveryRules.CanDeliver(prototype, Factory))
                return;
        }

        if (ev.Kind == ADTSpawnDeliveryKind.Portal)
            _portals.OpenPortalAt(ADTSpawnDeliveryPrototypes.Portal, target, ev.Items);
        else
            _droppods.CreateDroppod(target, ev.Items, ADTSpawnDeliveryPrototypes.Droppod);

        if (batch)
            _nextBatchDelivery[session.UserId] = now + ADTSpawnDeliveryRules.Cooldown;

        _adminLog.Add(LogType.EntitySpawn, LogImpact.Medium,
            $"{session:actor} requested {ev.Kind} delivery at {target} with {string.Join(", ", ev.Items)}");
    }
}
