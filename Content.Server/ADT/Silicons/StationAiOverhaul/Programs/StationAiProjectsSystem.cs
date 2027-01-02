using Content.Server.Destructible;
using Content.Server.Station.Systems;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Mobs.Systems;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Silicons.StationAi;
using Robust.Shared.Containers;

namespace Content.Server.ADT.Silicons.StationAiOverhaul;

public sealed partial class StationAiProjectsSystem : EntitySystem
{
    [Dependency] private SharedStationAiSystem _ai = default!;
    [Dependency] private StationAiEffectsSystem _effects = default!;
    [Dependency] private SharedPowerReceiverSystem _power = default!;
    [Dependency] private MobStateSystem _mob = default!;

    public IReadOnlyDictionary<AiProjectId, AiProjectDefinition> Catalog => _ai.ProjectCatalog;

    public float Modifier(EntityUid brain, AiModifier kind)
    {
        var value = CompOrNull<StationAiProjectsComponent>(brain)?.Modifier(kind) ?? 0f;
        return value > 0 && TryGetGrid(brain, out _) ? value : 0f;
    }

    public override void Initialize()
    {
        base.Initialize();
        InitializeProjectsUi();
        InitializeHud();
        SubscribeLocalEvent<StationAiBrainComponent, MapInitEvent>(OnBrainInit);
        SubscribeLocalEvent<StationAiProjectsComponent, EntGotRemovedFromContainerMessage>(OnDetached);
        SubscribeLocalEvent<StationAiProjectsComponent, EntGotInsertedIntoContainerMessage>(OnAttached);
        SubscribeLocalEvent<StationAiProjectsComponent, ComponentShutdown>(OnBrainShutdown);
        SubscribeLocalEvent<StationGridAddedEvent>(OnStationGridAdded);
    }

    private void OnBrainInit(Entity<StationAiBrainComponent> ent, ref MapInitEvent args)
    {
        var data = EnsureComp<StationAiProjectsComponent>(ent);
        data.Catalog = Catalog;
        InitializeProjects(data.Network);
    }

    private void InitializeProjects(StationAiProjectNetwork network)
    {
        if (network.Projects.Count != 0)
            return;

        foreach (var id in Catalog.Keys)
            network.Projects.Add(id, new AiProjectProgress());
    }

    private void OnAttached(Entity<StationAiProjectsComponent> ent, ref EntGotInsertedIntoContainerMessage args)
    {
        ent.Comp.LastHud = null;
        ent.Comp.HudRequestAnswered = false;
        if (HasComp<StationAiCoreComponent>(args.Container.Owner) && Transform(args.Container.Owner).GridUid is { } grid)
        {
            BindNetwork(ent, _stations.GetOwningStation(grid) ?? grid);
            ent.Comp.Network.Brains.Add(ent);
        }
    }

    private void OnBrainShutdown(Entity<StationAiProjectsComponent> ent, ref ComponentShutdown args)
    {
        ent.Comp.Network.Brains.Remove(ent);
        _borgProgramsDirty |= ent.Comp.Connected;
    }

    private void OnStationGridAdded(StationGridAddedEvent args)
    {
        if (!TryComp<StationAiProjectNetworkComponent>(args.GridId, out var gridNetwork) ||
            gridNetwork.Network.Owner != args.GridId || HasComp<StationAiProjectNetworkComponent>(args.Station))
            return;

        AddComp<StationAiProjectNetworkComponent>(args.Station).Network = gridNetwork.Network;
        gridNetwork.Network.Owner = args.Station;
        RemComp<StationAiProjectNetworkComponent>(args.GridId);
    }

