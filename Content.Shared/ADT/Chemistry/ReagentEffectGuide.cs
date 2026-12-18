using System.Linq;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.EntityEffects;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Chemistry;

[Serializable, NetSerializable]
public struct ReagentEffectGuideLine
{
    public string Effect;
    public float Chance;
    public string[] Conditions;

    public ReagentEffectGuideLine(string effect, float chance, string[] conditions)
    {
        Effect = effect;
        Chance = chance;
        Conditions = conditions;
    }
}

[Serializable, NetSerializable]
public struct ReactiveEffectGuide
{
    public string[] Methods;
    public ReagentEffectGuideLine[] Lines;

    public ReactiveEffectGuide(string[] methods, ReagentEffectGuideLine[] lines)
    {
        Methods = methods;
        Lines = lines;
    }
}

public static class ReagentEffectGuide
{
    public static ReagentEffectGuideLine[] MakeLines(
        ReagentPrototype reagent,
        IPrototypeManager prototype,
        IEntitySystemManager entSys,
        IEnumerable<EntityEffect> effects,
        FixedPoint2 metabolism)
    {
        var lines = new List<ReagentEffectGuideLine>();
        foreach (var effect in effects)
        {
            if (effect.EntityEffectGuidebookText(prototype, entSys) is not { } text)
                continue;

            var conditions = new List<string>();
            var quantity = (double)(effect.MinScale * metabolism);
            if (quantity > 0)
            {
                conditions.Add(Loc.GetString("reagent-guide-condition-min-quantity",
                    ("quantity", quantity),
                    ("reagent", reagent.LocalizedName)));
            }

            if (effect.Conditions != null)
            {
                foreach (var condition in effect.Conditions)
                {
                    conditions.Add(condition.EntityConditionGuidebookText(prototype));
                }
            }

            lines.Add(new ReagentEffectGuideLine(text, effect.Probability, conditions.ToArray()));
        }

        return lines.ToArray();
    }

    public static List<ReactiveEffectGuide> MakeReactive(
        ReagentPrototype reagent,
        IPrototypeManager prototype,
        IEntitySystemManager entSys)
    {
        var result = new List<ReactiveEffectGuide>();
        if (reagent.ReactiveEffects == null)
            return result;

        foreach (var (_, entry) in reagent.ReactiveEffects)
        {
            var lines = MakeLines(reagent, prototype, entSys, entry.Effects, FixedPoint2.New(1f));
            if (lines.Length == 0)
                continue;

            var methods = entry.Methods
                .OrderBy(m => m)
                .Select(m => Loc.GetString($"reagent-guide-method-{m.ToString().ToLowerInvariant()}"))
                .ToArray();

            result.Add(new ReactiveEffectGuide(methods, lines));
        }

        return result;
    }
}
