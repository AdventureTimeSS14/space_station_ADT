using Content.Shared.ADT.Surgery.Components;
using Content.Shared.Body;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Surgery.Prototypes.Conditions;

[Serializable, NetSerializable]
public sealed partial class OrganCavityCondition : SurgeryStepCondition
{
    [DataField(required: true)]
    public ProtoId<OrganCategoryPrototype> OrganId;

    [DataField(required: true)]
    public ADTOrganCavity Cavity;

    [DataField]
    public bool Standard = true;

    public override bool Check(EntityUid patient, IEntityManager entityManager)
    {
        if (!entityManager.TryGetComponent<ADTSurgicalAnatomyComponent>(patient, out var anatomy)
            || !anatomy.Cavities.TryGetValue(OrganId, out var cavity))
            return Standard;

        return cavity == Cavity;
    }
}
