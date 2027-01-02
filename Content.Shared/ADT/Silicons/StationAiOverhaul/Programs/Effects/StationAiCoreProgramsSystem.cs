using Content.Shared.Silicons.StationAi;

namespace Content.Shared.ADT.Silicons.StationAiOverhaul;

public sealed partial class StationAiCoreProgramsSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<StationAiSensorDisplayComponent, StationAiCameraAccessAttemptEvent>(OnCameraAccess);
        SubscribeLocalEvent<StationAiFirewallComponent, GetStationAiDownloadTimeEvent>(OnDownloadTime);
    }

    private void OnCameraAccess(Entity<StationAiSensorDisplayComponent> ent, ref StationAiCameraAccessAttemptEvent args)
    {
        if (ent.Comp.Dormant)
            args.Cancelled = true;
    }

    private void OnDownloadTime(Entity<StationAiFirewallComponent> ent, ref GetStationAiDownloadTimeEvent args)
    {
        args.DownloadTime *= StationAiFirewallComponent.DownloadMultiplier;
    }
}
