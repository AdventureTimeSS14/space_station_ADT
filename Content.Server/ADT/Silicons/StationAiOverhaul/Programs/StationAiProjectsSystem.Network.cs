using Content.Server.Research.Systems;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Cargo;
using Content.Shared.Cargo.Components;
using Content.Shared.Research.Components;
using Content.Shared.Station;
using Microsoft.Extensions.ObjectPool;

namespace Content.Server.ADT.Silicons.StationAiOverhaul;

public sealed partial class StationAiProjectsSystem
{
    [Dependency] private ResearchSystem _research = default!;
    [Dependency] private SharedStationSystem _stations = default!;
    [Dependency] private SharedCargoSystem _cargo = default!;
    [Dependency] private StationAiExtensionSystem _extensions = default!;

    private const float CoreCpu = 1f;
    private const int CoreRam = 1;
    private const double PointsPerTerahertz = 0.05;
    private const double MaxPointsPerSecond = 250;
    private const double CreditsPerTerahertz = 0.025;
    private const float LinearMiningLimit = 80f;
    private const float UpdateInterval = 1f;

    private float _elapsed;
    private bool _borgProgramsDirty;
    private readonly Dictionary<EntityUid, GridResources> _grids = new();
    private readonly ObjectPool<GridResources> _resources = ObjectPool.Create<GridResources>();

    private sealed class GridResources : IResettable
    {
        public readonly List<(EntityUid Brain, StationAiProjectsComponent Data, int? DebugResources)> Brains = new();
        public readonly List<StationAiServerComponent> Cabinets = new();
        public readonly HashSet<EntityUid> Grids = new();
        public EntityUid? ResearchServer;
        public float Cpu;
        public int Ram;
        public int Faults;
        public float PeakTemperature = float.MinValue;
        public float Load;

        public bool NeedsResearchServer => Brains.Count == 0 ? Cpu > 0f : Brains[0].Data.SciencePercent > 0;

        public bool TryReset()
        {
            Brains.Clear();
            Cabinets.Clear();
            Grids.Clear();
            ResearchServer = null;
            Cpu = Load = 0f;
            Ram = Faults = 0;
            PeakTemperature = float.MinValue;
            return true;
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        _elapsed += frameTime;
        if (_elapsed < UpdateInterval)
            return;

        var seconds = _elapsed;
        _elapsed = 0;
        CollectServers();
        CollectBrains();
        if (_borgProgramsDirty)
        {
            _borgProgramsDirty = false;
            _effects.RefreshBorgPrograms();
        }
        else
            _effects.UpdateLinkedBorgs();

        foreach (var pool in _grids.Values)
        {
            if (!pool.NeedsResearchServer)
                continue;

            AssignResearchServers();
            break;
        }

        foreach (var (owner, pool) in _grids)
        {
            if (pool.Brains.Count == 0)
                PayResearch(pool.ResearchServer, pool.Cpu, 0f, seconds);
            else
            {
                Distribute(pool, seconds);
                UpdateProjects(owner, pool, seconds);
                UpdateCabinetsAndUi(pool);
            }
            _resources.Return(pool);
        }
        _grids.Clear();
        _extensions.RefreshExtensions();
    }

    private void CollectServers()
    {
        var servers = EntityQueryEnumerator<StationAiServerComponent, TransformComponent>();
        while (servers.MoveNext(out _, out var server, out var xform))
        {
            server.Upgrades = default;
            if (xform.GridUid is not { } grid)
                continue;
            var pool = Pool(_stations.GetOwningStation(grid) ?? grid);
            pool.Cabinets.Add(server);
            pool.Cpu += server.Cpu;
            pool.Ram += server.Ram;
            if (server.Fault != null)
                pool.Faults++;
            pool.PeakTemperature = Math.Max(pool.PeakTemperature, server.TemperatureC);
            pool.Load += server.Watts;
        }
    }

    private void CollectBrains()
    {
        var brains = EntityQueryEnumerator<StationAiProjectsComponent>();
        while (brains.MoveNext(out var brain, out var data))
        {
            if (!TryGetGrid(brain, out var grid, out var core))
            {
                if (data.Connected)
                    _borgProgramsDirty |= Disconnect(brain, data);
                SendHud(brain, data);
                continue;
            }

            var owner = _stations.GetOwningStation(grid) ?? grid;
            if (data.Network.Owner != owner)
                BindNetwork((brain, data), owner);

            var debug = CompOrNull<StationAiDebugCoreComponent>(core);
            if (!data.Connected)
            {
                Connect(brain, data, grid);
                if (debug != null)
                    ApplyDebugCore(data);
                _borgProgramsDirty = true;
            }
            else if (data.ConnectedGrid != grid)
            {
                data.ConnectedGrid = grid;
                _borgProgramsDirty = true;
            }

            var pool = Pool(owner);
            pool.Brains.Add((brain, data, debug?.Resources));
            pool.Grids.Add(grid);
        }
    }

    private void AssignResearchServers()
    {
        var research = EntityQueryEnumerator<ResearchServerComponent, TransformComponent>();
        while (research.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.GridUid is { } grid && xform.Anchored &&
                _grids.TryGetValue(_stations.GetOwningStation(grid) ?? grid, out var pool) && pool.NeedsResearchServer &&
                (pool.ResearchServer == null || uid.CompareTo(pool.ResearchServer.Value) < 0) && _power.IsPowered(uid))
                pool.ResearchServer = uid;
        }
    }

