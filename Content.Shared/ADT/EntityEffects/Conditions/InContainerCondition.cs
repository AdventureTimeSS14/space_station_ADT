using Content.Shared.EntityConditions;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.EntityEffects.Conditions;

public sealed partial class InContainerConditionSystem : EntityConditionSystem<TransformComponent, InContainerCondition>
{
    [Dependency] private SharedContainerSystem _container = default!;

    protected override void Condition(Entity<TransformComponent> entity, ref EntityConditionEvent<InContainerCondition> args)
    {
        args.Result = _container.IsEntityInContainer(entity);
    }
}

public sealed partial class InContainerCondition : EntityConditionBase<InContainerCondition>
{
    public override string EntityConditionGuidebookText(IPrototypeManager prototype) => string.Empty;
}
