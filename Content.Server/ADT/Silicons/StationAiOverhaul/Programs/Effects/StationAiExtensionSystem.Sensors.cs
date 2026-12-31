using System.Linq;
using Content.Server.ADT.Medical.CrewMonitoring;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Chat.Systems;
using Content.Server.Power.Components;
using Content.Shared.ActionBlocker;
using Content.Shared.ADT.Medical.CrewMonitoring;
using Content.Shared.ADT.Medical.SuitSensors;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.ADT.StationAi;
using Content.Shared.Alert;
using Content.Shared.Atmos;
using Content.Shared.Database;
using Content.Shared.Explosion.Components;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Silicons.StationAi;
using Content.Shared.StationAi;
using Content.Shared.SurveillanceCamera.Components;
using Robust.Shared.Map;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Ranged.Components;

namespace Content.Server.ADT.Silicons.StationAiOverhaul;

public sealed partial class StationAiExtensionSystem
{
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private AtmosphereSystem _atmosphere = default!;
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private ActionBlockerSystem _blocker = default!;
    [Dependency] private ADTCrewMonitoringServerSystem _crewServers = default!;
    private readonly HashSet<Entity<SurveillanceCameraComponent>> _nearbySpeakers = new();

    private void InitializeSensors()
    {
        SubscribeLocalEvent<StationAiBrainComponent, StationAiMonitorWatchMessage>(OnMonitorWatch);
        SubscribeLocalEvent<StationAiProjectsComponent, GetAiEyeTeleportCooldownEvent>(OnEyeTeleportCooldown);
        SubscribeLocalEvent<CableComponent, ExaminedEvent>(OnExamineCable);
        SubscribeLocalEvent<StationAiExtensionComponent, ADTCrewMonitoringServerUpdateEvent>(OnMonitoringUpdate);
        SubscribeLocalEvent<ADTCrewMonitoringServerComponent, ComponentStartup>(OnMonitoringServerChanged);
        SubscribeLocalEvent<ADTCrewMonitoringServerComponent, EntParentChangedMessage>(OnMonitoringServerChanged);
        SubscribeLocalEvent<ADTCrewMonitoringServerComponent, ComponentShutdown>(OnMonitoringServerChanged);
    }

    private void OnEyeTeleportCooldown(Entity<StationAiProjectsComponent> ent, ref GetAiEyeTeleportCooldownEvent args)
    {
        args.Multiplier *= 1f - _projects.Modifier(ent, AiModifier.CameraCooldownReduction);
    }

    public bool ToggleTracking(EntityUid brain, StationAiExtensionComponent data, EntityUid target)
    {
        if (!_projects.IsRunning(brain, AiProjectId.MotionTracking) || TerminatingOrDeleted(target) ||
            (!data.Tracked.ContainsKey(target) && !_effects.Visible(brain, target)))
            return false;
        if (!data.Tracked.Remove(target))
        {
            if (data.Tracked.Count >= Comp<StationAiProjectsComponent>(brain).Modifier(AiModifier.MotionTrackingLimit))
                return false;
            data.Tracked[target] = true;
        }
        SyncTracked(brain, data);
        _effects.SendTelemetry(brain, Loc.GetString("adt-ai-watch-changed", ("target", target)));
        return true;
    }

    private void OnMonitorWatch(Entity<StationAiBrainComponent> ent, ref StationAiMonitorWatchMessage msg)
    {
        if (msg.Actor != ent.Owner || msg.UiKey is not ADTCrewMonitoringUIKey.Key ||
            !_ui.IsUiOpen(ent.Owner, ADTCrewMonitoringUIKey.Key, ent.Owner) ||
            !TryGetEntity(msg.Target, out var target))
            return;
        var data = EnsureComp<StationAiExtensionComponent>(ent);
        if (msg.Medical)
            TogglePatient(ent, data, target.Value);
        else
            ToggleTracking(ent, data, target.Value);
    }

