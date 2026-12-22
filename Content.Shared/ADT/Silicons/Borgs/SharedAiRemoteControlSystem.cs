using Content.Shared.ADT.Silicons.Borgs.Components;
using Content.Shared.Actions;
using Content.Shared.Mind;
using Content.Shared.Silicons.StationAi;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Silicons.Borgs;

public abstract class SharedAiRemoteControlSystem : EntitySystem
{
    [Dependency] private SharedStationAiSystem _stationAiSystem = default!;
    [Dependency] private SharedTransformSystem _xformSystem = default!;
    [Dependency] private SharedMindSystem _mind = default!;

    public void ReturnMindIntoAi(EntityUid entity)
    {
        if (!TryComp<AiRemoteControllerComponent>(entity, out var remoteComp)
            || remoteComp.AiHolder == null
            || remoteComp.LinkedMind == null
            || !TryComp<StationAiHeldComponent>(remoteComp.AiHolder.Value, out var stationAiHeldComp))
            return;

        var stationAiCoreFound = _stationAiSystem.TryGetCore(remoteComp.AiHolder.Value, out var stationAiCore);
        stationAiHeldComp.CurrentConnectedEntity = null;

        _mind.TransferTo(remoteComp.LinkedMind.Value, remoteComp.AiHolder);

        if (stationAiCoreFound)
        {
            _stationAiSystem.SwitchRemoteEntityMode(stationAiCore!, true);

            if (stationAiCore.Comp?.RemoteEntity is { } remoteEntity)
                _xformSystem.SetCoordinates(remoteEntity, Transform(entity).Coordinates);
        }

        remoteComp.AiHolder = null;
        remoteComp.LinkedMind = null;

        OnRemoteControlEnded(entity);
    }

    protected virtual void OnRemoteControlEnded(EntityUid device) { }
}
public sealed partial class ReturnMindIntoAiEvent : InstantActionEvent
{
    public RemoteDevicesUiKey Key;
    public bool RewriteLaws = true;
}

[Serializable, NetSerializable]
public enum RemoteDevicesUiKey : byte
{
    Key
}

public sealed partial class ToggleRemoteDevicesScreenEvent : InstantActionEvent { public RemoteDevicesUiKey Key; }
