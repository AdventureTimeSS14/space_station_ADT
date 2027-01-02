using Content.Shared.Actions;
using Content.Shared.Radio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Silicons.StationAiOverhaul;

[RegisterComponent, NetworkedComponent]
public sealed partial class StationAiIntercomComponent : Component
{
    public static readonly ProtoId<RadioChannelPrototype> Channel = "ADTAiPrivate";
    public override bool SendOnlyToOwner => true;
}

public sealed partial class StationAiPowerScanEvent : EntityTargetActionEvent;