    private bool TryGetReport(StationAiExtensionComponent data, EntityUid patient, out ADTSuitSensorStatus report)
    {
        report = default!;
        var patientNet = GetNetEntity(patient);
        foreach (var uid in data.MonitoringServers)
        {
            if (!TryComp<ADTCrewMonitoringServerComponent>(uid, out var server) || !_power.IsPowered(uid) ||
                Transform(uid).GridUid != data.MonitoringGrid)
                continue;
            foreach (var status in server.SensorStatus.Values)
            {
                if (status.OwnerUid == patientNet && IsMedicalReport(status, server) &&
                    (report == null || status.Timestamp > report.Timestamp))
                    report = status;
            }
        }
        return report != null;
    }

    public bool TogglePatient(EntityUid brain, StationAiExtensionComponent data, EntityUid target)
    {
        if (!_projects.IsRunning(brain, AiProjectId.MedicalWatch))
            return false;
        if (data.Patients.Remove(target))
        {
            SyncPatients(brain, data);
            return true;
        }
        UpdateMedicalWatch(brain, data, Transform(brain).GridUid);
        var limit = Comp<StationAiProjectsComponent>(brain).Modifier(AiModifier.MedicalWatchLimit);
        if (data.Patients.Count >= limit || !TryGetReport(data, target, out var report))
            return false;
        data.Patients[target] = (report.TotalDamage!.Value, ReportState(report), report.Timestamp);
        SyncPatients(brain, data);
        _effects.SendTelemetry(brain, Loc.GetString("adt-ai-watch-changed", ("target", target)));
        return true;
    }

    private void OnMonitoringUpdate(Entity<StationAiExtensionComponent> ent, ref ADTCrewMonitoringServerUpdateEvent args)
    {
        var server = args.Server;
        if (TerminatingOrDeleted(server) || !_power.IsPowered(server.Owner) ||
            !ent.Comp.MonitoringServers.Contains(server.Owner) || Transform(ent).GridUid != Transform(server).GridUid ||
            !_projects.IsRunning(ent, AiProjectId.MedicalWatch))
            return;
        if (args.Snapshot != null && ent.Comp.Patients.Count > 0)
            UpdatePatients(ent, ent.Comp, server.Comp, args.Snapshot);
        args.Delivered = true;
    }

    private bool IsMedicalReport(ADTSuitSensorStatus report, ADTCrewMonitoringServerComponent server) =>
        report.IsActive && report.Mode >= ADTSuitSensorMode.SensorVitals && report.TotalDamage != null &&
        _timing.CurTime - report.Timestamp <= TimeSpan.FromSeconds(server.SensorTimeout);

    private void UpdatePatients(EntityUid brain, StationAiExtensionComponent data, ADTCrewMonitoringServerComponent server,
        Dictionary<string, ADTSuitSensorStatus> snapshot)
    {
        var threshold = Comp<StationAiProjectsComponent>(brain).Modifier(AiModifier.DamageAlertThreshold);
        foreach (var report in snapshot.Values)
        {
            if (!IsMedicalReport(report, server) || !TryGetEntity(report.OwnerUid, out var patient) ||
                TerminatingOrDeleted(patient.Value) || !data.Patients.TryGetValue(patient.Value, out var previous) ||
                report.Timestamp < previous.Timestamp)
                continue;
            var current = (Damage: (float) report.TotalDamage!.Value, State: ReportState(report), report.Timestamp);
            if (current.Damage - previous.Damage >= threshold || current.State > previous.State)
                _effects.SendTelemetry(brain, Loc.GetString("adt-ai-patient-alert", ("target", Name(patient.Value))));
            data.Patients[patient.Value] = current;
        }
    }

    private static MobState ReportState(ADTSuitSensorStatus report) =>
        !report.IsAlive ? MobState.Dead : report.IsCritical ? MobState.Critical : MobState.Alive;

