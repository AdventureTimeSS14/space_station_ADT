using Content.Shared.Mobs;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Robust.Shared.Map;

namespace Content.Server.ADT.Silicons.StationAiOverhaul;

[RegisterComponent]
public sealed partial class StationAiExtensionComponent : Component
{
    public AiProjectId RequestedPage;
    public int UiRevision;
    public float Reserve;
    public TimeSpan OverdriveUntil;
    public bool Dormant;
    public EntityUid? SleepingCore;
    public float SavedIdleLoad;
    public EntityUid? SpeechCamera;
    public TimeSpan NextSpeech;
    public EntityCoordinates? BotDestination;
    public readonly Dictionary<EntityUid, bool> Tracked = new();
    public readonly Dictionary<EntityUid, (float Damage, MobState State, TimeSpan Timestamp)> Patients = new();
    public EntityUid? MonitoringGrid;
    public readonly HashSet<EntityUid> MonitoringServers = new();
    public readonly List<string> LawHistory = new();
    public List<string> LastLaws = new();
}
