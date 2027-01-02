using System.Diagnostics.CodeAnalysis;
using Content.Shared.ADT.Silicons.Borgs.Components;
using Content.Shared.Emoting;
using Content.Shared.Emp;
using Content.Shared.Interaction.Events;
using Content.Shared.Movement.Pulling.Events;
using Content.Shared.Pointing;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Stunnable;

namespace Content.Shared.Silicons.Borgs;

public abstract partial class SharedBorgSystem
{
    private bool IsActivationBlocked(EntityUid uid)
    {
        return HasComp<ADTBorgFrozenComponent>(uid) || HasComp<ADTBorgShutdownComponent>(uid) ||
               HasComp<EmpDisabledComponent>(uid);
    }

    private void InitializeFreeze()
    {
        SubscribeLocalEvent<ADTBorgFrozenComponent, StunEndAttemptEvent>(OnFrozenStunEnd);
        SubscribeLocalEvent<ADTBorgFrozenComponent, ConsciousAttemptEvent>(OnFrozenAction);
        SubscribeLocalEvent<ADTBorgFrozenComponent, PullAttemptEvent>(OnFrozenPull);
        SubscribeLocalEvent<ADTBorgFrozenComponent, PointAttemptEvent>(CancelFrozenAttempt);
        SubscribeLocalEvent<ADTBorgFrozenComponent, EmoteAttemptEvent>(CancelFrozenAttempt);
    }

    private void OnFrozenStunEnd(Entity<ADTBorgFrozenComponent> ent, ref StunEndAttemptEvent args)
    {
        if (ent.Comp.Running)
            args.Cancelled = true;
    }

    private void OnFrozenAction(Entity<ADTBorgFrozenComponent> ent, ref ConsciousAttemptEvent args)
    {
        args.Cancelled = true;
    }

    private void OnFrozenPull(Entity<ADTBorgFrozenComponent> ent, ref PullAttemptEvent args)
    {
        if (args.PullerUid == ent.Owner)
            args.Cancelled = true;
    }

    private void CancelFrozenAttempt(EntityUid uid, ADTBorgFrozenComponent component, CancellableEntityEventArgs args)
    {
        args.Cancel();
    }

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
