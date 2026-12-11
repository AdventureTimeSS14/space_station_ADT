using Content.Shared.Cargo.Components;
using Content.Shared.Stacks;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Devil;

public static class DevilContractCatalog
{
    private static readonly IReadOnlyDictionary<string, decimal> PriceOverrides = new Dictionary<string, decimal>(StringComparer.Ordinal)
    {
        ["Paper"] = 0.1m,
        ["Pen"] = 0.1m,
        ["FoodSnackChips"] = 0.2m,
        ["Soap"] = 0.2m,
        ["DrinkWaterBottleFull"] = 0.3m,
        ["Gauze"] = 0.4m,
        ["Screwdriver"] = 0.4m,
        ["Wrench"] = 0.4m,
        ["Crowbar"] = 0.5m,
        ["FlashlightLantern"] = 0.5m,
        ["Wirecutter"] = 0.5m,
        ["Brutepack"] = 0.6m,
        ["PowerCellSmall"] = 0.6m,
        ["CableApcStack"] = 0.7m,
        ["HandLabeler"] = 0.7m,
        ["Welder"] = 0.8m,
        ["HandheldGPSBasic"] = 0.9m,
        ["MedkitFilled"] = 1m,
        ["EmergencyMedipen"] = 1.2m,
        ["Multitool"] = 1.3m,
        ["HandheldHealthAnalyzer"] = 1.5m,
        ["ClothingHandsGlovesColorYellow"] = 2m,
        ["ClothingOuterHardsuitEngineering"] = 4m,
    };

    // These can spawn mobs, enable roles, start station rules, or place multiple entities at once.
    private static readonly string[] SpawnControllers =
    [
        "GhostRoleMobSpawner", "GhostRoleAntagSpawner", "AntagSpawner", "AntagMultipleRoleSpawner",
        "RandomSpawner", "ConditionalSpawner", "EntityTableSpawner", "TimedSpawner", "SpawnInVentSpawner",
        "SalvageMobSpawner", "NukeOperativeSpawner", "GameRule", "MapGrid", "StationData", "Marker",
    ];

    public static bool IsEligible(EntityPrototype prototype)
    {
        if (prototype.Abstract || prototype.HideSpawnMenu ||
            prototype.Components.ContainsKey("MobState") || prototype.Components.ContainsKey("NpcFactionMember") ||
            prototype.Components.ContainsKey("MobThresholds"))
            return false;

        var components = prototype.Components;
        foreach (var name in SpawnControllers)
        {
            if (components.ContainsKey(name))
                return false;
        }

        if (components.ContainsKey("Anchorable") || components.ContainsKey("Construction"))
        {
            if (!prototype.Components.ContainsKey("Item") || components.ContainsKey("Airtight") ||
                components.ContainsKey("Door") || components.ContainsKey("Machine") || components.ContainsKey("Computer"))
                return false;
        }

        // Portable items and temporary effects without collision, damage or interaction.
        if (prototype.Components.ContainsKey("Item"))
            return true;

        if (!prototype.Components.ContainsKey("TimedDespawn"))
            return false;

        foreach (var (name, _) in components)
        {
            if (name is not ("MetaData" or "Transform" or "Sprite" or "PointLight" or "Appearance" or
                "TimedDespawn" or "AnimationPlayer" or "Tag" or "Visibility" or "EffectVisuals"))
                return false;
        }

        return true;
    }

    public static decimal GetPrice(EntityPrototype prototype)
    {
        if (PriceOverrides.TryGetValue(prototype.ID, out var price))
            return price;

        var components = prototype.Components;
        var priceFloor = GetPriceFloor(prototype);
        var marketPrice = 0m;
        if (components.TryGetValue("StaticPrice", out var entry) &&
            entry.Component is StaticPriceComponent { Price: > 0 } value)
        {
            marketPrice = (decimal) Math.Min(value.Price / 600, 50);
        }

        if (components.TryGetValue("Stack", out var stackEntry) && stackEntry.Component is StackComponent stack)
            priceFloor = Math.Max(priceFloor, Math.Min(stack.Count * 0.05m, 4m));

        return Math.Ceiling(Math.Max(priceFloor, marketPrice) * 10) / 10;
    }

    private static decimal GetPriceFloor(EntityPrototype prototype)
    {
        var components = prototype.Components;
        var id = prototype.ID;
        if (id.Contains("Nuclear", StringComparison.OrdinalIgnoreCase) ||
            id.Contains("Admin", StringComparison.OrdinalIgnoreCase) ||
            id.Contains("Uplink", StringComparison.OrdinalIgnoreCase) ||
            id.Contains("Antimatter", StringComparison.OrdinalIgnoreCase) || id.Contains("AllAccess", StringComparison.OrdinalIgnoreCase))
            return 25m;

        if (components.ContainsKey("IdCard"))
            return 8m;
        if (components.ContainsKey("Explosive"))
            return 7m;
        if (components.ContainsKey("Gun"))
            return components.ContainsKey("Contraband") ? 6m : 3m;
        if (components.ContainsKey("Armor"))
            return components.ContainsKey("Contraband") ? 5m : 2m;
        if (components.ContainsKey("Contraband"))
            return 3m;
        if (components.ContainsKey("MeleeWeapon") && !components.ContainsKey("Tool"))
            return 1.5m;
        if (components.ContainsKey("Hypospray") || components.ContainsKey("Defibrillator"))
            return 2m;
        if (components.ContainsKey("StorageFill"))
            return 2m;
        if (components.ContainsKey("PowerCell") || components.ContainsKey("Tool"))
            return 0.8m;
        if (components.ContainsKey("PDA") || components.ContainsKey("MachineBoard"))
            return 1.5m;
        if (components.ContainsKey("Edible") || components.ContainsKey("Drink"))
            return 0.3m;
        if (components.ContainsKey("Clothing") || components.ContainsKey("Stack"))
            return 0.5m;

        return 0.5m;
    }
}