using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared.ADT.Silicons.Borgs.Components;

[RegisterComponent]
public sealed partial class AiRemoteControllerComponent : Component
{
    [DataField]
    public EntProtoId BackToAiAction = "ADTActionBackToAi";

    [ViewVariables]
    public EntityUid? BackToAiActionEntity;

    [ViewVariables]
    public EntityUid? AiHolder;

    [ViewVariables]
    public EntityUid? LinkedMind;

    [ViewVariables]
    public string[]? PreviouslyTransmitterChannels;

    [ViewVariables]
    public string[]? PreviouslyActiveRadioChannels;

    [DataField]
    public bool Transient;
}

[Serializable, NetSerializable]
public sealed class RemoteDeviceActionMessage : BoundUserInterfaceMessage
{
    public readonly RemoteDeviceActionType ActionType;

    public readonly NetEntity Target;

    public readonly string? Name;

    public RemoteDeviceActionMessage(RemoteDeviceActionType actionType, NetEntity target, string? name = null)
    {
        ActionType = actionType;
        Target = target;
        Name = name;
    }
}

[Serializable, NetSerializable]
public enum RemoteDeviceActionType : byte
{
    MoveToDevice,
    TakeControl,
    Rename
}

[Serializable, NetSerializable]
public enum RemoteDeviceStatus : byte
{
    Ready,
    Occupied,
    LinkSevered,
    Incapacitated,
    BrainOccupied,
    Hacked,
    NoBrain,
    NotControllable,
}

[Serializable, NetSerializable]
public readonly record struct RemoteDevicesData(
    NetEntity Device,
    string Name,
    SpriteSpecifier? Sprite,
    RemoteDeviceStatus Status,
    bool HasBattery,
    float ChargeRatio,
    bool CanRename,
    string? AwayOwner);

[Serializable, NetSerializable]
public sealed class RemoteDevicesBuiState : BoundUserInterfaceState
{
    public readonly List<RemoteDevicesData> Devices;

    public RemoteDevicesBuiState(List<RemoteDevicesData> devices)
    {
        Devices = devices;
    }
}