    public bool HasVisibleWeapon(EntityUid target)
    {
        foreach (var held in _hands.EnumerateHeld(target))
        {
            if (IsWeapon(held))
                return true;
        }
        var slots = _inventory.GetSlotEnumerator(target, SlotFlags.BACK | SlotFlags.BELT | SlotFlags.SUITSTORAGE);
        while (slots.MoveNext(out var slot))
        {
            if (slot.ContainedEntity is { } item && IsWeapon(item))
                return true;
        }
        return false;
    }

    private bool IsWeapon(EntityUid item) =>
        HasComp<GunComponent>(item) || HasComp<ExplosiveComponent>(item) ||
        TryComp<MeleeWeaponComponent>(item, out var weapon) && !weapon.Hidden;

    internal void SetSensorProgram(EntityUid brain, AiProjectId id, bool enabled)
    {
        var data = EnsureComp<StationAiExtensionComponent>(brain);
        if (enabled)
            EnsureComp<StationAiSensorDisplayComponent>(brain);
        if (id == AiProjectId.MedicalWatch)
        {
            UpdateMedicalWatch(brain, data, enabled ? Transform(brain).GridUid : null);
            if (!enabled)
                data.Patients.Clear();
        }
        if (id == AiProjectId.MotionTracking && !enabled)
            data.Tracked.Clear();
    }

    internal void UpdateSensors(EntityUid brain, StationAiExtensionComponent data, StationAiProjectsComponent projects)
    {
        if (!TryComp<StationAiSensorDisplayComponent>(brain, out var display))
            return;

        var online = projects.Connected && projects.ExtensionCpuFactor > 0 && _projects.TryGetGrid(brain, out _);
        bool Enabled(AiProjectId id) => online && projects.Projects[id].Running;

        var recognize = Enabled(AiProjectId.ThreatRecognition);
        var powerRange = online ? projects.Modifier(AiModifier.PowerVisionRange) : 0f;
        var powerVision = powerRange > 0;
        var atmosVision = Enabled(AiProjectId.AtmosVision);
        var canTrack = Enabled(AiProjectId.MotionTracking);
        var canWatchHealth = Enabled(AiProjectId.MedicalWatch);
        var borgTelemetry = online && projects.Modifier(AiModifier.BorgTelemetry) > 0;
        if (canWatchHealth)
            UpdateMedicalWatch(brain, data, Transform(brain).GridUid);

        var atmosphere = atmosVision ? ReadAtmosphere(brain) : "";
        if (atmosphere.Length == 0 && display.Atmosphere.Length != 0)
            _alerts.ClearAlert(brain, "ADTAtmosVision");
        else if (atmosphere.Length != 0 && display.Atmosphere.Length == 0)
            _alerts.ShowAlert(brain, "ADTAtmosVision");

        if (!data.Dormant && (online || !projects.Connected) &&
            !recognize && !powerVision && !atmosVision && !canTrack && !canWatchHealth && !borgTelemetry)
        {
            RemComp<StationAiSensorDisplayComponent>(brain);
            return;
        }

        var threats = recognize ? ReadThreats(brain) : EmptyIfNeeded(display.Threats);
        if (canTrack)
            UpdateTracking(brain, data);
        foreach (var target in data.Patients.Keys)
        {
            if (TerminatingOrDeleted(target))
                data.Patients.Remove(target);
        }

        if (display.Tracked.Count != data.Tracked.Count)
            SyncTracked(brain, data);
        if (display.Patients.Count != data.Patients.Count)
            SyncPatients(brain, data);
        var cables = powerVision ? ReadCables(brain, powerRange) : EmptyIfNeeded(display.Cables);
        if (display.PowerVision == powerVision && display.Atmosphere == atmosphere &&
            display.CanTrack == canTrack && display.CanWatchHealth == canWatchHealth && display.BorgTelemetry == borgTelemetry &&
            display.Threats.SequenceEqual(threats) && display.Cables.SequenceEqual(cables))
            return;

        display.Cables = cables;
        display.CanTrack = canTrack;
        display.CanWatchHealth = canWatchHealth;
        display.BorgTelemetry = borgTelemetry;
        display.Threats = threats;
        display.PowerVision = powerVision;
        display.Atmosphere = atmosphere;
        Dirty(brain, display);
    }

