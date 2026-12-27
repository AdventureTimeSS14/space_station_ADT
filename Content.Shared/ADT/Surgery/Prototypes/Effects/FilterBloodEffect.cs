using System.Linq;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Popups;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Surgery.Prototypes.Effects;

[Serializable, NetSerializable]
public sealed partial class FilterBloodEffect : SurgeryStepEffect
{
    [DataField]
    public LocId Popup = "surgery-effect-blood-filtered";

    public override void Apply(EntityUid patient, EntityUid? surgeon, EntityUid? usedItem, IEntityManager entityManager)
    {
        if (!entityManager.TryGetComponent<BloodstreamComponent>(patient, out var bloodstream))
            return;

        var solutionContainer = entityManager.System<SharedSolutionContainerSystem>();
        var filtered = false;

        if (solutionContainer.ResolveSolution(patient, bloodstream.BloodSolutionName, ref bloodstream.BloodSolution, out var blood))
        {
            var keep = bloodstream.BloodReferenceSolution.Contents.Select(x => x.Reagent.Prototype).ToHashSet();

            foreach (var content in blood.Contents.ToArray())
            {
                if (keep.Contains(content.Reagent.Prototype))
                    continue;

                solutionContainer.RemoveReagent(bloodstream.BloodSolution.Value, content.Reagent, content.Quantity);
                filtered = true;
            }
        }

        if (solutionContainer.ResolveSolution(patient, bloodstream.MetabolitesSolutionName, ref bloodstream.MetabolitesSolution, out var metabolites))
        {
            foreach (var content in metabolites.Contents.ToArray())
            {
                solutionContainer.RemoveReagent(bloodstream.MetabolitesSolution.Value, content.Reagent, content.Quantity);
                filtered = true;
            }
        }

        if (filtered)
            entityManager.System<SharedPopupSystem>().PopupEntity(Loc.GetString(Popup), patient, patient, PopupType.Medium);
    }
}
