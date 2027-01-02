using System.Linq;
using System.Numerics;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Emp;
using Content.Server.Explosion.EntitySystems;
using Content.Server.Fluids.EntitySystems;
using Content.Server.Radiation.Events;
using Content.Shared.ADT.Construction.Components;
using Content.Shared.ADT.Research;
using Content.Shared.Atmos;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.Flash;
using Content.Shared.Item;
using Content.Shared.Maps;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Nutrition.Components;
using Content.Shared.Objectives.Components;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Content.Shared.Radiation.Components;
using Content.Shared.Station;
using Content.Shared.Throwing;
using Content.Shared.Trigger.Components;
using Content.Shared.Trigger.Components.Effects;
using Content.Shared.Trigger.Systems;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Audio;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.ADT.Research;

public sealed partial class ExperimentorSystem
{
    [Dependency] private AtmosphereSystem _atmos = default!;
    [Dependency] private DamageableSystem _damage = default!;
    [Dependency] private EmpSystem _emp = default!;
    [Dependency] private ExplosionSystem _explosion = default!;
    [Dependency] private SharedFlashSystem _flash = default!;
    [Dependency] private SharedGunSystem _guns = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private MetaDataSystem _metadata = default!;
    [Dependency] private MobStateSystem _mobs = default!;
    [Dependency] private PuddleSystem _puddles = default!;
    [Dependency] private SmokeSystem _smoke = default!;
    [Dependency] private SharedSolutionContainerSystem _solutions = default!;
    [Dependency] private SharedStationSystem _station = default!;
    [Dependency] private ThrowingSystem _throwing = default!;
    [Dependency] private TriggerSystem _triggers = default!;
    [Dependency] private TurfSystem _turf = default!;

    private static readonly ProtoId<ReagentPrototype>[] GasReagents =
        ["Carbon", "Radium", "Toxin", "TearGas", "ADTPsilocybin", "SpaceDrugs", "Ethanol", "BeepskySmash"];
    private static readonly ProtoId<ReagentPrototype>[] LeakReagents =
        ["ADTExperimentorSlimeToxin", "ADTExperimentorNanomachines", "SulfuricAcid"];
    private static readonly ProtoId<ReagentPrototype>[] HotReagents = ["Plasma", "CapsaicinOil", "Ethanol"];
    private static readonly ProtoId<ReagentPrototype>[] ColdReagents = ["Uranium", "FrostOil", "Ephedrine"];
    private static readonly ProtoId<ReagentPrototype> Waste = "Radium";
    private static readonly ProtoId<ReagentPrototype> Coffee = "Coffee";
    private static readonly SoundPathSpecifier ReactionSound = new("/Audio/ADT/Heretic/supermatter.ogg");
    private const string PulsePrototype = "ADTExperimentorRadiationPulse";
    private static readonly LocId ExplosionWarning = "adt-experimentor-warning";
    private readonly List<EntProtoId> _transmutations = [];

    private void InitializeEffects()
    {
        SubscribeLocalEvent<RadiationSystemUpdatedEvent>(OnRadiationUpdate);
    }

    private void OnRadiationUpdate(RadiationSystemUpdatedEvent args)
    {
        var pulses = EntityQueryEnumerator<RadiationPulseComponent, RadiationSourceComponent, MetaDataComponent>();
        while (pulses.MoveNext(out var uid, out _, out _, out var meta))
        {
            if (meta.EntityPrototype?.ID == PulsePrototype)
                RemCompDeferred<RadiationSourceComponent>(uid);
        }
    }

