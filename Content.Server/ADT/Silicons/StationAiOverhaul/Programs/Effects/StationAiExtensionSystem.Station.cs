using Content.Server.Atmos.Components;
using Content.Server.Destructible;
using Content.Server.Light.Components;
using Content.Server.Light.EntitySystems;
using Content.Server.NPC.Components;
using Content.Server.NPC.HTN;
using Content.Server.NPC.Systems;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Database;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mind.Components;
using Content.Shared.Power.EntitySystems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;

namespace Content.Server.ADT.Silicons.StationAiOverhaul;

[RegisterComponent]
public sealed partial class StationAiEmergencyLightComponent : Component
{
    public TimeSpan Until;
}

[RegisterComponent]
public sealed partial class StationAiBotOrderComponent : Component
{
    public EntityUid Brain;
    public TimeSpan Until;
}

public sealed partial class StationAiExtensionSystem
{
    private const int RoomSearchLimit = 1024;

    [Dependency] private SharedMapSystem _maps = default!;
    [Dependency] private SharedBatterySystem _battery = default!;
    [Dependency] private EmergencyLightSystem _lights = default!;
    [Dependency] private NPCSteeringSystem _steering = default!;
    [Dependency] private NPCSystem _npc = default!;
    [Dependency] private HTNSystem _htn = default!;

    private void InitializeStation()
    {
        SubscribeLocalEvent<StationAiEmergencyLightComponent, ComponentShutdown>(OnLightShutdown);
        SubscribeLocalEvent<StationAiBotOrderComponent, ComponentShutdown>(OnOrderShutdown);
        SubscribeLocalEvent<StationAiBotOrderComponent, PlayerAttachedEvent>(OnOrderPlayerAttached);
        SubscribeLocalEvent<StationAiBotOrderComponent, MobStateChangedEvent>(OnOrderMobStateChanged);
    }

    private void OnLightShutdown(Entity<StationAiEmergencyLightComponent> ent, ref ComponentShutdown args)
    {
        if (!TerminatingOrDeleted(ent) && TryComp<EmergencyLightComponent>(ent, out var light))
            _lights.UpdateState((ent.Owner, light));
    }

