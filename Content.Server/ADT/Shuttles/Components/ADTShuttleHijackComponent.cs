using Robust.Shared.Utility;

namespace Content.Server.Shuttles.Components;

[RegisterComponent]
public sealed partial class ADTShuttleHijackComponent : Component
{
    [DataField]
    public int Stage;

    [DataField]
    public TimeSpan StageTime = TimeSpan.FromSeconds(5);

    [DataField]
    public TimeSpan ForceDelay = TimeSpan.FromSeconds(10);

    [DataField]
    public ResPath DestinationMap = new("/Maps/ADTMaps/Nonstation/nukeplanet_adt.yml");

    [DataField]
    public List<LocId> StageAnnouncements = new()
    {
        "adt-shuttle-hijack-stage-1",
        "adt-shuttle-hijack-stage-2",
        "adt-shuttle-hijack-stage-3",
        "adt-shuttle-hijack-stage-4",
        "adt-shuttle-hijack-stage-5",
    };

    [ViewVariables]
    public bool Hijacked => Stage >= StageAnnouncements.Count;
}
