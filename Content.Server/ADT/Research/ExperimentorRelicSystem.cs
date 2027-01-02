using Content.Server.Shuttles.Systems;
using Content.Server.Teleportation;
using Content.Shared.ADT.Heretic.Common;
using Content.Shared.Administration.Logs;
using Content.Shared.Anomaly.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Database;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Item;
using Content.Shared.NPC.Systems;
using Content.Shared.Popups;
using Content.Shared.Throwing;
using Content.Shared.Timing;
using Content.Shared.Trigger;
using Content.Shared.Trigger.Components;
using Content.Shared.Trigger.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Spawners;

namespace Content.Server.ADT.Research;

public sealed partial class ExperimentorRelicSystem : EntitySystem
{
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ISharedAdminLogManager _logs = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedSolutionContainerSystem _solutions = default!;
    [Dependency] private TeleportSystem _teleport = default!;
    [Dependency] private EmergencyShuttleSystem _emergency = default!;
    [Dependency] private TriggerSystem _trigger = default!;
    [Dependency] private UseDelaySystem _delay = default!;
    [Dependency] private ThrowingSystem _throwing = default!;
    [Dependency] private NpcFactionSystem _factions = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private ExperimentorSystem _experimentor = default!;

    private const int SmokeSpread = 5;
    private static readonly EntProtoId Relic = "ADTExperimentorRelic";
    private static readonly EntProtoId Replica = "ADTExperimentorTemporaryRelic";
    private readonly HashSet<Entity<ItemComponent>> _tileItems = [];