    private List<NetEntity> ReadThreats(EntityUid brain)
    {
        var threats = new List<NetEntity>();
        var grid = Transform(brain).GridUid;
        var candidates = EntityQueryEnumerator<MobStateComponent, TransformComponent>();
        while (candidates.MoveNext(out var target, out _, out var xform))
        {
            if (xform.GridUid == grid && HasVisibleWeapon(target) && _effects.Visible(brain, target))
                threats.Add(GetNetEntity(target));
        }
        threats.Sort((a, b) => a.Id.CompareTo(b.Id));
        return threats;
    }

    private void UpdateTracking(EntityUid brain, StationAiExtensionComponent data)
    {
        foreach (var (target, wasVisible) in data.Tracked)
        {
            if (TerminatingOrDeleted(target))
            {
                data.Tracked.Remove(target);
                continue;
            }
            var visible = _effects.Visible(brain, target);
            if (visible == wasVisible)
                continue;
            data.Tracked[target] = visible;
            _effects.SendTelemetry(brain, Loc.GetString(visible ? "adt-ai-watch-visible" : "adt-ai-watch-lost", ("target", Name(target))));
        }
    }

    private void SyncTracked(EntityUid brain, StationAiExtensionComponent data)
    {
        var display = EnsureComp<StationAiSensorDisplayComponent>(brain);
        display.Tracked = data.Tracked.Keys.Where(uid => !TerminatingOrDeleted(uid)).Select(uid => GetNetEntity(uid)).ToList();
        Dirty(brain, display);
    }

    private void SyncPatients(EntityUid brain, StationAiExtensionComponent data)
    {
        var display = EnsureComp<StationAiSensorDisplayComponent>(brain);
        display.Patients = data.Patients.Keys.Where(uid => !TerminatingOrDeleted(uid)).Select(uid => GetNetEntity(uid)).ToList();
        Dirty(brain, display);
    }

    private static List<T> EmptyIfNeeded<T>(List<T> previous) => previous.Count == 0 ? previous : new();

    private void ClearMonitoringSubscriptions(EntityUid brain, StationAiExtensionComponent data)
    {
        foreach (var server in data.MonitoringServers)
        {
            if (TryComp<ADTCrewMonitoringServerComponent>(server, out var monitoring))
                _crewServers.RemoveSubscriber(monitoring, brain, CrewMonitoringSubscription.MedicalWatch);
        }
        data.MonitoringServers.Clear();
        data.MonitoringGrid = null;
    }

    private void UpdateMedicalWatch(EntityUid brain, StationAiExtensionComponent data, EntityUid? grid)
    {
        if (grid == data.MonitoringGrid)
            return;
        ClearMonitoringSubscriptions(brain, data);
        if (grid == null)
            return;

        data.MonitoringGrid = grid;
        var servers = EntityQueryEnumerator<ADTCrewMonitoringServerComponent, TransformComponent>();
        while (servers.MoveNext(out var uid, out var server, out var xform))
        {
            if (xform.GridUid != grid)
                continue;
            data.MonitoringServers.Add(uid);
            _crewServers.AddSubscriber(server, brain, CrewMonitoringSubscription.MedicalWatch);
        }
    }

