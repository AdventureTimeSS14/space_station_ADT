using System.Linq;
using Content.Shared.ADT.Construction.Components;
using Content.Shared.ADT.Xenobiology.Components;
using Content.Shared.Atmos.Components;
using Content.Shared.Construction.Components;
using Content.Shared.Database;
using Content.Shared.Item;
using Content.Shared.Materials;
using Content.Shared.Mind;
using Content.Shared.Nutrition.Components;
using Content.Shared.Power.Components;
using Content.Shared.PowerCell.Components;
using Content.Shared.RCD.Components;
using Content.Shared.Research.Components;
using Content.Shared.Research.Prototypes;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Stacks;
using Content.Shared.Storage;
using Content.Shared.Tools.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.ADT.Research;

public sealed partial class ExperimentorSystem
{
    [Dependency] private SharedMaterialStorageSystem _materials = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedStationAiSystem _stationAi = default!;

    private readonly record struct Origin(ProtoId<TechDisciplinePrototype> Discipline, int Tier, int Complexity)
    {
        public int Points => Tier * 750;
    }

    private enum SampleKind : byte { Other, Grenade, HoldingBag }

    private readonly Dictionary<string, Origin> _origins = new();
    private readonly Dictionary<string, SampleKind> _sampleKinds = new();

    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        _origins.Clear();
        _sampleKinds.Clear();
        _transmutations.Clear();
        _connectionsDirty = true;
    }

    private void IndexOrigins()
    {
        foreach (var technology in ProtoMan.EnumeratePrototypes<TechnologyPrototype>())
        {
            foreach (var id in technology.RecipeUnlocks)
            {
                if (!ProtoMan.TryIndex(id, out var recipe) || recipe.Result is not { } result)
                    continue;
                var tier = technology.Tier;
                if (!_origins.TryGetValue(result.Id, out var current) || current.Tier < tier)
                    _origins[result.Id] = new Origin(technology.Discipline, tier, 2 * tier + 1);
            }
        }
    }

    private SampleKind GetSampleKind(string id)
    {
        if (_sampleKinds.TryGetValue(id, out var kind))
            return kind;

        foreach (var (parent, _) in ProtoMan.EnumerateAllParents<EntityPrototype>(id))
        {
            if (parent == "GrenadeBase")
                return _sampleKinds[id] = SampleKind.Grenade;
            if (parent == "ClothingBackpackHoldingBase")
                return _sampleKinds[id] = SampleKind.HoldingBag;
        }
        return _sampleKinds[id] = SampleKind.Other;
    }

    private bool IsCritical(EntityUid item) => HasComp<RCDComponent>(item) || HasComp<SlimeExtractComponent>(item) ||
        HasComp<StationAiHolderComponent>(item) || Prototype(item) is { } proto && GetSampleKind(proto.ID) != SampleKind.Other ||
        TryComp<GasTankComponent>(item, out var tank) && tank.Air.Pressure > tank.SafetyPressure;

    private bool IsRelic(EntityUid item) =>
        TryComp<ExperimentorRelicComponent>(item, out var relic) && relic.Kind == ExperimentorRelicKind.Unknown;

    public bool IsTechnological(EntityUid item) => GetOrigin(item, out _) != null;

    private Origin? GetOrigin(EntityUid item, out string sampleId)
    {
        sampleId = string.Empty;
        if (!HasComp<ItemComponent>(item) || Prototype(item) is not { } proto || _mind.TryGetMind(item, out _, out _))
            return null;

        sampleId = TryComp<StackComponent>(item, out var stack) ? ProtoMan.Index(stack.StackTypeId).Spawn.Id : proto.ID;
        if (TryComp<ExperimentorRelicComponent>(item, out var relic))
        {
            return relic.Kind switch
            {
                ExperimentorRelicKind.Temporary => null,
                ExperimentorRelicKind.Unknown => new Origin("Experimental", 1, 4),
                ExperimentorRelicKind.PetSpray or ExperimentorRelicKind.PetSprayWild => new Origin("Biochemical", 3, 5),
                ExperimentorRelicKind.PerfectMix => new Origin("Experimental", 2, 7),
                _ => new Origin("Experimental", 3, 8),
            };
        }
        if (HasComp<PowerCellComponent>(item) && TryComp<BatteryComponent>(item, out var battery) &&
            !float.IsFinite(battery.MaxCharge))
            return null;
        if (TryComp<StationAiHolderComponent>(item, out var holder) &&
            _stationAi.TryGetHeld((item, holder), out var ai) && _mind.TryGetMind(ai.Value, out _, out _))
            return null;

        if (_origins.Count == 0)
            IndexOrigins();
        if (_origins.TryGetValue(sampleId, out var origin))
            return origin;
        if (TryComp<MachinePartComponent>(item, out var part))
            return new Origin("Industrial", part.Tier, part.Tier * 2);
        if (HasComp<SlimeExtractComponent>(item))
            return new Origin("Biochemical", 2, 5);
        if (GetSampleKind(proto.ID) == SampleKind.Grenade)
            return new Origin("Arsenal", 2, 5);
        if (IsCritical(item))
            return new Origin("Experimental", 2, 5);
        if (HasComp<MachineBoardComponent>(item) || HasComp<PowerCellComponent>(item) || HasComp<ToolComponent>(item))
            return new Origin("Industrial", 1, 3);
        if (HasComp<EdibleComponent>(item))
            return new Origin("CivilianServices", 1, 1);
        if (TryComp<PhysicalCompositionComponent>(item, out var composition) && composition.MaterialComposition.Count > 0)
            return new Origin("Industrial", 1, composition.MaterialComposition.Count);
        return null;
    }

    private string? CloneError(EntityUid item)
    {
        if (_stack.GetCount(item) != 1)
            return "adt-experimentor-stack";
        return HasComp<ExperimentorRelicComponent>(item) || HasComp<StationAiHolderComponent>(item)
            ? "adt-experimentor-complex"
            : null;
    }

    private string? InsertionError(EntityUid item, bool cloning)
    {
        if (GetOrigin(item, out _) is not { } origin)
            return "adt-experimentor-no-origin";
        if (!cloning)
            return null;
        if (CloneError(item) is { } reason)
            return reason;
        if ((origin.Complexity > 4 || HasComp<StorageComponent>(item)) &&
            Prototype(item) is { } proto && GetSampleKind(proto.ID) != SampleKind.HoldingBag)
            return "adt-experimentor-complex";
        return null;
    }

    private bool SameStation(EntityUid machine, EntityUid server)
    {
        var source = Transform(machine);
        var target = Transform(server);
        if (!source.Anchored || !target.Anchored || source.GridUid == null || target.GridUid == null)
            return false;

        return source.GridUid == target.GridUid ||
               _station.GetOwningStation(machine, source) is { } station && _station.GetOwningStation(server, target) == station;
    }

    private EntityUid? ConnectedServer(EntityUid machine)
    {
        if (_research.TryGetClientServer(machine, out var server, out _) && !TerminatingOrDeleted(server.Value) &&
            SameStation(machine, server.Value) && _power.IsPowered(server.Value))
            return server;

        return null;
    }

    private void RefreshConnection(Entity<ExperimentorComponent> ent)
    {
        if (Transform(ent).Anchored && ConnectedServer(ent) == null)
        {
            if (_research.TryGetClientServer(ent, out var previous, out _) && !SameStation(ent, previous.Value))
                _research.UnregisterClient(ent);

            var servers = EntityQueryEnumerator<ResearchServerComponent>();
            while (servers.MoveNext(out var uid, out var server))
            {
                if (TerminatingOrDeleted(uid) || !SameStation(ent, uid) || !_power.IsPowered(uid))
                    continue;

                _research.UnregisterClient(ent);
                _research.RegisterClient(ent, uid, serverComponent: server);
                break;
            }
        }

        UpdateUi(ent);
    }

    private void Research(Entity<ExperimentorComponent> ent, EntityUid server, string sampleId, Origin origin)
    {
        var points = origin.Points;
        if (points == 0 || !EnsureComp<ExperimentorHistoryComponent>(server).Researched.Add(sampleId))
            return;

        if (TryComp<TechnologyDatabaseComponent>(server, out var database))
        {
            var discipline = ProtoMan.Index(origin.Discipline);
            var progress = _research.GetHighestDisciplineTier(database, discipline) / 100f;
            var max = Math.Max(1, discipline.LockoutTier);
            var value = Math.Min(1f, (float) origin.Tier / max);
            var bonus = 0.1f * (1 + ent.Comp.Reduction / 100f) * value * ((1 - progress) * max + 1) / (max + 1);
            if (progress > value && _random.Prob(bonus))
                points += 250;
        }
        var research = Comp<ResearchServerComponent>(server);
        _research.ModifyServerPoints(server, points, research);
        _adminLogger.Add(LogType.Action, $"{ToPrettyString(ent.Owner)} added {points} points to {ToPrettyString(server)} for {sampleId}");

        foreach (var client in research.Clients)
        {
            if (client != ent.Owner && TryComp<ExperimentorComponent>(client, out var other))
                UpdateUi((client, other));
        }
    }

    private void Recycle(Entity<ExperimentorComponent> ent, EntityUid item)
    {
        if (!TryComp<PhysicalCompositionComponent>(item, out var composition) || ConnectedServer(ent) is not { } server)
            return;
        foreach (var (lathe, storage) in _lookup.GetEntitiesInRange<MaterialStorageComponent>(Transform(ent).Coordinates, ent.Comp.RecyclingRange))
        {
            if (!_research.TryGetClientServer(lathe, out var linked, out _) || server != linked || !_power.IsPowered(lathe) ||
                Prototype(lathe) is not { } proto || !ProtoMan.EnumerateAllParents<EntityPrototype>(proto.ID, true).Any(p => p.id == "Protolathe"))
                continue;
            var count = _stack.GetCount(item);
            foreach (var (material, amount) in composition.MaterialComposition)
            {
                var volume = amount * count;
                if (storage.StorageLimit is { } limit)
                    volume = Math.Min(volume, limit - _materials.GetTotalMaterialAmount(lathe, storage, true));
                if (volume > 0)
                    _materials.TryChangeMaterialAmount(lathe, material, volume, storage, localOnly: true);
            }
            break;
        }
    }
}
