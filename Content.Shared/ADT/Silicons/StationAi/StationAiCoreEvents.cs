namespace Content.Shared.Silicons.StationAi;

[ByRefEvent]
public struct StationAiCoreFailureEvent
{
    public bool Handled;
}

[ByRefEvent]
public record struct StationAiCameraAccessAttemptEvent(bool Cancelled = false);

[ByRefEvent]
public record struct GetStationAiDownloadTimeEvent(int DownloadTime);
