using Content.Server.CrewManifest;
using Content.Server.Station.Systems;
using Content.Shared.CrewManifest;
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
        SubscribeLocalEvent<MindContainerComponent, MindAddedMessage>(OnMindAdded);
        SubscribeLocalEvent<MindContainerComponent, MindRemovedMessage>(OnMindRemoved);
        SubscribeLocalEvent<StationAiHeldComponent, ComponentStartup>(OnAiHeld);
        SubscribeLocalEvent<StationAiHeldComponent, ComponentShutdown>(OnAiReleased);
        SubscribeLocalEvent<RoleAddedEvent>(OnRoleAdded);
        SubscribeLocalEvent<RoleRemovedEvent>(OnRoleRemoved);
        SubscribeLocalEvent<EntityRenamedEvent>(OnRenamed);
    }

    private void OnCollectManifestEntries(CrewManifestEntriesCollectEvent args)
    {
        var borgJob = _prototypes.Index(BorgJobId);
        var stationAiJob = _prototypes.Index(StationAiJobId);

        var borgs = EntityQueryEnumerator<BorgChassisComponent, NpcFactionMemberComponent>();
        while (borgs.MoveNext(out var uid, out var chassis, out _))
        {
            if (chassis.BrainEntity == null
                || !_npcFaction.IsMember(uid, NanoTrasenFactionId)
                || !IsCrewSiliconMind(uid, borgJob)
                || _station.GetOwningStation(uid) != args.Station)
            {
                continue;
            }

            args.Entries.Add((borgJob, BuildSiliconEntry(uid, borgJob)));
        }

        var cores = EntityQueryEnumerator<StationAiCoreComponent>();
        while (cores.MoveNext(out var uid, out var core))
        {
            if (!_stationAi.TryGetHeld((uid, core), out var held)
                || !IsCrewSiliconMind(held.Value, stationAiJob)
                || _station.GetOwningStation(uid) != args.Station)
            {
                continue;
            }

            args.Entries.Add((stationAiJob, BuildSiliconEntry(held.Value, stationAiJob)));
        }
    }

    private bool IsCrewSiliconMind(EntityUid uid, ProtoId<JobPrototype> expectedJob)
    {
        if (!_mind.TryGetMind(uid, out var mindId, out _))
            return false;

        if (!_roles.MindHasRole<SiliconBrainRoleComponent>(mindId))
            return false;

        if (_roles.MindHasRole<SubvertedSiliconRoleComponent>(mindId))
            return false;

        return expectedJob == BorgJobId || _jobs.MindHasJobWithId(mindId, expectedJob);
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
        _crewManifest.RefreshCrewManifests();
    }

    private void OnMindAdded(Entity<MindContainerComponent> ent, ref MindAddedMessage args)
    {
        OnMindChanged(ent.Owner);
    }

    private void OnMindRemoved(Entity<MindContainerComponent> ent, ref MindRemovedMessage args)
    {
        OnMindChanged(ent.Owner);
    }

    private void OnMindChanged(EntityUid uid)
    {
        if (HasComp<BorgChassisComponent>(uid))
            _crewManifest.RefreshCrewManifests();
    }

    private void OnAiHeld(Entity<StationAiHeldComponent> ent, ref ComponentStartup args)
    {
        _crewManifest.RefreshCrewManifests();
    }

    private void OnAiReleased(Entity<StationAiHeldComponent> ent, ref ComponentShutdown args)
    {
        _crewManifest.RefreshCrewManifests();
    }

    private void OnRoleAdded(RoleAddedEvent ev)
    {
        OnRoleChanged(ev);
    }

    private void OnRoleRemoved(RoleRemovedEvent ev)
    {
        OnRoleChanged(ev);
    }

    private void OnRoleChanged(RoleEvent ev)
    {
        if (ev.Mind.OwnedEntity is { } owner
            && (HasComp<BorgChassisComponent>(owner) || HasComp<StationAiHeldComponent>(owner)))
        {
            _crewManifest.RefreshCrewManifests();
        }
    }

    private void OnRenamed(ref EntityRenamedEvent args)
    {
        if (HasComp<BorgChassisComponent>(args.Uid) || HasComp<StationAiHeldComponent>(args.Uid))
            _crewManifest.RefreshCrewManifests();
    }

    #endregion
}