    private static readonly ProtoId<ReagentPrototype>[] Reagents =
    [
        "Uranium", "Plasma", "CapsaicinOil", "FrostOil", "SpaceCleaner", "Coffee", "Beer",
    ];

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<ExperimentorRelicComponent, MapInitEvent>(OnMapInit, after: [typeof(UseDelaySystem)]);
        SubscribeLocalEvent<ExperimentorRelicComponent, SolutionChangedEvent>(OnSolutionChanged);
        SubscribeLocalEvent<ExperimentorRelicComponent, TriggerEvent>(OnTrigger);
        SubscribeLocalEvent<ExperimentorRelicComponent, AfterInteractEvent>(OnInteract);
        SubscribeLocalEvent<ExperimentorRelicComponent, StartCollideEvent>(OnCollide);
        SubscribeLocalEvent<AnomalyComponent, AnomalyPulseEvent>(OnPulse);
    }

    private void OnMapInit(Entity<ExperimentorRelicComponent> ent, ref MapInitEvent args)
    {
        if (ent.Comp.Kind is ExperimentorRelicKind.FloofCannon or ExperimentorRelicKind.Grenade
            or ExperimentorRelicKind.Replica or ExperimentorRelicKind.PetSprayWild)
            _delay.SetLength(ent.Owner, TimeSpan.FromSeconds(_random.Next(6, 31)));
    }

    private void OnSolutionChanged(Entity<ExperimentorRelicComponent> ent, ref SolutionChangedEvent args)
    {
        if (ent.Comp.Kind != ExperimentorRelicKind.PerfectMix || args.Solution.Owner != ent.Owner)
            return;

        var free = args.Solution.Comp.Solution.AvailableVolume;
        if (free <= 0)
            return;

        if (ent.Comp.Reagent is not { } reagent)
        {
            reagent = _random.Pick(Reagents);
            if (reagent.Id == "Beer" && _random.Prob(0.5f))
                reagent = "RootBeer";
            ent.Comp.Reagent = reagent;
        }

        _solutions.TryAddReagent(args.Solution, reagent.Id, free);
    }

    private void OnTrigger(Entity<ExperimentorRelicComponent> ent, ref TriggerEvent args)
    {
        if (args.Key != "relic" || args.User is not { } user || !_hands.IsHolding(user, ent.Owner))
            return;

        var transform = Transform(user);
        var coords = transform.Coordinates;
        switch (ent.Comp.Kind)
        {
            case ExperimentorRelicKind.Teleporter:
                if (transform.MapUid is not { } map || _emergency.GetCentcommMaps().Contains(map))
                    return;

                var attempt = new TeleportAttemptEvent(Predicted: false);
                RaiseLocalEvent(user, ref attempt);
                if (attempt.Cancelled || !TryComp<RandomTeleportComponent>(ent, out var teleport))
                    return;

                _experimentor.EmitSmoke(coords, SmokeSpread);
                _teleport.RandomTeleport(user, teleport);
                _experimentor.EmitSmoke(transform.Coordinates, SmokeSpread);
                if (TryComp<RandomTimerTriggerComponent>(ent, out var timer))
                    _trigger.SetDelay(ent.Owner, TimeSpan.FromSeconds(_random.NextFloat(timer.Min, timer.Max)));
                break;
            case ExperimentorRelicKind.PetSpray:
            case ExperimentorRelicKind.PetSprayWild:
                Spray(ent, user, coords);
                break;
            case ExperimentorRelicKind.FloofCannon:
                _experimentor.EmitSmoke(coords, SmokeSpread);
                var pet = SpawnAtPosition(_random.Pick(ent.Comp.Animals), coords);
                _throwing.TryThrow(pet, _random.NextAngle().ToVec() * 5f, user: user);
                break;
            case ExperimentorRelicKind.Grenade when ent.Comp.Grenade is { } grenade:
                _trigger.Trigger(SpawnAtPosition(grenade, coords), user, "timer", predicted: false);
                break;
            case ExperimentorRelicKind.Replica:
                var count = _random.Next(5, 11);
                var lifetime = _random.NextFloat(1, 10);
                for (var i = 0; i < count; i++)
                {
                    var copy = SpawnAtPosition(Replica, coords);
                    Comp<TimedDespawnComponent>(copy).Lifetime = lifetime;
                    _throwing.TryThrow(copy, _random.NextAngle().ToVec() * 7f, 1f, playSound: false);
                }
                break;
            default:
                return;
        }

        args.Handled = true;
        _logs.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(user):user} activated {ToPrettyString(ent):relic} at {coords}");
    }

    private void Spray(Entity<ExperimentorRelicComponent> ent, EntityUid user, EntityCoordinates coords)
    {
        _popup.PopupEntity(Loc.GetString("adt-experimentor-relic-pets"), user, PopupType.MediumCaution);
        var wild = ent.Comp.Kind == ExperimentorRelicKind.PetSprayWild;
        var count = _random.Next(1, wild ? 26 : 4);
        var species = wild ? (EntProtoId?) null : _random.Pick(ent.Comp.Animals);
        for (var i = 0; i < count; i++)
        {
            var animal = SpawnAtPosition(species ?? _random.Pick(ent.Comp.Animals), coords);
            if (!wild)
                _factions.IgnoreEntity(animal, user);
            if (_random.Prob(0.5f))
                _throwing.TryThrow(animal, _random.NextAngle().ToVec() * _random.Next(1, 4), 2f, playSound: false, doSpin: false);
        }

        if (_random.Prob(0.6f))
        {
            _popup.PopupEntity(Loc.GetString("adt-experimentor-relic-break"), user, user);
            QueueDel(ent);
        }
    }

    private void OnInteract(Entity<ExperimentorRelicComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || ent.Comp.Kind != ExperimentorRelicKind.RapidDupe ||
            args.Target is not { } anomaly || !HasComp<AnomalyComponent>(anomaly))
            return;

        args.Handled = true;
        Duplicate(ent, Transform(anomaly).Coordinates);
    }

    private void OnCollide(Entity<ExperimentorRelicComponent> ent, ref StartCollideEvent args)
    {
        if (ent.Comp.Kind == ExperimentorRelicKind.RapidDupe && HasComp<AnomalyComponent>(args.OtherEntity))
            Duplicate(ent, Transform(args.OtherEntity).Coordinates);
    }

    private void OnPulse(Entity<AnomalyComponent> ent, ref AnomalyPulseEvent args)
    {
        var transform = Transform(ent);
        if (transform.GridUid is not { } grid || !TryComp<MapGridComponent>(grid, out var gridComp))
            return;

        var tile = _map.CoordinatesToTile(grid, gridComp, transform.Coordinates);
        _tileItems.Clear();
        const LookupFlags flags = LookupFlags.Uncontained | LookupFlags.Approximate;
        _lookup.GetLocalEntitiesIntersecting(grid, tile, _tileItems, 0f, flags, gridComp);
        foreach (var item in _tileItems)
        {
            var xform = Transform(item);
            if (xform.Anchored || xform.ParentUid != grid ||
                _map.CoordinatesToTile(grid, gridComp, xform.Coordinates) != tile)
                continue;

            if (TryComp<ExperimentorRelicComponent>(item, out var relic))
            {
                if (relic.Kind == ExperimentorRelicKind.RapidDupe)
                    Duplicate(item, xform.Coordinates);
                continue;
            }

            if (_random.Prob(0.02f) && !Terminating(item) && _experimentor.IsTechnological(item) && TryQueueDel(item))
                SpawnAtPosition(Relic, xform.Coordinates);
        }
    }

    private void Duplicate(EntityUid item, EntityCoordinates coords)
    {
        if (Terminating(item) || !TryQueueDel(item))
            return;

        var count = _random.Next(1, 4);
        for (var i = 0; i < count; i++)
            SpawnAtPosition(Relic, coords);
        _experimentor.EmitSmoke(coords, SmokeSpread);
    }
}