    private void OnMonitoringServerChanged<T>(Entity<ADTCrewMonitoringServerComponent> server, ref T args)
    {
        var grid = args is ComponentShutdown ? null : Transform(server).GridUid;
        var brains = AllEntityQuery<StationAiExtensionComponent>();
        while (brains.MoveNext(out var brain, out var data))
        {
            if (grid != null && data.MonitoringGrid == grid)
            {
                if (data.MonitoringServers.Add(server.Owner))
                    _crewServers.AddSubscriber(server.Comp, brain, CrewMonitoringSubscription.MedicalWatch);
            }
            else if (data.MonitoringServers.Remove(server.Owner))
                _crewServers.RemoveSubscriber(server.Comp, brain, CrewMonitoringSubscription.MedicalWatch);
        }
    }

    private string ReadAtmosphere(EntityUid brain)
    {
        if (!_ai.TryGetCore(brain, out var core) ||
            core.Comp?.RemoteEntity is not { } eye || !_ai.IsOnCamera(brain, eye))
            return "";
        if (_atmosphere.GetTileMixture(eye) is not { } gas)
            return Loc.GetString("adt-ai-atmos-vacuum");
        var composition = string.Join(", ", gas.Where(g => g.moles > 0.001f).Select(g =>
            Loc.GetString("adt-ai-atmos-gas", ("gas", Loc.GetString(_atmosphere.GetGas(g.gas).Name)),
                ("percent", MathF.Round(g.moles / Math.Max(gas.TotalMoles, 0.001f) * 100f, 1)))));
        return Loc.GetString("adt-ai-atmos-reading", ("pressure", MathF.Round(gas.Pressure, 1)),
            ("temperature", MathF.Round(gas.Temperature - Atmospherics.T0C, 1)), ("gases", composition));
    }

    private EntityUid? FindSpeaker(EntityUid brain, EntityCoordinates target, float radius)
    {
        EntityUid? closest = null;
        var distance = radius;
        _nearbySpeakers.Clear();
        _lookup.GetEntitiesInRange(target, radius, _nearbySpeakers, LookupFlags.Uncontained);
        foreach (var (camera, feed) in _nearbySpeakers)
        {
            if (!feed.Active || !target.TryDistance(EntityManager, Transform(camera).Coordinates, out var candidateDistance) ||
                candidateDistance > distance || !SpeakerAvailable(brain, camera))
                continue;
            closest = camera;
            distance = candidateDistance;
        }
        return closest;
    }

    public bool CanUseSpeaker(EntityUid brain, EntityUid camera) =>
        _projects.IsRunning(brain, AiProjectId.CameraSpeech) && IsActiveSpeaker(brain, camera);

    private bool IsActiveSpeaker(EntityUid brain, EntityUid camera) =>
        TryComp<SurveillanceCameraComponent>(camera, out var feed) && feed.Active && SpeakerAvailable(brain, camera);

    private bool SpeakerAvailable(EntityUid brain, EntityUid camera) =>
        HasComp<StationAiVisionComponent>(camera) && _power.IsPowered(camera) && _effects.Visible(brain, camera);

    public bool SpeakThroughCamera(EntityUid brain, string text)
    {
        if (!TryComp<StationAiExtensionComponent>(brain, out var data) || data.SpeechCamera is not { } camera ||
            !CanUseSpeaker(brain, camera) || data.NextSpeech > _timing.CurTime || !_blocker.CanSpeak(brain) || string.IsNullOrWhiteSpace(text) ||
            !StationAiProgramInputMessage.IsValidInput(text) || _effects.BroadcastLanguage(brain) is not { } language)
            return false;
        var broadcast = new ChatSystem.VoiceBroadcast(_chat, text.Trim(), Name(brain), language);
        var cooldown = Comp<StationAiProjectsComponent>(brain).Modifier(AiModifier.SpeechCooldown);
        data.NextSpeech = _timing.CurTime + TimeSpan.FromSeconds(cooldown);
        broadcast.Speak(camera, camera);
        broadcast.Flush();
        _adminLog.Add(LogType.Chat, LogImpact.Low, $"{ToPrettyString(brain)} via {ToPrettyString(camera)}: {text}");
        return true;
    }
}
