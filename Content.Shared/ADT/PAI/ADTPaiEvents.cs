using Content.Shared.Actions;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.PAI;

public sealed partial class ADTPaiToggleHoloformEvent : InstantActionEvent;

public sealed partial class ADTPaiChooseChassisEvent : InstantActionEvent;

public sealed partial class ADTPaiToggleRestEvent : InstantActionEvent;

[Serializable, NetSerializable]
public enum ADTPaiUiKey : byte
{
    Chassis,
}

[Serializable, NetSerializable]
public sealed class ADTPaiSelectChassisMessage(ProtoId<ADTPaiChassisPrototype> chassis) : BoundUserInterfaceMessage
{
    public readonly ProtoId<ADTPaiChassisPrototype> Chassis = chassis;
}
