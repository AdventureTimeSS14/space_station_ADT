using Content.Server.CrewManifest;
using Content.Server.Station.Systems;
using Content.Shared.ADT.Silicons.Borgs.Components;
using Content.Shared.CrewManifest;
using Content.Shared.GameTicking;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.NPC.Components;
using Content.Shared.NPC.Prototypes;
using Content.Shared.NPC.Systems;
using Content.Shared.Roles;
using Content.Shared.Roles.Components;
using Content.Shared.Roles.Jobs;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Silicons.StationAi;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.CrewManifest;

public sealed class ADTSiliconCrewManifestSystem : EntitySystem
{
    private static readonly ProtoId<JobPrototype> BorgJobId = "Borg";
    private static readonly ProtoId<JobPrototype> StationAiJobId = "StationAi";
    private static readonly ProtoId<NpcFactionPrototype> NanoTrasenFactionId = "NanoTrasen";

    private readonly Dictionary<EntityUid, SiliconCrewManifestRecord> _siliconManifestRecords = new();

    [Dependency] private CrewManifestSystem _crewManifest = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private SharedStationAiSystem _stationAi = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private NpcFactionSystem _npcFaction = default!;
    [Dependency] private SharedRoleSystem _roles = default!;
    [Dependency] private SharedJobSystem _jobs = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CrewManifestEntriesCollectEvent>(OnCollectManifestEntries);
        SubscribeLocalEvent<BorgChassisComponent, EntParentChangedMessage>(OnParentChanged);
        SubscribeLocalEvent<StationAiHolderComponent, EntParentChangedMessage>(OnAiHolderParentChanged);
        SubscribeLocalEvent<StationAiHeldComponent, EntParentChangedMessage>(OnAiParentChanged);
        SubscribeLocalEvent<MindContainerComponent, MindAddedMessage>(OnMindAdded);
        SubscribeLocalEvent<MindContainerComponent, MindRemovedMessage>(OnMindRemoved);
        SubscribeLocalEvent<StationAiHeldComponent, ComponentStartup>(OnAiHeld);
        SubscribeLocalEvent<StationAiHeldComponent, ComponentShutdown>(OnAiReleased);
        SubscribeLocalEvent<RoleAddedEvent>(OnRoleChanged);
        SubscribeLocalEvent<RoleRemovedEvent>(OnRoleChanged);
        SubscribeLocalEvent<EntityRenamedEvent>(OnRenamed);
        SubscribeLocalEvent<StationGridAddedEvent>(OnStationGridAdded);
        SubscribeLocalEvent<StationGridRemovedEvent>(OnStationGridRemoved);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);
    }

    private void OnCollectManifestEntries(CrewManifestEntriesCollectEvent args)
    {
        var borgs = EntityQueryEnumerator<BorgChassisComponent, NpcFactionMemberComponent>();
        while (borgs.MoveNext(out var uid, out var chassis, out _))
        {
            if (chassis.BrainEntity == null
                || !_npcFaction.IsMember(uid, NanoTrasenFactionId)
                || _station.GetOwningStation(uid) != args.Station)
            {
                continue;
            }

            TryRegisterSilicon(uid, args.Station, BorgJobId, out _);
        }

        var cores = EntityQueryEnumerator<StationAiCoreComponent>();
        while (cores.MoveNext(out var uid, out var core))
        {
            if (!_stationAi.TryGetHeld((uid, core), out var held)
                || _station.GetOwningStation(uid) != args.Station)
            {
                continue;
            }

            TryRegisterSilicon(held.Value, args.Station, StationAiJobId, out _);
        }

        foreach (var record in _siliconManifestRecords.Values)
        {
            if (record.Station == args.Station)
                args.Entries.Add((record.Job, record.Entry));
        }
    }

    private bool IsCrewSiliconMind(EntityUid uid, ProtoId<JobPrototype> expectedJob, out EntityUid mindId)
    {
        if (!_mind.TryGetMind(uid, out mindId, out _))
            return false;

        return IsRecordEligible(mindId, expectedJob);
    }

    private bool IsRecordEligible(EntityUid mindId, ProtoId<JobPrototype> jobId)
    {
        if (!_roles.MindHasRole<SiliconBrainRoleComponent>(mindId))
            return false;

        if (_roles.MindHasRole<SubvertedSiliconRoleComponent>(mindId))
            return false;

        return jobId == BorgJobId || _jobs.MindHasJobWithId(mindId, jobId);
    }

    private CrewManifestEntry BuildSiliconEntry(EntityUid uid, JobPrototype job)
    {
        return new CrewManifestEntry(
            MetaData(uid).EntityName,
            job.LocalizedName,
            job.Icon.ToString(),
            job.ID);
    }

    #region Refreshing the manifest

    private void OnParentChanged(Entity<BorgChassisComponent> ent, ref EntParentChangedMessage args)
    {
        RegisterSiliconOnStation(ent.Owner, BorgJobId, _station.GetOwningStation(ent.Owner, args.Transform));
    }

    private void OnAiHolderParentChanged(Entity<StationAiHolderComponent> ent, ref EntParentChangedMessage args)
    {
        if (!TryComp<StationAiCoreComponent>(ent.Owner, out var core)
            || !_stationAi.TryGetHeld((ent.Owner, core), out var held))
            return;

        RegisterSiliconOnStation(held.Value, StationAiJobId, _station.GetOwningStation(ent.Owner, args.Transform));
    }

    private void OnAiParentChanged(Entity<StationAiHeldComponent> ent, ref EntParentChangedMessage args)
    {
        RegisterSiliconOnStation(ent.Owner, StationAiJobId, _station.GetOwningStation(ent.Owner, args.Transform));
    }

    private void OnMindAdded(Entity<MindContainerComponent> ent, ref MindAddedMessage args)
    {
        if (HasComp<BorgChassisComponent>(ent.Owner)
            && args.TransferEntity is { } previous
            && HasComp<StationAiHeldComponent>(previous))
        {
            return;
        }

        RegisterCrewSilicon(ent.Owner);
    }

    private void OnMindRemoved(Entity<MindContainerComponent> ent, ref MindRemovedMessage args)
    {
        var mindId = args.Mind.Owner;
        if (!_siliconManifestRecords.TryGetValue(mindId, out var record))
            return;

        if (args.TransferEntity is { } transfer && ShouldPreserveRecord(record, transfer))
            return;

        RemoveRecord(mindId, record);
    }

    private bool ShouldPreserveRecord(SiliconCrewManifestRecord record, EntityUid transfer)
    {
        if (record.JobId == StationAiJobId)
        {
            if (TryComp<AiRemoteControllerComponent>(transfer, out _))
                return true;

            return HasComp<StationAiHeldComponent>(transfer)
                && _station.GetOwningStation(transfer) == record.Station;
        }

        if (record.JobId == BorgJobId)
        {
            return HasComp<BorgChassisComponent>(transfer)
                && IsValidSiliconEntity(transfer, BorgJobId)
                && _station.GetOwningStation(transfer) == record.Station;
        }

        return false;
    }

    private void OnAiHeld(Entity<StationAiHeldComponent> ent, ref ComponentStartup args)
    {
        RegisterCrewSilicon(ent.Owner);
    }

    private void OnAiReleased(Entity<StationAiHeldComponent> ent, ref ComponentShutdown args)
    {
        if (!_mind.TryGetMind(ent.Owner, out var mindId, out _)
            || !_siliconManifestRecords.TryGetValue(mindId, out var record))
            return;

        RemoveRecord(mindId, record);
    }

    private void OnRoleChanged(RoleEvent ev)
    {
        if (_siliconManifestRecords.TryGetValue(ev.MindId, out var record))
        {
            if (!IsRecordEligible(ev.MindId, record.JobId))
                RemoveRecord(ev.MindId, record);
            return;
        }

        if (ev.Mind.OwnedEntity is { } owner)
            RegisterCrewSilicon(owner);
    }

    private void RegisterCrewSilicon(EntityUid uid)
    {
        var station = _station.GetOwningStation(uid);

        if (HasComp<BorgChassisComponent>(uid))
        {
            if (TryComp<AiRemoteControllerComponent>(uid, out var controller) && controller.AiHolder != null)
                return;

            RegisterSiliconOnStation(uid, BorgJobId, station);
        }
        else if (HasComp<StationAiHeldComponent>(uid))
        {
            RegisterSiliconOnStation(uid, StationAiJobId, station);
        }
    }

    private void RegisterSiliconOnStation(EntityUid uid, ProtoId<JobPrototype> jobId, EntityUid? station)
    {
        if (!_mind.TryGetMind(uid, out var mindId, out _))
            return;

        if (station is not { } stationId)
        {
            if (_siliconManifestRecords.TryGetValue(mindId, out var record) && record.JobId == jobId)
                RemoveRecord(mindId, record);

            return;
        }

        if (!TryRegisterSilicon(uid, stationId, jobId, out var previousStation))
            return;

        if (previousStation is { } previous && previous != stationId)
            _crewManifest.RefreshCrewManifest(previous);

        _crewManifest.RefreshCrewManifest(stationId);
    }

    private bool TryRegisterSilicon(EntityUid uid, EntityUid station, ProtoId<JobPrototype> jobId, out EntityUid? previousStation)
    {
        previousStation = null;

        if (!IsValidSiliconEntity(uid, jobId) || !IsCrewSiliconMind(uid, jobId, out var mindId))
            return false;

        if (_siliconManifestRecords.TryGetValue(mindId, out var existing))
        {
            if (existing.JobId != jobId)
                return false;

            var entry = BuildSiliconEntry(uid, existing.Job);
            var stationChanged = existing.Station != station;
            if (!stationChanged && EntriesEqual(existing.Entry, entry))
                return false;

            previousStation = stationChanged ? existing.Station : null;
            _siliconManifestRecords[mindId] = existing with { Station = station, Entry = entry };
            return true;
        }

        var job = _prototypes.Index(jobId);
        _siliconManifestRecords.Add(mindId, new SiliconCrewManifestRecord(station, jobId, job, BuildSiliconEntry(uid, job)));
        return true;
    }

    private bool IsValidSiliconEntity(EntityUid uid, ProtoId<JobPrototype> jobId)
    {
        if (jobId == BorgJobId)
        {
            if (!TryComp<BorgChassisComponent>(uid, out var chassis)
                || chassis.BrainEntity == null
                || !_npcFaction.IsMember(uid, NanoTrasenFactionId))
            {
                return false;
            }

            return !TryComp<AiRemoteControllerComponent>(uid, out var controller) || controller.AiHolder == null;
        }

        return jobId == StationAiJobId && HasComp<StationAiHeldComponent>(uid);
    }

    private static bool EntriesEqual(CrewManifestEntry a, CrewManifestEntry b)
    {
        return a.Name == b.Name
            && a.JobTitle == b.JobTitle
            && a.JobIcon == b.JobIcon
            && a.JobPrototype == b.JobPrototype;
    }

    private void RemoveRecord(EntityUid mindId, SiliconCrewManifestRecord record)
    {
        if (!_siliconManifestRecords.Remove(mindId))
            return;

        _crewManifest.RefreshCrewManifest(record.Station);
    }

    private void OnRenamed(ref EntityRenamedEvent args)
    {
        var isBorg = HasComp<BorgChassisComponent>(args.Uid);
        var isAi = HasComp<StationAiHeldComponent>(args.Uid);
        if ((!isBorg && !isAi)
            || !_mind.TryGetMind(args.Uid, out var mindId, out _)
            || !_siliconManifestRecords.TryGetValue(mindId, out var record)
            || (record.JobId == BorgJobId && !isBorg)
            || (record.JobId == StationAiJobId && !isAi))
        {
            return;
        }

        var entry = BuildSiliconEntry(args.Uid, record.Job);
        if (EntriesEqual(record.Entry, entry))
            return;

        _siliconManifestRecords[mindId] = record with { Entry = entry };
        _crewManifest.RefreshCrewManifest(record.Station);
    }

    private void OnStationGridAdded(StationGridAddedEvent ev)
    {
        _crewManifest.RefreshCrewManifest(ev.Station);
    }

    private void OnStationGridRemoved(StationGridRemovedEvent ev)
    {
        _crewManifest.RefreshCrewManifest(ev.Station);
    }

    private void OnRoundRestart(RoundRestartCleanupEvent ev)
    {
        _siliconManifestRecords.Clear();
    }

    private readonly record struct SiliconCrewManifestRecord(
        EntityUid Station,
        ProtoId<JobPrototype> JobId,
        JobPrototype Job,
        CrewManifestEntry Entry);

    #endregion
}
