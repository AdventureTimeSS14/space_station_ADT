using System.Linq;
using Content.Shared.ADT.BloodTypes;
using Content.Shared.ADT.Virology;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;

namespace Content.Shared.Body.Systems;

public sealed partial class BloodstreamSystem
{
    [Dependency] private readonly SharedADTBloodTypeSystem _bloodType = default!;

    private void AddBloodTypeData(EntityUid uid, List<ReagentData> data)
    {
        if (_bloodType.GetBloodType(uid) is { } bloodType)
            data.Add(bloodType);
    }

    public Solution SplitBloodOverflow(Entity<BloodstreamComponent?> ent, Solution portion)
    {
        var overflow = new Solution();
        if (!Resolve(ent, ref ent.Comp, logMissing: false)
            || !SolutionContainer.ResolveSolution(ent.Owner, ent.Comp.BloodSolutionName, ref ent.Comp.BloodSolution, out var bloodSolution))
            return overflow;

        var bloodType = CompOrNull<ADTBloodTypeComponent>(ent);
        ProtoMan.TryIndex(bloodType?.Species, out var species);

        foreach (var (reference, quantity) in ent.Comp.BloodReferenceSolution)
        {
            ProtoId<ReagentPrototype>? synthetic = null;
            if (species != null && species.Reagent == reference.Prototype)
                synthetic = species.Synthetic;

            var missing = FixedPoint2.Max(quantity - bloodSolution.GetTotalPrototypeQuantity(reference.Prototype), FixedPoint2.Zero);

            foreach (var entry in portion.Contents.ToArray())
            {
                if (entry.Reagent.Prototype != reference.Prototype && entry.Reagent.Prototype != synthetic)
                    continue;

                if (bloodType != null
                    && SharedADTBloodTypeSystem.GetData(entry.Reagent) is { } donor
                    && !_bloodType.IsCompatible(bloodType, donor))
                    continue;

                var fits = FixedPoint2.Min(entry.Quantity, missing);
                missing -= fits;

                if (entry.Quantity > fits)
                    overflow.AddReagent(entry.Reagent, portion.RemoveReagent(entry.Reagent, entry.Quantity - fits));
            }
        }

        return overflow;
    }

    public void RefreshBloodData(Entity<BloodstreamComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp, logMissing: false))
            return;

        var virus = ent.Comp.BloodData?.OfType<ADTVirusData>().FirstOrDefault();
        var data = NewEntityBloodData(ent);
        if (virus != null)
            data.Add(virus.Clone());

        SetBloodDataVirology((ent.Owner, ent.Comp), data, replaceForeign: true);

        if (virus != null)
            return;

        ent.Comp.BloodData = null;
        DirtyField(ent.Owner, ent.Comp, nameof(BloodstreamComponent.BloodData));
    }
}
