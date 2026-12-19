using System.Diagnostics.CodeAnalysis;
using Content.Shared.ADT.Silicons.Borgs.Components;
using Content.Shared.Silicons.Borgs.Components;

namespace Content.Shared.Silicons.Borgs;

public abstract partial class SharedBorgSystem
{
    public int CountOccupiedModuleSlots(Entity<BorgChassisComponent?> chassis)
    {
        if (!Resolve(chassis, ref chassis.Comp))
            return 0;

        var count = 0;
        foreach (var moduleEnt in chassis.Comp.ModuleContainer.ContainedEntities)
        {
            if (_moduleQuery.TryGetComponent(moduleEnt, out var module) && module.CountsTowardsCapacity)
                count++;
        }

        return count;
    }

    public bool TryGetBorgBrain(EntityUid chassis, out EntityUid brain)
    {
        if (TryComp(chassis, out BorgChassisComponent? borg) && borg.BrainEntity is { } b)
        {
            brain = b;
            return true;
        }

        brain = default;
        return false;
    }

    public bool TryGetStorageModule(Entity<BorgChassisComponent?> chassis, [NotNullWhen(true)] out EntityUid? module)
    {
        if (Resolve(chassis, ref chassis.Comp))
        {
            foreach (var moduleEnt in chassis.Comp.ModuleContainer.ContainedEntities)
            {
                if (!HasComp<ADTBorgStorageModuleComponent>(moduleEnt))
                    continue;

                module = moduleEnt;
                return true;
            }
        }

        module = null;
        return false;
    }

    public bool TryGetHostBorgChassis(EntityUid brain, out EntityUid chassis)
    {
        chassis = Transform(brain).ParentUid;
        return HasComp<BorgChassisComponent>(chassis);
    }
}