    private void BindNetwork(Entity<StationAiProjectsComponent> brain, EntityUid owner)
    {
        if (!TryComp<StationAiProjectNetworkComponent>(owner, out var network))
        {
            network = AddComp<StationAiProjectNetworkComponent>(owner);
            if (brain.Comp.Network.Owner == null)
                network.Network = brain.Comp.Network;
            network.Network.Owner = owner;
            InitializeProjects(network.Network);
        }
        if (brain.Comp.Network == network.Network)
            return;

        _borgProgramsDirty |= Disconnect(brain, brain.Comp);
        brain.Comp.Network = network.Network;
        brain.Comp.LastResources = null;
        brain.Comp.LastViews.Clear();
    }

    internal void SetNetworkProgram(StationAiProjectsComponent data, AiProjectId id, bool enabled)
    {
        data.Network.ProjectsDirty = true;
        var def = Catalog[id];
        if (def.Toggle)
            RebuildNetworkModifiers(data);
        ApplyNetworkEffects(data, def, enabled);
        if (def is { Toggle: true, Branch: AiProjectBranch.Borg })
            _effects.RefreshBorgPrograms();
    }

    private void ApplyNetworkEffects(StationAiProjectsComponent data, AiProjectDefinition def, bool enabled)
    {
        foreach (var (brain, member) in data.Network.Brains)
        {
            if (member.Connected && !TerminatingOrDeleted(brain))
                _effects.SetProgram(brain, def, enabled);
        }
    }

    private static void RebuildNetworkModifiers(StationAiProjectsComponent data)
    {
        foreach (var (_, member) in data.Network.Brains)
            member.RebuildModifiers();
    }

    private void OnDetached(Entity<StationAiProjectsComponent> ent, ref EntGotRemovedFromContainerMessage args)
    {
        ent.Comp.LastHud = null;
        ent.Comp.HudRequestAnswered = false;
        if (TerminatingOrDeleted(ent))
            return;
        if (Disconnect(ent, ent.Comp))
            _effects.RefreshBorgPrograms();
        SendHud(ent, ent.Comp);
    }

    internal bool TryGetGrid(EntityUid brain, out EntityUid grid) => TryGetGrid(brain, out grid, out _);

    private bool TryGetGrid(EntityUid brain, out EntityUid grid, out EntityUid coreUid)
    {
        grid = default;
        coreUid = default;
        if (!HasComp<StationAiBrainComponent>(brain) || !HasComp<StationAiHeldComponent>(brain) ||
            _mob.IsIncapacitated(brain) || !_ai.TryGetCore(brain, out var core) ||
            !_power.IsPowered(core.Owner) ||
            TryComp<DestructibleComponent>(core.Owner, out var structure) && structure.IsBroken ||
            Transform(core.Owner).GridUid is not { } gridUid)
            return false;

        grid = gridUid;
        coreUid = core.Owner;
        return true;
    }

    internal void Connect(EntityUid brain, StationAiProjectsComponent data, EntityUid grid)
    {
        data.ConnectedGrid = grid;
        data.PhysicalCpu = CoreCpu;
        data.PhysicalRam = CoreRam;
        data.Network.Brains.Add((brain, data));
        data.RebuildModifiers();
        SyncPrograms(brain, data);
    }

    private bool Disconnect(EntityUid brain, StationAiProjectsComponent data)
    {
        _ui.CloseUi(brain, ProjectsKey, brain);
        data.Network.Brains.Remove((brain, data));
        if (!data.Connected)
            return false;

        data.ConnectedGrid = null;
        data.PhysicalCpu = 0;
        data.PhysicalRam = 0;
        SyncPrograms(brain, data);
        return true;
    }

    private void SyncPrograms(EntityUid brain, StationAiProjectsComponent data)
    {
        foreach (var (id, state) in data.Projects)
        {
            if (state.Running || state.Researched && Catalog[id].Recharge > 0)
                _effects.SetProgram(brain, Catalog[id], data.Connected);
        }
    }

    public bool IsRunning(EntityUid brain, AiProjectId id) =>
        TryComp<StationAiProjectsComponent>(brain, out var data) && data.Connected &&
        data.ExtensionCpuFactor > 0 && data.Projects.TryGetValue(id, out var state) && state.Running && TryGetGrid(brain, out _);

