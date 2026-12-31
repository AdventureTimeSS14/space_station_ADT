using Content.Server.Administration;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Mind;
using Content.Server.Power.Components;
using Content.Server.SurveillanceCamera;
using Content.Shared.Administration;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Atmos;
using Content.Shared.GameTicking;
using Content.Shared.Inventory;
using Content.Shared.Maps;
using Content.Shared.Power.Components;
using Content.Shared.Power.EntitySystems;
using Content.Shared.PowerCell.Components;
using Content.Shared.Silicons.Borgs;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Silicons.StationAi;
using Robust.Server.Player;
using Robust.Shared.Containers;
using Robust.Shared.Console;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Player;

namespace Content.Server.ADT.Silicons.StationAiOverhaul;

[AdminCommand(AdminFlags.Debug)]
public sealed partial class StationAiLabCommand : IConsoleCommand
{
    [Dependency] private IEntityManager _entities = default!;
    [Dependency] private IPlayerManager _players = default!;

    public string Command => "adt_ai_lab";
    public string Description => Loc.GetString("adt-ai-lab-description");
    public string Help => "adt_ai_lab [player] [ai|borg]";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length > 2 || args.Length == 2 && args[1] is not ("ai" or "borg"))
        {
            shell.WriteError(Help);
            return;
        }

        var player = shell.Player;
        if (args.Length > 0 && !_players.TryGetSessionByUsername(args[0], out player))
        {
            shell.WriteError(Loc.GetString("shell-target-player-does-not-exist"));
            return;
        }
        if (player == null)
        {
            shell.WriteError(Loc.GetString("shell-cannot-run-command-from-server"));
            return;
        }
        _entities.System<StationAiLabSystem>().Enter(player, args.Length > 1 && args[1] == "borg");
    }
}

[RegisterComponent]
public sealed partial class StationAiLabComponent : Component
{
    [DataField(required: true)] public ProtoId<AiProjectDefinition> ResearchTarget;
    [DataField(required: true)] public HashSet<ProtoId<AiProjectDefinition>> RunningPrograms = new();
    [DataField(required: true)] public float ReserveFraction;
}

public sealed partial class StationAiLabSystem : EntitySystem
{
    [Dependency] private SharedMapSystem _maps = default!;
    [Dependency] private AtmosphereSystem _atmos = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private MindSystem _mind = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedStationAiSystem _ai = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedBatterySystem _battery = default!;
    [Dependency] private SharedBorgSystem _borgs = default!;
    [Dependency] private StationAiHardwareSystem _hardware = default!;
    [Dependency] private StationAiEffectsSystem _effects = default!;
    [Dependency] private StationAiProjectsSystem _projects = default!;

    private EntityUid? _brain;
    private static readonly ProtoId<ContentTileDefinition> LabFloor = "FloorSteel";
    private EntityUid? _borg;
    private EntityCoordinates _borgSpawn;

    public void Enter(ICommonSession player, bool borg)
    {
        if (_brain == null || TerminatingOrDeleted(_brain))
            Create();
        else if (borg && (_borg == null || TerminatingOrDeleted(_borg)))
            _borg = SpawnBorg(_borgSpawn);
        RaiseNetworkEvent(new TickerJoinGameEvent(), player.Channel);
        _mind.ControlMob(player.UserId, borg ? _borg!.Value : _brain!.Value);
        if (!borg && _ai.TryGetCore(_brain!.Value, out var core))
            _ai.SwitchRemoteEntityMode(core, true);
    }

