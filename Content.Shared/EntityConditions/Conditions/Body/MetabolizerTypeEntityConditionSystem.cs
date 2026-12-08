using System.Linq;
using Content.Shared.Localizations;
using Content.Shared.ADT.Devil;
using Content.Shared.Atmos;
using Content.Shared.Body;
using Robust.Shared.Timing;
using Content.Shared.Metabolism;
using Robust.Shared.Prototypes;

namespace Content.Shared.EntityConditions.Conditions.Body;

/// <inheritdoc cref="EntityCondition"/>
public sealed partial class MetabolizerTypeCondition : EntityConditionBase<MetabolizerTypeCondition>
{
    /// <summary>
    /// Which metabolizer types would fulfill this condition. Need only one match.
    /// </summary>
    [DataField(required: true)]
    public ProtoId<MetabolizerTypePrototype>[] Type = default!;

    // These options are used only by oxygen and nitrogen respiration reactions.
    [DataField] public Gas? ContractRespirationGas;
    [DataField] public bool RequireNativeType;
    [DataField] public bool IgnoreForContractBreathing;

    public override string EntityConditionGuidebookText(IPrototypeManager prototype)
    {
        var typeList = new List<string>();

        foreach (var type in Type)
        {
            if (!prototype.Resolve(type, out var proto))
                continue;

            typeList.Add(proto.LocalizedName);
        }

        var names = ContentLocalizationManager.FormatListToOr(typeList);

        return Loc.GetString("entity-condition-guidebook-organ-type",
            ("name", names),
            ("shouldhave", !Inverted));
    }
}

/// <summary>
/// Returns true if this entity has any of the listed metabolizer types.
/// </summary>
/// <inheritdoc cref="EntityConditionSystem{T, TCondition}"/>
public sealed partial class MetabolizerTypeEntityConditionSystem : EntityConditionSystem<MetabolizerComponent, MetabolizerTypeCondition>
{
    [Dependency] private IGameTiming _timing = default!;

    protected override void Condition(Entity<MetabolizerComponent> entity, ref EntityConditionEvent<MetabolizerTypeCondition> args)
    {
        var condition = args.Condition;
        var native = entity.Comp.MetabolizerTypes?.Overlaps(condition.Type) == true;
        args.Result = native;
        if ((condition.ContractRespirationGas == null && !condition.IgnoreForContractBreathing) ||
            !TryComp<OrganComponent>(entity, out var organ) ||
            !TryComp<ADTDevilBodyAdaptationComponent>(organ.Body, out var adaptation) ||
            adaptation.Breathing is not { } mode || adaptation.BreathingUntil <= _timing.CurTime)
            return;

        if (condition.IgnoreForContractBreathing)
        {
            args.Result = false;
            return;
        }

        var gas = condition.ContractRespirationGas;
        var canBreathe = mode == DevilBodyChangeKind.DualBreathing ||
            (mode == DevilBodyChangeKind.Oxygen && gas == Gas.Oxygen) ||
            (mode == DevilBodyChangeKind.Nitrogen && gas == Gas.Nitrogen);
        // Inversion is applied by the condition framework after this method.
        args.Result = condition.RequireNativeType
            ? native && canBreathe
            : condition.Inverted ? !canBreathe : canBreathe;
    }
}