    private static AiProjectProgress Battery(StationAiProjectsComponent data, AiProjectId id) =>
        data.Projects[id == AiProjectId.ChargeApc ? AiProjectId.ChargeBorg : id];

    private static bool SharesBorgRecharge(StationAiProjectsComponent data, AiProjectId id) =>
        id == AiProjectId.ChargeApc && data.Projects[AiProjectId.ChargeBorg].Researched;

    internal static bool HasCharge(StationAiProjectsComponent data, AiProjectId id) =>
        data.Catalog.TryGetValue(id, out var def) && def.Recharge > 0 &&
        data.Projects[id].Researched && Battery(data, id).Charges > 0;

    public bool CanUseAbility(EntityUid brain, AiProjectId id) =>
        TryComp<StationAiProjectsComponent>(brain, out var data) && data.Connected &&
        data.ExtensionCpuFactor > 0 && HasCharge(data, id) && TryGetGrid(brain, out _);

    public bool TryConsumeCharge(EntityUid brain, AiProjectId id)
    {
        if (!CanUseAbility(brain, id))
            return false;

        var data = Comp<StationAiProjectsComponent>(brain);
        Battery(data, id).Charges--;
        data.Network.ReserveJobs = null;
        data.Network.ProjectsDirty = true;
        var target = data.Projects[SharesBorgRecharge(data, id) ? AiProjectId.ChargeBorg : id];
        var autoRecharge = (int) data.Modifier(AiModifier.AutoRecharge);
        if (target.Allocation == 0 && autoRecharge > 0)
            target.Allocation = Math.Min(autoRecharge, 100 - data.UsedCpuPercent);
        return true;
    }

    private bool Unlocked(StationAiProjectsComponent data, AiProjectDefinition def) =>
        def.Requires is not { } prerequisite || data.Projects[ProtoMan.Index(prerequisite).Number].Researched;

    internal AiProjectId[] GetReserveJobs(StationAiProjectsComponent data)
    {
        if (data.Network.ReserveJobs is { } cached)
            return cached;

        var jobs = new List<AiProjectId>();
        foreach (var id in data.Projects.Keys)
        {
            if (CanAllocate(data, id))
                jobs.Add(id);
        }

        return data.Network.ReserveJobs = jobs.ToArray();
    }

    internal bool CanAllocate(StationAiProjectsComponent data, AiProjectId id)
    {
        var def = Catalog[id];
        return CanAllocate(data, def, Unlocked(data, def));
    }

    private static bool CanAllocate(StationAiProjectsComponent data, AiProjectDefinition def, bool unlocked)
    {
        var id = def.Number;
        if (!data.Projects[id].Researched)
            return unlocked;

        return def.Recharge > 0 && !SharesBorgRecharge(data, id) && Battery(data, id).Charges < data.Capacity(id);
    }

    private bool TryApplyCommand(StationAiProjectsComponent data, AiProjectCommandMessage msg)
    {
        var id = msg.Project;
        if (data.ExtensionCpuFactor <= 0 || !Catalog.TryGetValue(id, out var def))
            return false;

        var state = data.Projects[id];
        if (msg.Command == AiProjectCommand.Allocate)
        {
            if (msg.Value is < 0 or > 100 || state.Allocation == msg.Value || !CanAllocate(data, def, Unlocked(data, def)) ||
                data.UsedCpuPercent - state.Allocation + msg.Value > 100)
                return false;

            state.Allocation = msg.Value;
            return true;
        }

        if (!state.Researched || !def.Toggle)
            return false;

        switch (msg.Command)
        {
            case AiProjectCommand.Priority when msg.Value is >= 1 and <= 3 && state.Priority != msg.Value:
                state.Priority = msg.Value;
                return true;
            case AiProjectCommand.Start when !state.Running:
                if (GetResources(data).StartBlocker(def) != null)
                    return false;
                state.Running = true;
                SetNetworkProgram(data, id, true);
                return true;
            case AiProjectCommand.Stop when state.Running:
                Stop(data, id, state);
                EnforceMemory(data);
                return true;
            default:
                return false;
        }
    }

