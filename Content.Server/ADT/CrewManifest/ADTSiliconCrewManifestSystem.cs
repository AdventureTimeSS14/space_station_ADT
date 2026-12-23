using Content.Server.CrewManifest;
using Content.Server.Station.Systems;
using Content.Shared.ADT.Radio;
using Content.Shared.ADT.Radio.Components;
using Content.Shared.ADT.Silicons.Borgs.Components;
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
        SubscribeLocalEvent<StationAiHolderComponent, EntParentChangedMessage>(OnAiHolderParentChanged);
        SubscribeLocalEvent<StationAiHeldComponent, EntParentChangedMessage>(OnAiParentChanged);
        SubscribeLocalEvent<MindContainerComponent, MindAddedMessage>(OnMindAdded);
        SubscribeLocalEvent<MindContainerComponent, MindRemovedMessage>(OnMindRemoved);
        SubscribeLocalEvent<StationAiHeldComponent, ComponentStartup>(OnAiHeld);
        SubscribeLocalEvent<StationAiHeldComponent, ComponentShutdown>(OnAiReleased);
        SubscribeLocalEvent<RoleAddedEvent>(OnRoleChanged);
        SubscribeLocalEvent<RoleRemovedEvent>(OnRoleChanged);
        SubscribeLocalEvent<EntityRenamedEvent>(OnRenamed);
        SubscribeLocalEvent<RadioJobIconComponent, RadioJobIconUpdatedEvent>(OnRadioJobIconUpdated);
        SubscribeLocalEvent<StationGridAddedEvent>(OnStationGridAdded);
        SubscribeLocalEvent<StationGridRemovedEvent>(OnStationGridRemoved);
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
                || TryComp<AiRemoteControllerComponent>(uid, out var controller) && controller.AiHolder != null
                || !IsCrewSiliconMind(uid, borgJob, out _)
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
                || !IsCrewSiliconMind(held.Value, stationAiJob, out _)
                || _station.GetOwningStation(uid) != args.Station)
            {
                continue;
            }

            args.Entries.Add((stationAiJob, BuildSiliconEntry(held.Value, stationAiJob)));
        }
    }

    private bool IsCrewSiliconMind(EntityUid uid, ProtoId<JobPrototype> expectedJob, out EntityUid mindId)
    {
        if (!TryGetSiliconMind(uid, expectedJob, out mindId))
            return false;

        if (!_roles.MindHasRole<SiliconBrainRoleComponent>(mindId))
            return false;

        if (_roles.MindHasRole<SubvertedSiliconRoleComponent>(mindId))
            return false;

        return expectedJob == BorgJobId || _jobs.MindHasJobWithId(mindId, expectedJob);
    }

    private bool TryGetSiliconMind(EntityUid uid, ProtoId<JobPrototype> expectedJob, out EntityUid mindId)
    {
        if (_mind.TryGetMind(uid, out mindId, out _))
            return true;

        if (expectedJob == StationAiJobId
            && TryComp<StationAiHeldComponent>(uid, out var held)
            && held.CurrentConnectedEntity is { } device
            && TryComp<AiRemoteControllerComponent>(device, out var controller)
            && controller.LinkedMind is { } linkedMind)
        {
            mindId = linkedMind;
            return true;
        }

        mindId = default;
        return false;
    }

    private CrewManifestEntry BuildSiliconEntry(EntityUid uid, JobPrototype job)
    {
        var icon = job.Icon.ToString();
        if (TryComp<RadioJobIconOverrideComponent>(uid, out var iconOverride))
            icon = iconOverride.IconId.Id;

        return new CrewManifestEntry(
            MetaData(uid).EntityName,
            job.LocalizedName,
            icon,
            job.ID);
    }

    #region Refreshing the manifest

    private void OnParentChanged(Entity<BorgChassisComponent> ent, ref EntParentChangedMessage args)
    {
        _crewManifest.RefreshCrewManifests();
    }

    private void OnAiHolderParentChanged(Entity<StationAiHolderComponent> ent, ref EntParentChangedMessage args)
    {
        _crewManifest.RefreshCrewManifests();
    }

    private void OnAiParentChanged(Entity<StationAiHeldComponent> ent, ref EntParentChangedMessage args)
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
        if (HasComp<BorgChassisComponent>(uid) || HasComp<StationAiHeldComponent>(uid))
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

    private void OnRadioJobIconUpdated(EntityUid uid, RadioJobIconComponent component, ref RadioJobIconUpdatedEvent args)
    {
        if (HasComp<BorgChassisComponent>(uid))
            _crewManifest.RefreshCrewManifests();
    }

    private void OnStationGridAdded(StationGridAddedEvent ev)
    {
        _crewManifest.RefreshCrewManifests();
    }

    private void OnStationGridRemoved(StationGridRemovedEvent ev)
    {
        _crewManifest.RefreshCrewManifests();
    }

    #endregion
}