    private void Create()
    {
        var map = _maps.CreateMap(out var mapId);
        _maps.SetAmbientLight(mapId, Color.White);
        var air = new GasMixture(Atmospherics.CellVolume) { Temperature = Atmospherics.T20C };
        air.SetMoles(Gas.Oxygen, 21);
        air.SetMoles(Gas.Nitrogen, 79);
        _atmos.SetMapAtmosphere(map, false, air);
        var grid = _maps.CreateGridEntity(mapId);
        var floor = new Tile(ProtoMan.Index(LabFloor).TileId);
        for (var x = -9; x <= 34; x++)
        for (var y = -7; y <= 14; y++)
            _maps.SetTile(grid, new Vector2i(x, y), floor);

        EntityUid Spawn(string prototype, int x, int y)
        {
            var uid = SpawnAttachedTo(prototype, new EntityCoordinates(grid.Owner, x + 0.5f, y + 0.5f));
            if (TryComp<ApcPowerReceiverComponent>(uid, out var power))
            {
                power.NeedsPower = false;
                power.Powered = true;
            }
            return uid;
        }

        var core = Spawn("ADTStationAiLabCore", -2, 0);
        _transform.AnchorEntity(core);
        Spawn("PlayerStationAiEmpty", 3, -2);
        _brain = Spawn("StationAiBrain", -2, 0);
        _containers.Insert(_brain.Value, _containers.GetContainer(core, StationAiCoreComponent.Container));
        var camera = Spawn("SurveillanceCameraGeneral", 0, 2);
        EnsureComp<SurveillanceCameraMicrophoneComponent>(camera);
        Spawn("SurveillanceCameraGeneral", 18, 2);
        Spawn("AlwaysPoweredWallLight", -2, -2);
        Spawn("AlwaysPoweredWallLight", 2, 3);
        Spawn("AlwaysPoweredWallLight", 8, 2);
        foreach (var x in new[] { 1, 7 })
        {
            var light = Spawn("EmergencyLight", x, -2);
            var battery = Comp<BatteryComponent>(light);
            _battery.SetCharge((light, battery), battery.MaxCharge);
        }
        for (var y = -7; y <= 6; y++)
            Spawn("WallSolid", 5, y);
        Spawn("MobCleanBot", 2, 1);
        Spawn("MobMedibot", 3, 1);
        Spawn("CrewMonitoringServer", -3, 2);
        var person = Spawn("MobHuman", 2, 0);
        _inventory.TryEquip(person, Spawn("WeaponShotgunEnforcer", 2, 0), "back", force: true);
        Spawn("CrateGenericSteel", 3, 0);
        for (var x = -5; x <= 4; x++)
            Spawn("CableHV", x, -3);
        for (var x = -5; x <= 4; x++)
        for (var y = 9; y <= 11; y++)
        {
            var cabinet = Spawn("ADTStationAiServerFilled", x, y);
            _transform.AnchorEntity(cabinet);
            _hardware.Refresh((cabinet, Comp<StationAiServerComponent>(cabinet)), 0f);
        }

        _borgSpawn = new EntityCoordinates(grid.Owner, 1.5f, -0.5f);
        _borg = SpawnBorg(_borgSpawn);
        SpawnBorg(new EntityCoordinates(grid.Owner, 3.5f, -0.5f));

        ConfigureProjects(_brain.Value, grid.Owner, Comp<StationAiLabComponent>(core));
    }

    private void ConfigureProjects(EntityUid brain, EntityUid grid, StationAiLabComponent lab)
    {
        var data = Comp<StationAiProjectsComponent>(brain);
        foreach (var (id, state) in data.Projects)
        {
            var definition = data.Catalog[id];
            state.Researched = definition.ID != lab.ResearchTarget.Id;
            state.Running = state.Researched && definition.Toggle && lab.RunningPrograms.Contains(definition);
        }
        _projects.Connect(brain, data, grid);
        foreach (var (id, state) in data.Projects)
        {
            if (data.Catalog[id].Recharge > 0)
                state.Charges = data.Capacity(id);
        }
        _effects.RefreshBorgPrograms();
        EnsureComp<StationAiExtensionComponent>(brain).Reserve = AiProjects.ReserveCapacity * lab.ReserveFraction;
    }

    private EntityUid SpawnBorg(EntityCoordinates coordinates)
    {
        var borg = SpawnAttachedTo("BorgChassisGeneric", coordinates);
        var chassis = Comp<BorgChassisComponent>(borg);
        var slot = Comp<PowerCellSlotComponent>(borg).CellSlotId;
        _containers.Insert(SpawnAttachedTo("PowerCellHigh", coordinates), _containers.GetContainer(borg, slot));
        _containers.Insert(SpawnAttachedTo("PositronicBrain", coordinates), chassis.BrainContainer);
        _borgs.SetActive((borg, chassis), true);
        return borg;
    }
}