    private void Stop(StationAiProjectsComponent data, AiProjectId id, AiProjectProgress state)
    {
        state.Running = false;
        SetNetworkProgram(data, id, false);
    }

    private void EnforceMemory(StationAiProjectsComponent data)
    {
        var compression = data.Projects[AiProjectId.Compression];
        if (data.Cpu <= 0 && compression.Running)
            Stop(data, AiProjectId.Compression, compression);

        var deficit = data.UsedRam - data.Ram;
        for (var priority = 1; deficit > 0 && priority <= 3; priority++)
        {
            foreach (var (id, state) in data.Projects)
            {
                if (!state.Running || state.Priority != priority || Catalog[id].Ram == 0)
                    continue;
                deficit -= data.Exchange.RamCost(Catalog[id]);
                Stop(data, id, state);
                if (deficit <= 0)
                    break;
            }
        }
    }

    private static float WorkRate(StationAiProjectsComponent data, bool recharge) =>
        1f + data.Modifier(recharge ? AiModifier.ChargeAcceleration : AiModifier.ProjectAcceleration);

    private void Advance(StationAiProjectsComponent data, float seconds, AiProjectId? reserveTarget = null, float reserve = 0f)
    {
        var researchRate = WorkRate(data, false);
        var rechargeRate = WorkRate(data, true);
        var released = 0;
        var borg = data.Projects[AiProjectId.ChargeBorg];
        var apc = data.Projects[AiProjectId.ChargeApc];
        foreach (var (id, state) in data.Projects)
        {
            if (state.Allocation == 0 && reserveTarget != id)
                continue;

            data.Network.ProjectsDirty = true;
            var def = Catalog[id];
            state.Progress += AiProjects.WorkPerSecond(data.Cpu, state.Allocation, state.Researched ? rechargeRate : researchRate) * seconds;
            if (reserveTarget == id)
                state.Progress += reserve;
            if (state.Researched)
            {
                var battery = Battery(data, id);
                var capacity = data.Capacity(id);
                while (state.Progress >= def.Recharge && battery.Charges < capacity)
                {
                    state.Progress -= def.Recharge;
                    battery.Charges++;
                }
                if (battery.Charges >= capacity)
                {
                    data.Network.ReserveJobs = null;
                    state.Progress = 0;
                    released += state.Allocation;
                    state.Allocation = 0;
                }
                continue;
            }

            if (state.Progress < def.Cost)
                continue;
            state.Researched = true;
            data.Network.ReserveJobs = null;
            if (!def.Toggle && def.Modifiers.Count > 0)
            {
                RebuildNetworkModifiers(data);
                if (def.Branch == AiProjectBranch.Borg)
                    _effects.RefreshBorgPrograms();
            }
            state.Progress = 0;
            released += state.Allocation;
            state.Allocation = 0;
            if (def.Recharge == 0)
                continue;

            if (id is not (AiProjectId.ChargeBorg or AiProjectId.ChargeApc) || !borg.Researched || !apc.Researched)
                Battery(data, id).Charges = data.Capacity(id);

            SetNetworkProgram(data, id, true);
        }

        if (borg.Researched && apc.Researched && (apc.Progress > 0 || apc.Allocation > 0))
        {
            borg.Progress = apc.Progress;
            borg.Allocation = apc.Allocation;
            apc.Progress = 0;
            apc.Allocation = 0;
        }

        if (released > 0 && data.Modifier(AiModifier.CpuScheduler) > 0)
        {
            foreach (var state in data.Projects.Values)
            {
                if (state.Allocation == 0 || state.Researched)
                    continue;
                state.Allocation += released;
                break;
            }
        }
    }
}