    private void OnOrderShutdown(Entity<StationAiBotOrderComponent> ent, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(ent))
            return;
        _steering.Unregister(ent);
        if (TryComp<HTNComponent>(ent, out var htn))
        {
            _htn.SetHTNEnabled((ent.Owner, htn), true, htn.PlanCooldown);
            if (CanRunBot(ent))
                _npc.WakeNPC(ent, htn);
            else
                _npc.SleepNPC(ent, htn);
        }
    }

    private bool CanRunBot(EntityUid bot) =>
        !HasComp<ActorComponent>(bot) &&
        CompOrNull<MindContainerComponent>(bot)?.HasMind != true &&
        (!TryComp<MobStateComponent>(bot, out var mob) || mob.CurrentState == MobState.Alive);

    private void OnOrderPlayerAttached(Entity<StationAiBotOrderComponent> ent, ref PlayerAttachedEvent args) =>
        RemCompDeferred<StationAiBotOrderComponent>(ent);

    private void OnOrderMobStateChanged(Entity<StationAiBotOrderComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Alive)
            RemCompDeferred<StationAiBotOrderComponent>(ent);
    }

    public bool LightRoom(EntityUid brain, EntityCoordinates target)
    {
        if (!_projects.CanUseAbility(brain, AiProjectId.EmergencyLighting) ||
            _transform.GetGrid(target) is not { } grid || grid != Transform(brain).GridUid ||
            !_ai.IsOnCamera(brain, target) ||
            !TryComp<MapGridComponent>(grid, out var gridComp))
            return false;
        var lights = RoomLights((grid, gridComp), _maps.LocalToTile(grid, gridComp, target));
        if (lights.Count == 0 || !_projects.TryConsumeCharge(brain, AiProjectId.EmergencyLighting))
            return false;
        var duration = Comp<StationAiProjectsComponent>(brain).Modifier(AiModifier.LightingDuration);
        var until = _timing.CurTime + TimeSpan.FromSeconds(duration);
        foreach (var light in lights)
        {
            EnsureComp<StationAiEmergencyLightComponent>(light).Until = until;
            _lights.UpdateState(light);
        }
        return true;
    }

    private List<Entity<EmergencyLightComponent>> RoomLights(Entity<MapGridComponent> grid, Vector2i start)
    {
        var lights = new List<Entity<EmergencyLightComponent>>();
        var checkedTiles = new HashSet<Vector2i>();
        var queue = new Queue<Vector2i>();
        queue.Enqueue(start);
        while (queue.TryDequeue(out var tile) && checkedTiles.Count < RoomSearchLimit)
        {
            if (!checkedTiles.Add(tile) || !_maps.TryGetTileRef(grid, grid.Comp, tile, out var floor) || floor.Tile.IsEmpty)
                continue;
            var before = lights.Count;
            var blocked = false;
            foreach (var uid in _maps.GetAnchoredEntities(grid, tile))
            {
                if (TryComp<AirtightComponent>(uid, out var airtight) && airtight.AirBlocked)
                {
                    blocked = true;
                    break;
                }
                if (TryComp<EmergencyLightComponent>(uid, out var light) && _battery.GetCharge(uid) > 0 &&
                    !(TryComp<DestructibleComponent>(uid, out var structure) && structure.IsBroken))
                    lights.Add((uid, light));
            }
            if (blocked)
            {
                lights.RemoveRange(before, lights.Count - before);
                continue;
            }
            queue.Enqueue(tile + Vector2i.Up);
            queue.Enqueue(tile + Vector2i.Down);
            queue.Enqueue(tile + Vector2i.Left);
            queue.Enqueue(tile + Vector2i.Right);
        }
        return lights;
    }

    private bool AvailableBot(EntityUid brain, EntityUid bot, HTNComponent htn) =>
        !TerminatingOrDeleted(bot) && CanRunBot(bot) && htn.Enabled &&
        HasComp<StationAiDispatchableComponent>(bot) &&
        Transform(bot).GridUid == Transform(brain).GridUid &&
        !HasComp<StationAiBotOrderComponent>(bot);

    internal void GetAvailableBots(EntityUid brain, Dictionary<NetEntity, string> result)
    {
        var query = EntityQueryEnumerator<StationAiDispatchableComponent, HTNComponent>();
        while (query.MoveNext(out var bot, out _, out var htn))
        {
            if (AvailableBot(brain, bot, htn))
                result[GetNetEntity(bot)] = Name(bot);
        }
    }

    public bool Dispatch(EntityUid brain, EntityUid bot)
    {
        if (!_projects.CanUseAbility(brain, AiProjectId.DispatchBot) ||
            !TryComp<StationAiExtensionComponent>(brain, out var data) || data.BotDestination is not { } target ||
            _transform.GetGrid(target) != Transform(brain).GridUid ||
            !_ai.IsOnCamera(brain, target) ||
            !TryComp<HTNComponent>(bot, out var htn) || !AvailableBot(brain, bot, htn))
            return false;
        _npc.SleepNPC(bot, htn);
        _steering.Unregister(bot);
        _htn.SetHTNEnabled((bot, htn), false);
        var order = EnsureComp<StationAiBotOrderComponent>(bot);
        order.Brain = brain;
        var timeout = Comp<StationAiProjectsComponent>(brain).Modifier(AiModifier.BotOrderTimeout);
        order.Until = _timing.CurTime + TimeSpan.FromSeconds(timeout);
        _npc.WakeNPC(bot, htn);
        _steering.Register(bot, target);
        data.BotDestination = null;
        _projects.TryConsumeCharge(brain, AiProjectId.DispatchBot);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(brain)} dispatched {ToPrettyString(bot)} to {target}");
        return true;
    }

    private void UpdateStationEffects()
    {
        var lights = EntityQueryEnumerator<StationAiEmergencyLightComponent>();
        while (lights.MoveNext(out var uid, out var light))
        {
            if (light.Until <= _timing.CurTime)
                RemCompDeferred<StationAiEmergencyLightComponent>(uid);
        }
        var bots = EntityQueryEnumerator<StationAiBotOrderComponent>();
        while (bots.MoveNext(out var bot, out var order))
        {
            if (order.Until <= _timing.CurTime || TerminatingOrDeleted(order.Brain) ||
                !TryComp<NPCSteeringComponent>(bot, out var steering) || steering.Status != SteeringStatus.Moving)
                RemCompDeferred<StationAiBotOrderComponent>(bot);
        }
    }
}
