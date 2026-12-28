using System.Linq;
using Content.Shared.ADT.BloodTypes;
using Content.Shared.ADT.Chemistry.Components;
using Content.Shared.ADT.Medical.IV;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Physics;
using Robust.Shared.Containers;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Medical.IV;

public sealed class IvDripSystem : SharedIvDripSystem
{
    [Dependency] private BloodstreamSystem _bloodstream = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;

    public override void Update(float frameTime)
    {
        var query = EntityQueryEnumerator<ADTActiveIVComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            if (TryComp<IVDripComponent>(uid, out var stand))
                UpdateStand((uid, stand));
            else if (TryComp<BloodPackComponent>(uid, out var pack))
                UpdatePack((uid, pack));
        }
    }

    protected override void OnConnectionChanged(EntityUid source, EntityUid? target)
    {
        if (target == null)
        {
            RemCompDeferred<ADTActiveIVComponent>(source);
            RemCompDeferred<JointVisualsComponent>(source);
            return;
        }

        EnsureComp<ADTActiveIVComponent>(source);

        var stand = CompOrNull<IVDripComponent>(source);
        var tube = stand?.Tube ?? CompOrNull<BloodPackComponent>(source)?.Tube;
        if (tube == null)
            return;

        var visuals = EnsureComp<JointVisualsComponent>(source);
        visuals.Sprite = tube;
        visuals.Target = target;
        visuals.OffsetA = stand?.TubeOffset ?? default;
        Dirty(source, visuals);
    }

    private void UpdateStand(Entity<IVDripComponent> stand)
    {
        if (stand.Comp.AttachedTo is not { } patient)
            return;

        if (!CanReach(stand, patient, stand.Comp.Range))
        {
            Rip(stand, patient);
            return;
        }

        if (_timing.CurTime < stand.Comp.TransferAt)
            return;

        if (_itemSlots.GetItemOrNull(stand.Owner, stand.Comp.Slot) is not { } pack ||
            !TryComp<BloodPackComponent>(pack, out var packComp))
            return;

        stand.Comp.TransferAt = _timing.CurTime + stand.Comp.TransferDelay;
        Dirty(stand);
        Transfer((pack, packComp), patient, stand.Comp.Injecting, stand.Comp.CurrentTransferAmount);
    }

    private void UpdatePack(Entity<BloodPackComponent> pack)
    {
        if (pack.Comp.AttachedTo is not { } patient)
            return;

        if (!IsHeld(pack))
        {
            Slip(pack, patient);
            return;
        }

        if (!CanReach(pack, patient, pack.Comp.Range))
        {
            Rip(pack, patient);
            return;
        }

        if (_timing.CurTime < pack.Comp.TransferAt)
            return;

        pack.Comp.TransferAt = _timing.CurTime + pack.Comp.TransferDelay;
        Transfer(pack, patient, pack.Comp.Injecting, pack.Comp.TransferAmount);
    }

    private bool IsHeld(EntityUid pack)
    {
        return _container.TryGetContainingContainer((pack, null, null), out var container) &&
            _hands.IsHolding(container.Owner, pack);
    }

    private bool CanReach(EntityUid source, EntityUid patient, float range)
    {
        return !TerminatingOrDeleted(patient) && InRange(source, patient, range);
    }

    private void Transfer(Entity<BloodPackComponent> pack, EntityUid patient, bool injecting, FixedPoint2 amount)
    {
        if (!TryComp<BloodstreamComponent>(patient, out var blood) ||
            !_solution.TryGetSolution(pack.Owner, pack.Comp.Solution, out var packSolution))
            return;

        if (injecting)
            Inject(packSolution.Value, (patient, blood), amount);
        else if (blood.CanBeIVDripped)
            Draw(pack, packSolution.Value, (patient, blood), amount);
    }

    private void Inject(Entity<SolutionComponent> pack, Entity<BloodstreamComponent> patient, FixedPoint2 amount)
    {
        var portion = _solution.SplitSolution(pack, FixedPoint2.Min(amount, pack.Comp.Solution.Volume));
        _solution.TryAddSolution(pack, _bloodstream.SplitBloodOverflow(patient.AsNullable(), portion));
        if (portion.Volume <= FixedPoint2.Zero)
            return;

        if (!HasComp<ADTBloodTypeComponent>(patient))
            InjectOwnBlood(portion, patient);

        if (!_bloodstream.TryAddToBloodstream(patient.AsNullable(), portion))
            _solution.TryAddSolution(pack, portion);
    }

    private void InjectOwnBlood(Solution portion, Entity<BloodstreamComponent> patient)
    {
        var reference = patient.Comp.BloodReferenceSolution;
        var restored = FixedPoint2.Zero;
        foreach (var entry in reference.Contents.ToArray())
        {
            restored += portion.RemoveReagent(entry.Reagent.Prototype, portion.Volume, ignoreReagentData: true);
        }

        if (restored > FixedPoint2.Zero)
            _bloodstream.TryModifyBloodLevel(patient.AsNullable(), restored);
    }

    private void Draw(
        Entity<BloodPackComponent> pack,
        Entity<SolutionComponent> packSolution,
        Entity<BloodstreamComponent> patient,
        FixedPoint2 amount)
    {
        if (_bloodstream.GetBloodLevel(patient.AsNullable()) <= pack.Comp.MinDrawLevel ||
            !_solution.TryGetSolution(patient.Owner, patient.Comp.BloodSolutionName, out var stream, out var streamSolution))
            return;

        var taken = FixedPoint2.Min(amount, packSolution.Comp.Solution.AvailableVolume);
        if (taken <= FixedPoint2.Zero)
            return;

        var drawn = TryComp<ADTReagentWhitelistComponent>(pack, out var whitelist)
            ? streamSolution.SplitSolutionWithOnly(taken, whitelist.Reagents.ToArray())
            : streamSolution.SplitSolution(taken);

        _solution.UpdateChemicals(stream.Value);
        _solution.TryAddSolution(packSolution, drawn);
    }
}