    private LocId? Malfunction(Entity<ExperimentorComponent> ent, EntityUid item, ref ExperimentType type, EntityUid user, float risk)
    {
        var position = Transform(ent).Coordinates;
        bool Roll(float probability) => _random.Prob(probability * risk);

        if (type == ExperimentType.Poke)
        {
            if (Roll(0.20f))
            {
                DamageNearby(ent, 1.5f, "Blunt", 15);
                DestroySample(ent);
                return "adt-experimentor-arms";
            }

            if (Roll(0.35f))
            {
                type = ExperimentType.Obliterate;
            }
            else if (Roll(0.50f) && FindTarget(ent, 7) is { } target &&
                     _slots.TryEject(ent.Owner, Slot, null, out var ejected))
            {
                return _throwing.TryThrow(ejected.Value, Transform(target).Coordinates, user: ent, pushbackRatio: 0)
                    ? "adt-experimentor-throws"
                    : "adt-experimentor-ejected";
            }
        }

        switch (type)
        {
            case ExperimentType.Irradiate:
                if (Roll(0.20f))
                {
                    SpawnAtPosition(PulsePrototype, position);
                    DestroySample(ent);
                    return "adt-experimentor-radiation";
                }
                if (Roll(0.35f))
                {
                    foreach (var tile in AdjacentFloor(ent))
                    {
                        if (_random.Prob(0.95f) && !_puddles.TryGetPuddle(tile, out _))
                            _puddles.TrySpillAt(tile, new Solution(Waste, 10), out _, sound: false);
                    }
                    DestroySample(ent);
                    return "adt-experimentor-waste";
                }
                if (Roll(0.50f))
                    return Transmute(ent, item, user);
                break;
            case ExperimentType.Gas:
                if (Roll(0.20f))
                {
                    ChemicalSmoke(ent, user, _random.Pick(GasReagents));
                    return "adt-experimentor-toxic";
                }
                if (Roll(0.20f))
                {
                    var reagent = _random.Pick(LeakReagents);
                    ChemicalSmoke(ent, user, reagent);
                    _chat.SendAdminAlert(user, Loc.GetString("adt-experimentor-alert", ("user", user),
                        ("reagent", ProtoMan.Index(reagent).LocalizedName)));
                    return "adt-experimentor-leak";
                }
                if (Roll(0.35f))
                {
                    EmitSmoke(position);
                    return "adt-experimentor-steam";
                }
                if (Roll(0.50f))
                {
                    _emp.EmpPulse(_xform.GetMapCoordinates(ent), 6f, 5000f, TimeSpan.FromSeconds(4));
                    DestroySample(ent);
                    return "adt-experimentor-emp";
                }
                break;
            case ExperimentType.Heat:
                if (Roll(0.20f))
                {
                    if (FindTarget(ent, 3) is not { } victim)
                        break;

                    var direction = _xform.GetWorldPosition(victim) - _xform.GetWorldPosition(ent);
                    var projectile = SpawnAtPosition("ProjectileFireball", position);
                    _guns.ShootProjectile(projectile, direction, Vector2.Zero, ent.Owner, ent.Owner);
                    _adminLogger.Add(LogType.Action, $"{ToPrettyString(ent.Owner)} fired a fireball at {ToPrettyString(victim)}");
                    return "adt-experimentor-fireball";
                }
                if (Roll(0.35f))
                {
                    _explosion.QueueExplosion(ent, "FireBomb", _explosion.RadiusToIntensity(2, 2), 2, 4,
                        maxTileBreak: 0, canCreateVacuum: false, user: user);
                    DestroySample(ent);
                    return "adt-experimentor-flames";
                }
                if (Roll(0.50f))
                {
                    ChangeTemperature(ent, 100000);
                    DestroySample(ent);
                    return "adt-experimentor-hot-air";
                }
                if (Roll(0.50f))
                {
                    EmitSmoke(position);
                    DamageNearby(ent, 1.5f, "Heat", 5);
                    Eject(ent);
                    return "adt-experimentor-coolant";
                }
                break;
            case ExperimentType.Freeze:
                if (Roll(0.20f))
                {
                    ChemicalSmoke(ent, user, "FrostOil");
                    return "adt-experimentor-frost";
                }
                if (Roll(0.35f))
                {
                    ChangeTemperature(ent, -75000);
                    DestroySample(ent);
                    return "adt-experimentor-cold-air";
                }
                if (Roll(0.50f))
                {
                    EmitSmoke(position);
                    ChangeTemperature(ent, -25000);
                    Eject(ent);
                    return "adt-experimentor-flurry";
                }
                break;
            case ExperimentType.Obliterate:
                if (Roll(0.20f))
                    return Scatter(ent, true);
                if (Roll(0.35f))
                    return Scatter(ent, false);

                Recycle(ent, item);
                DestroySample(ent);
                return "adt-experimentor-crusher";
        }

        return null;
    }

