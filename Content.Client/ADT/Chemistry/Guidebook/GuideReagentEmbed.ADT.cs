using System.Linq;
using Content.Client.ADT.Chemistry.Guidebook;
using Content.Shared.ADT.Chemistry;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Metabolism;

namespace Content.Client.Guidebook.Controls;

public sealed partial class GuideReagentEmbed
{
    private void GenerateEffects(ReagentPrototype reagent)
    {
        EffectsDescriptionContainer.Children.Clear();
        PlantMetabolismsDescriptionContainer.Children.Clear();

        if (!_chemistryGuideData.ReagentGuideRegistry.TryGetValue(reagent.ID, out var entry))
        {
            EffectsContainer.Visible = false;
            PlantMetabolismsContainer.Visible = false;
            return;
        }

        var effects = new ADTReagentEffectsView();

        if (entry.GuideEntries != null)
        {
            foreach (var (stage, stageEntry) in entry.GuideEntries)
            {
                var lines = stageEntry.Lines ?? Array.Empty<ReagentEffectGuideLine>();
                var header = Loc.GetString("guidebook-reagent-effects-metabolism-stage-rate",
                    ("stage", _prototype.Index<MetabolismStagePrototype>(stage).LocalizedName),
                    ("rate", stageEntry.MetabolismRate));

                effects.AddSection(header, lines, MetabolitesText(stageEntry));
            }
        }

        if (entry.ReactiveEffects != null)
        {
            foreach (var reactive in entry.ReactiveEffects)
            {
                var methods = string.Join($" {Loc.GetString("reagent-guide-or")} ", reactive.Methods);
                effects.AddSection(Loc.GetString("reagent-guide-reactive-header", ("methods", methods)), reactive.Lines);
            }
        }

        EffectsContainer.Visible = effects.ChildCount > 0;
        if (EffectsContainer.Visible)
            EffectsDescriptionContainer.AddChild(effects);

        if (entry.PlantLines is { Length: > 0 } plantLines)
        {
            var plants = new ADTReagentEffectsView();
            plants.AddSection(Loc.GetString("guidebook-reagent-plant-metabolisms-rate"), plantLines);
            PlantMetabolismsDescriptionContainer.AddChild(plants);
            PlantMetabolismsContainer.Visible = true;
        }
        else
        {
            PlantMetabolismsContainer.Visible = false;
        }
    }

    private string? MetabolitesText(ReagentEffectsGuideEntry entry)
    {
        if (entry.Metabolites is not { Count: > 0 } metabolites)
            return null;

        var items = metabolites
            .Select(pair => Loc.GetString("reagent-guide-metabolite",
                ("reagent", _prototype.Index(pair.Key).LocalizedName),
                ("rate", (double)pair.Value)))
            .OrderBy(text => text)
            .ToList();

        return Loc.GetString("reagent-guide-metabolites", ("items", string.Join(", ", items)));
    }
}
