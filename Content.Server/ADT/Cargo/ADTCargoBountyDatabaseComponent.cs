using Content.Shared.ADT.Cargo;
using Content.Shared.Cargo.Prototypes;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server.ADT.Cargo;

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class ADTCargoBountyDatabaseComponent : Component
{
    [DataField]
    public int MaxBounties = 12;

    [DataField]
    public List<ADTCargoBountyData> Bounties = new();

    [DataField]
    public List<ADTCargoBountyHistoryData> History = new();

    [DataField]
    public int TotalBounties;

    [DataField]
    public HashSet<string> CheckedBounties = new();

    [DataField]
    public ProtoId<CargoBountyGroupPrototype> Group = "StationBounty";

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextFreezeTime;

    [DataField]
    public TimeSpan FreezeDelay = TimeSpan.FromMinutes(10);

    [DataField]
    public TimeSpan FreezeDuration = TimeSpan.FromMinutes(10);
}
