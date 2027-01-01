using Robust.Shared.Audio;
using Robust.Shared.Utility;

namespace Content.Server.ADT.Shuttles.Vouchers;

[RegisterComponent, Access(typeof(ADTShuttleVoucherSystem))]
public sealed partial class ADTShuttleVoucherComponent : Component
{
    [DataField(required: true)]
    public ResPath Shuttle;

    [DataField]
    public TimeSpan TravelTime = TimeSpan.FromSeconds(20);

    [DataField]
    public SoundSpecifier? CallSound;

    [DataField]
    public SoundSpecifier? DenySound;

    [ViewVariables]
    public EntityUid? StagingMap;

    [ViewVariables]
    public EntityUid? Staged;
}