    private LocId? GlobalReaction(Entity<ExperimentorComponent> ent, string sampleId, EntityUid user, float risk)
    {
        if (!_random.Prob(0.20f * risk))
            return null;

        var roll = _random.Next(1, 101);
        _adminLogger.Add(LogType.Action, $"{ToPrettyString(user)} caused an anomaly at {ToPrettyString(ent.Owner)} (roll {roll})");
        switch (roll)
        {
            case <= 15:
                ent.Comp.Reactions.Remove(sampleId);
                Eject(ent);
                return "adt-experimentor-reset";
            case <= 35:
                SummonPet(ent, true);
                return "adt-experimentor-ian";
            case <= 50:
                _audio.PlayPvs(new SoundPathSpecifier($"/Audio/ADT/Heretic/curse/curse{_random.Next(1, 4)}.ogg"), ent.Owner);
                DamageNearby(ent, 4f, "Blunt", 50);
                return "adt-experimentor-siphon";
            case <= 75:
                SummonPet(ent, false);
                return "adt-experimentor-runtime";
            case <= 98:
                SpawnAtPosition("EffectSparks", Transform(ent).Coordinates);
                ConsumePower(ent, 500000);
                return "adt-experimentor-drain";
            default:
                if (ent.Comp.WarningAt != null)
                    return null;

                ent.Comp.WarningAt = _timing.CurTime + TimeSpan.FromSeconds(5);
                ent.Comp.WarningIsHonk = roll == 100;
                SpawnAtPosition("EffectSparks", Transform(ent).Coordinates);
                return ExplosionWarning;
        }
    }

    private void UpdateWarnings(Entity<ExperimentorComponent> ent)
    {
        if (ent.Comp.WarningAt is not { } warning || _timing.CurTime < warning)
            return;

        ent.Comp.WarningAt = null;
        if (ent.Comp.WarningIsHonk)
        {
            _audio.PlayPvs(new SoundPathSpecifier("/Audio/Items/bikehorn.ogg"), ent.Owner);
            SpawnAtPosition("TrashBananaPeel", Transform(ent).Coordinates);
            _popup.PopupEntity(Loc.GetString("adt-experimentor-honk"), ent.Owner);
            return;
        }

        _popup.PopupCoordinates(Loc.GetString("adt-experimentor-explosion"), Transform(ent).Coordinates, PopupType.MediumCaution);
        _flash.FlashArea(ent, null, 5, TimeSpan.FromSeconds(3));
        _explosion.QueueExplosion(ent, "Default", _explosion.RadiusToIntensity(10, 2, 18), 2, 18);
    }

    private LocId CriticalReward(Entity<ExperimentorComponent> ent, ExperimentType type)
    {
        var tile = AdjacentFloor(ent).FirstOrDefault();
        var position = tile.Tile.IsEmpty ? Transform(ent).Coordinates : _turf.GetTileCenter(tile);
        switch (type)
        {
            case ExperimentType.Gas:
                SpawnAtPosition("SheetPlasma1", position);
                return "adt-experimentor-plasma";
            case ExperimentType.Heat:
            case ExperimentType.Freeze:
                _audio.PlayPvs(new SoundPathSpecifier("/Audio/Machines/ding.ogg"), ent.Owner);
                var cup = SpawnAtPosition("DrinkMug", position);
                if (!_solutions.TryGetSolution(cup, "drink", out var drink, out var solution))
                    return "adt-experimentor-ding";

                var chemical = _random.Pick(type == ExperimentType.Heat ? HotReagents : ColdReagents);
                _solutions.TryAddReagent(drink.Value, Coffee, 5);
                _solutions.TryAddReagent(drink.Value, chemical, solution.AvailableVolume);
                _metadata.SetEntityName(cup, Loc.GetString("adt-experimentor-cup"));
                _metadata.SetEntityDescription(cup, Loc.GetString("adt-experimentor-cup-desc"));
                _adminLogger.Add(LogType.EntitySpawn, $"{ToPrettyString(ent.Owner)} dispensed a cup with {chemical}");
                return "adt-experimentor-ding";
            case ExperimentType.Obliterate:
                SpawnAtPosition("SheetPlasteel1", position);
                return "adt-experimentor-plasteel";
            default:
                return "adt-experimentor-success";
        }
    }

