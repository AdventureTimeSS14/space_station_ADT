using Content.Shared.ActionBlocker;
using Content.Shared.ADT.Silicons.StationAiOverhaul;

namespace Content.Server.ADT.Silicons.StationAiOverhaul;

public sealed partial class StationAiProjectsSystem
{
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private ActionBlockerSystem _blocker = default!;

    private const StationAiProgramUiKey ProjectsKey = StationAiProgramUiKey.Projects;

    private void InitializeProjectsUi()
    {
        Subs.BuiEvents<StationAiProjectsComponent>(ProjectsKey, subs =>
        {
            subs.Event<BoundUIOpenedEvent>(OnProjectsOpened);
            subs.Event<AiProjectCommandMessage>(OnCommand);
            subs.Event<AiCpuAllocationMessage>(OnCpuAllocation);
        });
    }

    private bool CanAccess(Entity<StationAiProjectsComponent> brain, EntityUid actor) =>
        actor == brain.Owner && _ui.IsUiOpen(brain.Owner, ProjectsKey, actor) &&
        TryGetGrid(brain.Owner, out _) && _blocker.CanComplexInteract(actor);

    private void OnProjectsOpened(Entity<StationAiProjectsComponent> brain, ref BoundUIOpenedEvent args)
    {
        if (!CanAccess(brain, args.Actor))
        {
            _ui.CloseUi(brain.Owner, ProjectsKey, args.Actor);
            return;
        }

        brain.Comp.LastResources = null;
        if (brain.Comp.Connected)
            SendProjects(brain.Owner, brain.Comp);
    }

    private void OnCommand(Entity<StationAiProjectsComponent> brain, ref AiProjectCommandMessage args)
    {
        if (!brain.Comp.Connected || !CanAccess(brain, args.Actor) || !TryApplyCommand(brain.Comp, args))
            return;

        brain.Comp.Network.ProjectsDirty = true;
        SendNetworkProjects(brain.Comp);
    }

    private void OnCpuAllocation(Entity<StationAiProjectsComponent> brain, ref AiCpuAllocationMessage args)
    {
        if (!brain.Comp.Connected || brain.Comp.ExtensionCpuFactor <= 0 || !CanAccess(brain, args.Actor))
            return;

        var data = brain.Comp;
        if (args.SciencePercent is < 0 or > 100 || args.CargoPercent is < 0 or > 100 ||
            args.SciencePercent == data.SciencePercent && args.CargoPercent == data.CargoPercent ||
            args.SciencePercent + args.CargoPercent + data.AiUsedPercent > 100)
            return;

        data.SciencePercent = args.SciencePercent;
        data.CargoPercent = args.CargoPercent;
        SendNetworkProjects(data);
    }

    private void SendNetworkProjects(StationAiProjectsComponent data)
    {
        foreach (var (brain, member) in data.Network.Brains)
        {
            if (member.Connected)
                SendHud(brain, member);
            if (member.Connected && _ui.IsUiOpen(brain, ProjectsKey, brain))
                SendProjects(brain, member);
        }
        data.Network.ProjectsDirty = false;
    }

    private static AiProjectResources GetResources(StationAiProjectsComponent data) =>
        new()
        {
            Cpu = data.Cpu,
            Ram = data.Ram,
            UsedRam = data.UsedRam,
            UsedCpuPercent = data.UsedCpuPercent,
            SciencePercent = data.SciencePercent,
            CargoPercent = data.CargoPercent,
            Exchange = data.Exchange,
            ActiveConversion = data.Projects[AiProjectId.Compression].Running ? AiProjectId.Compression :
                data.Projects[AiProjectId.MemoryComputing].Running ? AiProjectId.MemoryComputing : null,
            Cabinets = data.Modifier(AiModifier.GridInventory) > 0 ? data.Cabinets : null,
            Faults = data.Modifier(AiModifier.FaultReport) > 0 ? data.Faults : null,
            PeakTemperature = data.Modifier(AiModifier.ThermalAlarm) > 0 && data.Cabinets > 0 ? data.PeakTemperature : null,
            Load = data.Modifier(AiModifier.LoadForecast) > 0 ? data.Load : null,
        };

    private void SendProjects(EntityUid brain, StationAiProjectsComponent data)
    {
        var resources = GetResources(data);
        var full = data.LastResources == null;
        AiProjectsUpdateMessage? message = data.LastResources != resources ? new() : null;
        if (full || data.Network.ProjectsDirty)
            AddProjectChanges(data, full, ref message);

        if (message == null)
            return;

        data.LastResources = resources;
        message.Resources = resources;
        _ui.ServerSendUiMessage(brain, ProjectsKey, message, brain);
    }

    private void AddProjectChanges(StationAiProjectsComponent data, bool full, ref AiProjectsUpdateMessage? message)
    {
        foreach (var (id, state) in data.Projects)
        {
            var view = GetProjectView(data, id, state);
            if (!full && data.LastViews.GetValueOrDefault(id) == view)
                continue;

            message ??= new AiProjectsUpdateMessage();
            message.Projects.Add(view);
            data.LastViews[id] = view;
        }
    }

    private AiProjectView GetProjectView(StationAiProjectsComponent data, AiProjectId id, AiProjectProgress state)
    {
        var def = Catalog[id];
        var recharging = state.Researched && def.Recharge > 0;
        var progress = state.Researched && !recharging ? def.Cost : state.Progress;
        if (recharging && SharesBorgRecharge(data, id))
            progress = Battery(data, id).Progress;

        var unlocked = Unlocked(data, def);
        return new AiProjectView(id, progress, recharging ? def.Recharge : def.Cost,
            unlocked, state.Researched, state.Running, recharging ? Battery(data, id).Charges : 0,
            state.Allocation, state.Priority, CanAllocate(data, def, unlocked), data.Capacity(id), WorkRate(data, recharging));
    }
}
