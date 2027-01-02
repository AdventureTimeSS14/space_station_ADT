using Content.Shared.ADT.Silicons;
using Content.Shared.Input;
using Content.Shared.Interaction;
using Content.Shared.Silicons.StationAi;
using Robust.Client.Player;
using Robust.Shared.Input.Binding;
using static Robust.Shared.Input.Binding.PointerInputCmdHandler;

namespace Content.Client.ADT.Silicons;

public sealed partial class DoorClickSystem : EntitySystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private SharedStationAiSystem _ai = default!;

    public override void Initialize()
    {
        CommandBinds.Builder
            .Bind(ContentKeyFunctions.ADTDoorEmergencyAccess, new PointerInputCmdHandler(OnSpaceClick, outsidePrediction: true))
            .BindBefore(ContentKeyFunctions.TryPullObject, new PointerInputCmdHandler(OnCtrlClick, outsidePrediction: true), typeof(SharedInteractionSystem))
            .BindBefore(ContentKeyFunctions.AltActivateItemInWorld, new PointerInputCmdHandler(OnAltClick, outsidePrediction: true), typeof(SharedInteractionSystem))
            .Register<DoorClickSystem>();
    }

    public override void Shutdown()
    {
        CommandBinds.Unregister<DoorClickSystem>();
        base.Shutdown();
    }

    private bool OnSpaceClick(in PointerInputCmdArgs args) => TryDoorClick(args, DoorClickAction.EmergencyAccess);

    private bool OnCtrlClick(in PointerInputCmdArgs args) => TryDoorClick(args, DoorClickAction.Bolt);

    private bool OnAltClick(in PointerInputCmdArgs args) => TryDoorClick(args, DoorClickAction.Electrify);

    private bool TryDoorClick(in PointerInputCmdArgs args, DoorClickAction action)
    {
        if (_player.LocalEntity is not { } player || !_ai.TryDoorClick(player, args.EntityUid, action))
            return false;

        RaiseNetworkEvent(new DoorClickEvent(GetNetEntity(args.EntityUid), action));
        return true;
    }
}
