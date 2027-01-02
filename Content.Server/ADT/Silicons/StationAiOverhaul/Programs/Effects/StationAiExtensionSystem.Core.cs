using System.Linq;
using Content.Server.Destructible;
using Content.Server.Power.Components;
using Content.Server.Silicons.Laws;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Database;
using Content.Shared.Destructible;
using Content.Shared.Power.Components;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Silicons.Laws.Components;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Station;
using Robust.Shared.Containers;

namespace Content.Server.ADT.Silicons.StationAiOverhaul;

public sealed partial class StationAiExtensionSystem
{
    [Dependency] private SharedPowerReceiverSystem _power = default!;
    [Dependency] private SiliconLawSystem _laws = default!;
    [Dependency] private SharedStationSystem _stations = default!;

    private void InitializeCore()
    {
        SubscribeLocalEvent<StationAiCoreComponent, StationAiCoreFailureEvent>(OnCoreFailure);
        SubscribeLocalEvent<StationAiHolderComponent, DestructionEventArgs>(OnCoreDestroyed);
        SubscribeLocalEvent<StationAiExtensionComponent, SiliconLawsChangedEvent>(OnLawsChanged);
        SubscribeLocalEvent<StationAiExtensionComponent, EntGotRemovedFromContainerMessage>(OnCoreDetached);
    }

    public void UpdateResources(EntityUid brain, StationAiProjectsComponent projects, float seconds)
    {
        var banking = projects.Connected && projects.ExtensionCpuFactor > 0 && projects.Projects[AiProjectId.ComputeBank].Running;
        if (!TryComp<StationAiExtensionComponent>(brain, out var data))
        {
            if (!banking)
                return;
            data = AddComp<StationAiExtensionComponent>(brain);
        }
        projects.ExtensionCpuFactor = CpuFactor(data, projects);
        if (banking && data.Reserve < AiProjects.ReserveCapacity)
            data.Reserve = Math.Min(AiProjects.ReserveCapacity, data.Reserve +
                AiProjects.WorkPerSecond(projects.LocalCpu, Math.Clamp(100 - projects.UsedCpuPercent, 0, 100), 1f) * seconds);
    }

    private float CpuFactor(StationAiExtensionComponent data, StationAiProjectsComponent projects)
    {
        if (data.Dormant)
            return 0f;
        if (data.OverdriveUntil <= _timing.CurTime)
            return 1f;
        return 1f + projects.Modifier(AiModifier.OverdriveCpuBoost);
    }

    private void OnCoreDetached(Entity<StationAiExtensionComponent> ent, ref EntGotRemovedFromContainerMessage args)
    {
        if (ent.Comp.SleepingCore != args.Container.Owner || TerminatingOrDeleted(ent))
            return;

        RestoreCore(ent.Comp);
        ApplyDormancy(ent, ent.Comp, false);
    }

    internal void UpdateLawHistory(EntityUid brain, bool enabled)
    {
        var data = EnsureComp<StationAiExtensionComponent>(brain);
        if (enabled)
            RecordLaws(brain, data);
        else
            data.LastLaws.Clear();
    }

    private void OnLawsChanged(Entity<StationAiExtensionComponent> ent, ref SiliconLawsChangedEvent args)
    {
        if (_projects.IsRunning(ent, AiProjectId.LawHistory))
            RecordLaws(ent, ent.Comp);
    }

    private void RecordLaws(EntityUid brain, StationAiExtensionComponent data)
    {
        if (!HasComp<SiliconLawBoundComponent>(brain))
            return;
        var current = _laws.GetLaws(brain).Laws.Select(l =>
            $"{l.LawIdentifierOverride ?? l.Order.ToString()}. {(Loc.TryGetString(l.LawString, out var text) ? text : l.LawString)}").ToList();
        if (current.SequenceEqual(data.LastLaws))
            return;
        var before = data.LastLaws;
        for (var i = 0; i < Math.Max(before.Count, current.Count); i++)
        {
            var old = i < before.Count ? before[i] : "";
            var next = i < current.Count ? current[i] : "";
            if (old == next)
                continue;
            data.LawHistory.Add(Loc.GetString("adt-ai-law-change", ("time", $"{(int) _timing.CurTime.TotalMinutes}:{_timing.CurTime.Seconds:00}"),
                ("old", old), ("new", next)));
        }
        var limit = (int) Comp<StationAiProjectsComponent>(brain).Modifier(AiModifier.LawHistoryLimit);
        if (data.LawHistory.Count > limit)
            data.LawHistory.RemoveRange(0, data.LawHistory.Count - limit);
        data.LastLaws = current;
    }

    private void SpendReserve(EntityUid brain, AiProjectId id)
    {
        if (_projects.IsRunning(brain, AiProjectId.ComputeBank) &&
            TryComp<StationAiExtensionComponent>(brain, out var data))
            _projects.TrySpendReserve(brain, id, ref data.Reserve);
    }

