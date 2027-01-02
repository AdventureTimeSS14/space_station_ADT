using Content.Server.Cargo.Systems;
using Content.Server.Research.Disk;
using Content.Shared.ADT.Cult;
using Content.Shared.Body;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Nutrition.Components;
using Content.Shared.Power.Components;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Stacks;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Whitelist;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Cult;

public sealed partial class ADTCultWhitelistOffering : ADTCultOffering
{
    [DataField(required: true)]
    public EntityWhitelist Whitelist = new();

    [DataField]
    public float Value;

    [DataField]
    public bool PerStack;

    public override float GetValue(IEntityManager entMan, EntityUid item)
    {
        if (!entMan.System<EntityWhitelistSystem>().IsValid(Whitelist, item))
            return 0;

        return PerStack && entMan.TryGetComponent<StackComponent>(item, out var stack) ? Value * stack.Count : Value;
    }
}

public sealed partial class ADTCultStackOffering : ADTCultOffering
{
    [DataField(required: true)]
    public List<ProtoId<StackPrototype>> Stacks = new();

    [DataField]
    public float Value;

    public override float GetValue(IEntityManager entMan, EntityUid item)
    {
        return entMan.TryGetComponent<StackComponent>(item, out var stack) && Stacks.Contains(stack.StackTypeId) ? Value * stack.Count : 0;
    }
}

public sealed partial class ADTCultOrganOffering : ADTCultOffering
{
    [DataField]
    public List<ProtoId<OrganCategoryPrototype>> Categories = new();

    [DataField]
    public float Value;

    public override float GetValue(IEntityManager entMan, EntityUid item)
    {
        var category = entMan.System<ADTCultSystem>().GetOrganCategory(item);
        return category != null && Categories.Contains(category.Value) ? Value : 0;
    }
}

public sealed partial class ADTCultReagentOffering : ADTCultOffering
{
    [DataField(required: true)]
    public List<ProtoId<ReagentPrototype>> Reagents = new();

    [DataField]
    public float ValuePerUnit = 1f;

    [DataField]
    public bool RequireEdible;

    public override float GetValue(IEntityManager entMan, EntityUid item)
    {
        if (RequireEdible && !entMan.HasComponent<EdibleComponent>(item))
            return 0;

        var total = 0f;
        var solutions = entMan.System<SharedSolutionContainerSystem>();
        foreach (var (_, solution) in solutions.EnumerateSolutions(item))
        {
            foreach (var (reagent, quantity) in solution.Comp.Solution.Contents)
            {
                if (Reagents.Contains(reagent.Prototype))
                    total += quantity.Float() * ValuePerUnit;
            }
        }

        return total;
    }
}

public sealed partial class ADTCultWeaponOffering : ADTCultOffering
{
    [DataField]
    public float GunValue = 150;

    [DataField]
    public EntityWhitelist? Blacklist;

    public override float GetValue(IEntityManager entMan, EntityUid item)
    {
        if (Blacklist != null && entMan.System<EntityWhitelistSystem>().IsValid(Blacklist, item))
            return 0;

        if (entMan.HasComponent<GunComponent>(item))
        {
            var ammo = new GetAmmoCountEvent();
            entMan.EventBus.RaiseLocalEvent(item, ref ammo);
            return GunValue + ammo.Count * 5;
        }

        if (!entMan.TryGetComponent<MeleeWeaponComponent>(item, out var melee))
            return 0;

        var force = melee.Damage.GetTotal().Float();
        return force * MathF.Sqrt(force);
    }
}

public sealed partial class ADTCultBatteryOffering : ADTCultOffering
{
    [DataField]
    public float Multiplier = 0.1f;

    [DataField]
    public float Max = 300;

    public override float GetValue(IEntityManager entMan, EntityUid item)
    {
        if (!entMan.TryGetComponent<BatteryComponent>(item, out var battery) || entMan.HasComponent<GunComponent>(item))
            return 0;

        return Math.Min(Max, entMan.System<SharedBatterySystem>().GetCharge((item, battery)) * Multiplier);
    }
}

public sealed partial class ADTCultPriceOffering : ADTCultOffering
{
    [DataField]
    public float Multiplier = 0.05f;

    public override float GetValue(IEntityManager entMan, EntityUid item)
    {
        return (float) entMan.System<PricingSystem>().GetPrice(item) * Multiplier;
    }
}

public sealed partial class ADTCultResearchOffering : ADTCultOffering
{
    [DataField]
    public float Multiplier = 0.01f;

    public override float GetValue(IEntityManager entMan, EntityUid item)
    {
        return entMan.TryGetComponent<ResearchDiskComponent>(item, out var disk) ? disk.Points * Multiplier : 0;
    }
}