    private GridResources Pool(EntityUid owner)
    {
        if (!_grids.TryGetValue(owner, out var pool))
            _grids[owner] = pool = _resources.Get();
        return pool;
    }

    private void Distribute(GridResources pool, float seconds)
    {
        foreach (var grid in pool.Grids)
            pool.Cpu += _effects.BorgCompute(grid);

        var count = pool.Brains.Count;
        if (count > 1)
            pool.Brains.Sort(static (a, b) => a.Brain.CompareTo(b.Brain));

        var cpuShare = CoreCpu + pool.Cpu / count;
        var ramShare = CoreRam + Math.DivRem(pool.Ram, count, out var extraRam);
        var cpu = 0f;
        var ram = 0;
        int? debugResources = null;
        for (var i = 0; i < count; i++)
        {
            var (brain, data, resources) = pool.Brains[i];
            debugResources ??= resources;
            data.PhysicalCpu = resources ?? cpuShare;
            data.PhysicalRam = resources ?? (ramShare + (i < extraRam ? 1 : 0));
            _extensions.UpdateResources(brain, data, seconds);
            cpu += data.PhysicalCpu * data.ExtensionCpuFactor;
            ram += data.PhysicalRam;
        }

        var network = pool.Brains[0].Data.Network;
        network.Cpu = debugResources ?? cpu;
        network.Ram = debugResources ?? ram;
    }

    private void UpdateProjects(EntityUid owner, GridResources pool, float seconds)
    {
        var data = pool.Brains[0].Data;
        EnforceMemory(data);

        var scienceShare = data.SciencePercent / 100f;
        var cargoShare = data.CargoPercent / 100f;
        if (scienceShare > 0f && pool.ResearchServer == null && data.Modifier(AiModifier.ScienceFallback) > 0)
        {
            cargoShare += scienceShare;
            scienceShare = 0;
        }

        var busy = data.AiUsedPercent > 0;
        var science = 0f;
        var passivePoints = 0f;
        if (pool.ResearchServer != null && scienceShare > 0f)
        {
            science = data.Cpu * scienceShare * (1f + data.Modifier(AiModifier.ResearchBoost)) *
                      (1f + data.Modifier(AiModifier.ScienceYield));
            if (pool.Cabinets.Count == 0)
                passivePoints = scienceShare * data.Modifier(AiModifier.BackupGrant);
        }

        var mining = 0f;
        var passiveCredits = 0f;
        if (cargoShare > 0f)
        {
            mining = data.Cpu * cargoShare * (1f + data.Modifier(AiModifier.MiningBoost)) *
                     (1f + data.Modifier(AiModifier.MiningYield));
            if (!busy)
                passiveCredits = cargoShare * data.Modifier(AiModifier.IdleCredit);
        }

        if (busy)
            Advance(data, seconds);
        PayResearch(pool.ResearchServer, science, passivePoints, seconds);
        PayCargo(owner, mining, passiveCredits, seconds);
    }

    private void UpdateCabinetsAndUi(GridResources pool)
    {
        var upgrades = new StationAiCabinetUpgrades();
        foreach (var (brain, data, _) in pool.Brains)
        {
            if (pool.Cabinets.Count > 0)
                upgrades.Include(data);
            data.Cabinets = pool.Cabinets.Count;
            data.Faults = pool.Faults;
            data.PeakTemperature = pool.PeakTemperature;
            data.Load = pool.Load;
            SendHud(brain, data);

            if (_ui.IsUiOpen(brain, ProjectsKey, brain))
            {
                if (_blocker.CanComplexInteract(brain))
                    SendProjects(brain, data);
                else
                    _ui.CloseUi(brain, ProjectsKey, brain);
            }
        }

        pool.Brains[0].Data.Network.ProjectsDirty = false;
        foreach (var cabinet in pool.Cabinets)
            cabinet.Upgrades = upgrades;
    }

    private void PayResearch(EntityUid? researchServer, float science, float passivePoints, float seconds)
    {
        if (researchServer is not { } server || science <= 0 && passivePoints <= 0)
            return;

        var income = EnsureComp<StationAiIncomeComponent>(server);
        income.Points += (Math.Min(MaxPointsPerSecond, science * PointsPerTerahertz) + passivePoints) * seconds;
        var whole = (int) income.Points;
        if (whole <= 0)
            return;

        income.Points -= whole;
        _research.ModifyServerPoints(server, whole);
    }

    private void PayCargo(EntityUid station, float mining, float passiveCredits, float seconds)
    {
        if ((mining <= 0 && passiveCredits <= 0) || !TryComp<StationBankAccountComponent>(station, out var bank) ||
            !bank.Accounts.ContainsKey(bank.PrimaryAccount))
            return;

        var account = EnsureComp<StationAiIncomeComponent>(station);
        var miningRate = mining <= LinearMiningLimit
            ? mining * CreditsPerTerahertz
            : LinearMiningLimit * CreditsPerTerahertz + Math.Log2(mining / LinearMiningLimit);
        account.Credits += (miningRate + passiveCredits) * seconds;
        var credits = (int) account.Credits;
        if (credits <= 0)
            return;
        account.Credits -= credits;
        _cargo.UpdateBankAccount((station, bank), credits, bank.PrimaryAccount);
    }
}
