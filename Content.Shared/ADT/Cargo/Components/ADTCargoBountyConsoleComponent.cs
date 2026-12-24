using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.ADT.Cargo.Components;

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class ADTCargoBountyConsoleComponent : Component
{
    [DataField]
    public EntProtoId BountyLabelId = "PaperCargoBountyManifest";

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextPrintTime;

    [DataField]
    public TimeSpan PrintDelay = TimeSpan.FromSeconds(5);

    [DataField]
    public SoundSpecifier PrintSound = new SoundPathSpecifier("/Audio/Machines/printer.ogg");

    [DataField]
    public SoundSpecifier FreezeSound = new SoundPathSpecifier("/Audio/Effects/Cargo/ping.ogg");

    [DataField]
    public SoundSpecifier DenySound = new SoundPathSpecifier("/Audio/Effects/Cargo/buzz_two.ogg");

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextDenySoundTime;

    [DataField]
    public TimeSpan DenySoundDelay = TimeSpan.FromSeconds(2);
}

[Serializable, NetSerializable]
public enum ADTCargoBountyConsoleUiKey : byte
{
    Key,
}

[NetSerializable, Serializable]
public sealed class ADTCargoBountyConsoleState : BoundUserInterfaceState
{
    public NetEntity Station;
    public List<ADTCargoBountyData> Bounties;
    public List<ADTCargoBountyHistoryData> History;
    public TimeSpan NextFreezeTime;

    public ADTCargoBountyConsoleState(NetEntity station, List<ADTCargoBountyData> bounties,
        List<ADTCargoBountyHistoryData> history, TimeSpan nextFreezeTime)
    {
        Station = station;
        Bounties = bounties;
        History = history;
        NextFreezeTime = nextFreezeTime;
    }
}

[Serializable, NetSerializable]
public sealed class ADTBountyAcceptMessage(string bountyId, string instanceId) : BoundUserInterfaceMessage
{
    public string BountyId = bountyId;
    public string InstanceId = instanceId;
}

[Serializable, NetSerializable]
public sealed class ADTBountyPrintLabelMessage(string bountyId, string instanceId, string? promotionId, NetEntity station) : BoundUserInterfaceMessage
{
    public string BountyId = bountyId;
    public string InstanceId = instanceId;
    public string? PromotionId = promotionId;
    public NetEntity Station = station;
}

[Serializable, NetSerializable]
public sealed class ADTBountyFreezeMessage(string bountyId, string instanceId, NetEntity station) : BoundUserInterfaceMessage
{
    public string BountyId = bountyId;
    public string InstanceId = instanceId;
    public NetEntity Station = station;
}
