using Content.Shared.ADT.Silicons;
using Content.Shared.Silicons.StationAi;
using Robust.Shared.Player;

namespace Content.Server.ADT.Silicons;

public sealed partial class DoorClickSystem : EntitySystem
{
    [Dependency] private SharedStationAiSystem _ai = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<DoorClickEvent>(OnDoorClick);
    }

    private void OnDoorClick(DoorClickEvent msg, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is { } user && TryGetEntity(msg.Target, out var target))
            _ai.TryDoorClick(user, target.Value, msg.Action);
    }
}
