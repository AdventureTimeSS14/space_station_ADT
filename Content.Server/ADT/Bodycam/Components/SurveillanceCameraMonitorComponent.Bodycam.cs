using Content.Shared.ADT.Bodycam;

namespace Content.Server.SurveillanceCamera;

public sealed partial class SurveillanceCameraMonitorComponent
{
    // Names are a snapshot from discovery, independent of live signal and position.
    public Dictionary<string, string> KnownBodycams { get; } = new();
    public Dictionary<string, TimeSpan> BodycamLastSeen { get; } = new();
    public List<BodycamContact> BodycamContacts { get; set; } = new();
    public int BodycamRevision;
    public bool BodycamDiscoveryPending;
    public TimeSpan BodycamDiscoveryUntil;
    public TimeSpan NextBodycamPoll;
    public TimeSpan BodycamConnectExpires;
}