    internal void EmitSmoke(EntityCoordinates position, int spreadAmount = 4)
    {
        _smoke.StartSmoke(SpawnAtPosition("Smoke", position), new Solution(), 3f, spreadAmount);
    }

    private void ChemicalSmoke(Entity<ExperimentorComponent> ent, EntityUid user, ProtoId<ReagentPrototype> chemical)
    {
        var smoke = SpawnAtPosition("Smoke", Transform(ent).Coordinates);
        _smoke.StartSmoke(smoke, new Solution(chemical, 15), 5f, 24);
        _audio.PlayPvs(new SoundPathSpecifier("/Audio/Effects/smoke.ogg"), ent.Owner);
        _adminLogger.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(user)} released {chemical} smoke from {ToPrettyString(ent.Owner)}");
        DestroySample(ent);
    }

    private void ChangeTemperature(EntityUid machine, float energy)
    {
        var mixture = _atmos.GetContainingMixture(machine, excite: true);
        if (mixture == null || mixture.Immutable || mixture.TotalMoles <= 0)
            return;

        var sample = mixture.RemoveRatio(0.25f);
        var capacity = Math.Max(1f, _atmos.GetHeatCapacity(sample, true));
        sample.Temperature = Math.Max(Atmospherics.TCMB, sample.Temperature + energy / capacity);
        _atmos.Merge(mixture, sample);
    }

    private IEnumerable<TileRef> AdjacentFloor(EntityUid machine)
    {
        var xform = Transform(machine);
        if (xform.GridUid is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
            yield break;

        var center = _map.TileIndicesFor(gridUid, grid, xform.Coordinates);
        var directions = DirectionExtensions.AllDirections.AsSpan().ToArray();
        _random.Shuffle(directions.AsSpan());
        foreach (var direction in directions)
        {
            var indices = center.Offset(direction);
            if (_map.TryGetTileRef(gridUid, grid, indices, out var tile) && !tile.Tile.IsEmpty && !_turf.IsSpace(tile) &&
                !_turf.IsTileBlocked(gridUid, indices, CollisionGroup.Impassable, grid) &&
                _interaction.InRangeUnobstructed(machine, _map.GridTileToLocal(gridUid, grid, indices), 2))
                yield return tile;
        }
    }

    private bool IsVisibleTarget(EntityUid machine, Entity<MobStateComponent> target, float range) =>
        !_mobs.IsDead(target.Owner, target.Comp) && _interaction.InRangeUnobstructed(machine, target.Owner, range);

    private EntityUid? FindTarget(EntityUid machine, float range)
    {
        var origin = _xform.GetMapCoordinates(machine);
        var nearest = float.PositiveInfinity;
        EntityUid? target = null;
        foreach (var mob in _lookup.GetEntitiesInRange<MobStateComponent>(origin, range, LookupFlags.Dynamic))
        {
            var distance = Vector2.DistanceSquared(_xform.GetWorldPosition(mob.Owner), origin.Position);
            if (distance <= 0 || distance >= nearest || !IsVisibleTarget(machine, mob, range))
                continue;

            nearest = distance;
            target = mob.Owner;
        }
        return target;
    }

    private void DamageNearby(EntityUid machine, float range, ProtoId<DamageTypePrototype> type, int amount)
    {
        var damage = new DamageSpecifier { DamageDict = { [type] = amount } };
        var position = Transform(machine).Coordinates;
        foreach (var target in _lookup.GetEntitiesInRange<MobStateComponent>(position, range, LookupFlags.Dynamic))
        {
            if (!IsVisibleTarget(machine, target, range))
                continue;

            _damage.TryChangeDamage(target.Owner, damage, origin: machine);
        }
    }

    private LocId Scatter(Entity<ExperimentorComponent> ent, bool pull)
    {
        _audio.PlayPvs(ReactionSound, ent.Owner);
        var origin = _xform.GetMapCoordinates(ent);
        var targets = new List<(EntityUid Entity, Vector2 Position)>();
        const LookupFlags flags = LookupFlags.Dynamic | LookupFlags.Sundries;
        foreach (var (uid, body) in _lookup.GetEntitiesInRange<PhysicsComponent>(origin, 7, flags))
        {
            if ((!body.CanCollide && !HasComp<CollisionWakeComponent>(uid)) ||
                (body.CollisionMask & (int) CollisionGroup.GhostImpassable) != 0)
                continue;

            var xform = Transform(uid);
            if (!xform.Anchored && _interaction.InRangeUnobstructed(ent.Owner, uid, 7))
                targets.Add((uid, _xform.GetWorldPosition(xform)));
        }

        foreach (var (uid, position) in targets)
        {
            var destination = pull ? origin.Position : _random.Pick(targets).Position;
            var direction = destination - position;
            if (!pull && direction == Vector2.Zero)
                direction = _random.NextVector2(1, 7);
            _throwing.TryThrow(uid, direction, user: ent.Owner, pushbackRatio: 0);
        }

        return pull ? "adt-experimentor-pull" : "adt-experimentor-scatter";
    }

    private LocId? Transmute(Entity<ExperimentorComponent> ent, EntityUid item, EntityUid user)
    {
        if (_transmutations.Count == 0)
        {
            foreach (var prototype in ProtoMan.EnumeratePrototypes<EntityPrototype>())
            {
                if (prototype.HideSpawnMenu || !prototype.HasComp<ItemComponent>(Factory))
                    continue;

                int weight;
                if (prototype.HasComp<MachinePartComponent>(Factory) || prototype.HasComp<UtensilComponent>(Factory) ||
                    prototype.ID is "KitchenKnife" or "RollingPin" ||
                    prototype.HasComp<SmokeOnTriggerComponent>(Factory) && prototype.HasComp<TimerTriggerComponent>(Factory))
                    weight = 15;
                else if (prototype.ID.StartsWith("Food", StringComparison.Ordinal) && prototype.HasComp<EdibleComponent>(Factory))
                    weight = _random.Next(1, 5);
                else
                    continue;

                for (var i = 0; i < weight; i++)
                    _transmutations.Add(prototype.ID);
            }
        }

        if (_transmutations.Count == 0)
            return null;

        var result = SpawnAtPosition(_random.Pick(_transmutations), Transform(ent).Coordinates);
        _adminLogger.Add(LogType.EntitySpawn, $"{ToPrettyString(user)} transformed {ToPrettyString(item)} into {ToPrettyString(result)} at {ToPrettyString(ent.Owner)}");
        DestroySample(ent);
        if (HasComp<SmokeOnTriggerComponent>(result) && TryComp<TimerTriggerComponent>(result, out var timer))
            _triggers.ActivateTimerTrigger((result, timer), user);
        return "adt-experimentor-transmute";
    }

    private void SummonPet(EntityUid machine, bool corgi)
    {
        var source = Transform(machine);
        var position = source.Coordinates;
        var station = _station.GetOwningStation(machine, source);
        EmitSmoke(position);
        var query = EntityQueryEnumerator<StealTargetComponent, MobStateComponent, MetaDataComponent>();
        while (query.MoveNext(out var uid, out _, out var mob, out var meta))
        {
            var id = meta.EntityPrototype?.ID;
            if (corgi ? id is not ("MobCorgiIan" or "MobCorgiIanOld" or "MobCorgiIanPup") : id != "MobCatRuntime")
                continue;

            var xform = Transform(uid);
            if (xform.MapID != source.MapID || _mobs.IsDead(uid, mob) ||
                xform.GridUid != source.GridUid && (station == null || _station.GetOwningStation(uid, xform) != station))
                continue;

            EmitSmoke(_xform.GetMoverCoordinates(uid));
            _containers.TryRemoveFromContainer(uid, true);
            _xform.SetCoordinates(uid, position);
            _adminLogger.Add(LogType.Action, $"{ToPrettyString(machine)} summoned {ToPrettyString(uid)}");
            return;
        }

        var pet = SpawnAtPosition(corgi ? "MobCorgi" : "MobCat", position);
        _adminLogger.Add(LogType.EntitySpawn, $"{ToPrettyString(machine)} created {ToPrettyString(pet)}");
    }
}