    public void SetDormant(EntityUid brain, StationAiExtensionComponent data, bool dormant)
    {
        if (data.Dormant == dormant || !_ai.TryGetCore(brain, out var core))
            return;
        if (dormant)
        {
            data.SleepingCore = core.Owner;
            if (TryComp<ApcPowerReceiverBatteryComponent>(core, out var battery))
            {
                data.SavedIdleLoad = battery.IdleLoad;
                var multiplier = Comp<StationAiProjectsComponent>(brain).Modifier(AiModifier.DormantIdleLoad);
                _power.SetBatteryIdleLoad(core, battery.IdleLoad * multiplier, battery);
            }
            _projects.SuspendPrograms(brain);
            _ai.SwitchRemoteEntityMode((core.Owner, core.Comp), false);
        }
        else
        {
            RestoreCore(data);
            _ai.SwitchRemoteEntityMode((core.Owner, core.Comp), true);
        }
        ApplyDormancy(brain, data, dormant);
    }

    private void ApplyDormancy(EntityUid brain, StationAiExtensionComponent data, bool dormant)
    {
        data.Dormant = dormant;
        var projects = Comp<StationAiProjectsComponent>(brain);
        projects.ExtensionCpuFactor = CpuFactor(data, projects);
        var display = EnsureComp<StationAiSensorDisplayComponent>(brain);
        display.Dormant = dormant;
        Dirty(brain, display);
    }

    private void RestoreCore(StationAiExtensionComponent data)
    {
        if (data.SleepingCore is { } sleeping && !TerminatingOrDeleted(sleeping) &&
            TryComp<ApcPowerReceiverBatteryComponent>(sleeping, out var battery))
            _power.SetBatteryIdleLoad(sleeping, data.SavedIdleLoad, battery);
        data.SleepingCore = null;
    }

    private void OnCoreFailure(Entity<StationAiCoreComponent> ent, ref StationAiCoreFailureEvent args)
    {
        if (!args.Handled)
            args.Handled = TryTransferToBackup(ent);
    }

    private void OnCoreDestroyed(Entity<StationAiHolderComponent> ent, ref DestructionEventArgs args)
    {
        if (TryComp<StationAiCoreComponent>(ent, out var core))
            TryTransferToBackup((ent, core));
    }

    private bool TryTransferToBackup(Entity<StationAiCoreComponent> source)
    {
        if (!_ai.TryGetHeld((source.Owner, source.Comp), out var brain) ||
            !TryComp<StationAiProjectsComponent>(brain, out var projects) || !projects.Connected ||
            projects.ExtensionCpuFactor <= 0 || !projects.Projects[AiProjectId.BackupCore].Running ||
            Transform(source).GridUid is not { } grid)
            return false;

        var station = _stations.GetOwningStation(source);
        var cores = EntityQueryEnumerator<StationAiCoreComponent, TransformComponent>();
        while (cores.MoveNext(out var target, out _, out var xform))
        {
            if (target == source.Owner || TerminatingOrDeleted(target) || xform.GridUid != grid || !xform.Anchored ||
                _stations.GetOwningStation(target, xform) != station || !_power.IsPowered(target) ||
                TryComp<DestructibleComponent>(target, out var structure) && structure.IsBroken ||
                !_containers.TryGetContainer(target, StationAiCoreComponent.Container, out var container) || container.Count != 0 ||
                !_containers.Insert(brain.Value, container))
                continue;

            _effects.SendTelemetry(brain.Value, Loc.GetString("adt-ai-backup-transferred", ("target", target)));
            _adminLog.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(brain)} transferred from {ToPrettyString(source)} to {ToPrettyString(target)}");
            return true;
        }
        return false;
    }
}

public sealed partial class StationAiProjectsSystem
{
    internal bool TrySpendReserve(EntityUid brain, AiProjectId id, ref float reserve)
    {
        if (!TryComp<StationAiProjectsComponent>(brain, out var data) || !Catalog.TryGetValue(id, out var def) ||
            !TryGetGrid(brain, out _) || !data.Connected || !CanAllocate(data, id) || reserve <= 0)
            return false;
        var state = data.Projects[id];
        var amount = Math.Min(reserve, (state.Researched ? def.Recharge : def.Cost) - state.Progress);
        if (amount <= 0)
            return false;
        reserve -= amount;
        Advance(data, 0f, id, amount);
        return true;
    }

    internal void SuspendPrograms(EntityUid brain)
    {
        var data = Comp<StationAiProjectsComponent>(brain);
        data.SciencePercent = 0;
        data.CargoPercent = 0;
        data.Network.ProjectsDirty = true;
        var refreshBorgs = false;
        foreach (var (id, state) in data.Projects)
        {
            state.Allocation = 0;
            if (!state.Running)
                continue;

            state.Running = false;
            var def = Catalog[id];
            ApplyNetworkEffects(data, def, false);
            refreshBorgs |= def.Branch == AiProjectBranch.Borg;
        }
        RebuildNetworkModifiers(data);
        if (refreshBorgs)
            _effects.RefreshBorgPrograms();
        data.ExtensionCpuFactor = 0f;
    }
}
