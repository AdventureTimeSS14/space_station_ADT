using Content.Shared.ADT.SeedDna;
using Content.Shared.ADT.SeedDna.Components;
using Content.Shared.ADT.SeedDna.Systems;
using JetBrains.Annotations;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;

namespace Content.Server.ADT.SeedDna.Systems;

[UsedImplicitly]
public sealed class SeedDnaConsoleSystem : SharedSeedDnaConsoleSystem
{
    [Dependency] private UserInterfaceSystem _userInterface = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SeedDnaConsoleComponent, WriteToTargetSeedDataMessage>(OnWriteToTargetSeedDataMessage);

        SubscribeLocalEvent<SeedDnaConsoleComponent, ComponentStartup>(OnUpdateUserInterface);
        SubscribeLocalEvent<SeedDnaConsoleComponent, EntInsertedIntoContainerMessage>(OnUpdateUserInterface);
        SubscribeLocalEvent<SeedDnaConsoleComponent, EntRemovedFromContainerMessage>(OnUpdateUserInterface);
    }

    private void OnUpdateUserInterface(EntityUid uid, SeedDnaConsoleComponent component, EntityEventArgs args)
    {
        UpdateUserInterface(uid, component);
    }

    private void OnWriteToTargetSeedDataMessage(EntityUid uid, SeedDnaConsoleComponent component, WriteToTargetSeedDataMessage args)
    {
        var (_, _, seedData) = ProcessSeedSlot(component);
        var (_, _, diskData) = ProcessDiskSlot(component);

        if (args.Target == TargetSeedData.Seed && component.SeedSlot.Item is { Valid: true } seedItem && seedData != null && diskData != null)
            RewriteSeedData(seedItem, MergeSeedData(args.SeedDataDto, diskData, seedData));
        else if (args.Target == TargetSeedData.DnaDisk && component.DnaDiskSlot.Item is { Valid: true } dnaDiskItem && seedData != null)
            RewriteDnaDiskData(dnaDiskItem, MergeSeedData(args.SeedDataDto, seedData, diskData ?? new SeedDataDto()));

        UpdateUserInterface(uid, component);
    }

    private static SeedDataDto MergeSeedData(SeedDataDto requested, SeedDataDto source, SeedDataDto current)
    {
        return new SeedDataDto
        {
            Chemicals = MergeChemicals(requested.Chemicals, source.Chemicals, current.Chemicals),
            NutrientConsumption = Merge(requested.NutrientConsumption, source.NutrientConsumption, current.NutrientConsumption),
            WaterConsumption = Merge(requested.WaterConsumption, source.WaterConsumption, current.WaterConsumption),
            IdealHeat = Merge(requested.IdealHeat, source.IdealHeat, current.IdealHeat),
            HeatTolerance = Merge(requested.HeatTolerance, source.HeatTolerance, current.HeatTolerance),
            ToxinsTolerance = Merge(requested.ToxinsTolerance, source.ToxinsTolerance, current.ToxinsTolerance),
            LowPressureTolerance = Merge(requested.LowPressureTolerance, source.LowPressureTolerance, current.LowPressureTolerance),
            HighPressureTolerance = Merge(requested.HighPressureTolerance, source.HighPressureTolerance, current.HighPressureTolerance),
            PestTolerance = Merge(requested.PestTolerance, source.PestTolerance, current.PestTolerance),
            WeedTolerance = Merge(requested.WeedTolerance, source.WeedTolerance, current.WeedTolerance),
            Endurance = Merge(requested.Endurance, source.Endurance, current.Endurance),
            Yield = Merge(requested.Yield, source.Yield, current.Yield),
            Lifespan = Merge(requested.Lifespan, source.Lifespan, current.Lifespan),
            Maturation = Merge(requested.Maturation, source.Maturation, current.Maturation),
            Production = Merge(requested.Production, source.Production, current.Production),
            HarvestRepeat = Merge(requested.HarvestRepeat, source.HarvestRepeat, current.HarvestRepeat),
            Potency = Merge(requested.Potency, source.Potency, current.Potency),
            Seedless = Merge(requested.Seedless, source.Seedless, current.Seedless),
            Viable = Merge(requested.Viable, source.Viable, current.Viable),
            Ligneous = Merge(requested.Ligneous, source.Ligneous, current.Ligneous),
            CanScream = Merge(requested.CanScream, source.CanScream, current.CanScream),
        };
    }

    private static T? Merge<T>(T? requested, T? source, T? current) where T : struct
    {
        if (requested is not { } requestedValue || source is not { } sourceValue)
            return current;

        return EqualityComparer<T>.Default.Equals(requestedValue, sourceValue) ? sourceValue : current;
    }

    private static Dictionary<string, SeedChemQuantityDto>? MergeChemicals(
        Dictionary<string, SeedChemQuantityDto>? requested,
        Dictionary<string, SeedChemQuantityDto>? source,
        Dictionary<string, SeedChemQuantityDto>? current)
    {
        if (requested == null || source == null)
            return current;

        var result = current == null
            ? new Dictionary<string, SeedChemQuantityDto>()
            : new Dictionary<string, SeedChemQuantityDto>(current);

        foreach (var (chemical, quantity) in requested)
        {
            if (source.TryGetValue(chemical, out var sourceQuantity) && sourceQuantity.Equals(quantity))
                result[chemical] = sourceQuantity;
        }

        return result;
    }

    private void UpdateUserInterface(EntityUid uid, SeedDnaConsoleComponent component)
    {
        if (!component.Initialized)
            return;

        var (seedPresent, seedName, seedData) = ProcessSeedSlot(component);
        var (dnaDiskPresent, dnaDiskName, dnaDiskData) = ProcessDiskSlot(component);

        var newState = new SeedDnaConsoleBoundUserInterfaceState(
            seedPresent,
            seedName,
            seedData,
            dnaDiskPresent,
            dnaDiskName,
            dnaDiskData
        );
        _userInterface.SetUiState(uid, SeedDnaConsoleUiKey.Key, newState);
    }

    private (bool, string, SeedDataDto?) ProcessSeedSlot(SeedDnaConsoleComponent component)
    {
        return component.SeedSlot.Item is not { Valid: true } seedItem
            ? (false, string.Empty, null)
            : (true, EntityManager.GetComponent<MetaDataComponent>(seedItem).EntityName, ExtractSeedData(seedItem));
    }

    private void RewriteDnaDiskData(EntityUid dnaDisk, SeedDataDto dnaDiskDataDto)
    {
        EntityManager.GetComponent<DnaDiskComponent>(dnaDisk).SeedData = dnaDiskDataDto;
    }

    private (bool, string, SeedDataDto?) ProcessDiskSlot(SeedDnaConsoleComponent component)
    {
        return component.DnaDiskSlot.Item is not { Valid: true } diskItem
            ? (false, string.Empty, null)
            : (true, EntityManager.GetComponent<MetaDataComponent>(diskItem).EntityName, ExtractDiskData(diskItem));
    }

    private SeedDataDto? ExtractDiskData(EntityUid dnaDisk)
    {
        return EntityManager.GetComponent<DnaDiskComponent>(dnaDisk).SeedData;
    }
}
