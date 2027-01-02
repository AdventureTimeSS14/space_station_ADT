using Content.Shared.EntityConditions;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Cult;

public sealed partial class ADTCultistConditionSystem : EntityConditionSystem<MetaDataComponent, ADTCultistCondition>
{
    protected override void Condition(Entity<MetaDataComponent> entity, ref EntityConditionEvent<ADTCultistCondition> args)
    {
        args.Result = HasComp<ADTCultistComponent>(entity);
    }
}

public sealed partial class ADTCultistCondition : EntityConditionBase<ADTCultistCondition>
{
    public override string EntityConditionGuidebookText(IPrototypeManager prototype)
    {
        return Loc.GetString("reagent-effect-condition-guidebook-has-component",
            ("comp", Loc.GetString("reagent-comp-condition-adt-cultist")),
            ("invert", Inverted));
    }
}
