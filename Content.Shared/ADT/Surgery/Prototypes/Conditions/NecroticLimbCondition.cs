using Content.Shared.ADT.Body.Necrosis;
using Content.Shared.Body;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Surgery.Prototypes.Conditions;

[Serializable, NetSerializable]
public sealed partial class NecroticLimbCondition : SurgeryStepCondition
{
    [DataField(required: true)]
    public ProtoId<OrganCategoryPrototype> OrganId;

    public override bool Check(EntityUid patient, IEntityManager entityManager)
    {
        return entityManager.System<ADTLimbNecrosisSystem>().IsDead(patient, OrganId);
    }
}
