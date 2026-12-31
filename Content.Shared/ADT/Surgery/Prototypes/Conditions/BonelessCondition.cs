using Content.Shared.ADT.Surgery.Components;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Surgery.Prototypes.Conditions;

[Serializable, NetSerializable]
public sealed partial class BonelessCondition : SurgeryStepCondition
{
    public override bool Check(EntityUid patient, IEntityManager entityManager)
    {
        return entityManager.TryGetComponent<ADTSurgicalAnatomyComponent>(patient, out var anatomy) && anatomy.Boneless;
    }
}
