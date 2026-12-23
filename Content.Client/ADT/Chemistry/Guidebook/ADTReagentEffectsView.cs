using System.Linq;
using Content.Shared.ADT.Chemistry;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Utility;

namespace Content.Client.ADT.Chemistry.Guidebook;

public sealed class ADTReagentEffectsView : BoxContainer
{
    private static readonly Color ConditionText = Color.FromHex("#c9b48a");
    private static readonly Color ChanceText = Color.FromHex("#e3a857");
    private static readonly Color MutedText = Color.FromHex("#8a8a8a");
    private static readonly Color GroupBackground = Color.FromHex("#1b1d20");
    private static readonly Color GroupBorder = Color.FromHex("#8c7550");

    public ADTReagentEffectsView()
    {
        Orientation = LayoutOrientation.Vertical;
        HorizontalExpand = true;
        SeparationOverride = 10;
    }

    public void AddSection(string headerMarkup, IReadOnlyList<ReagentEffectGuideLine> lines, string? footerMarkup = null)
    {
        if (lines.Count == 0 && footerMarkup == null)
            return;

        var section = new BoxContainer
        {
            Orientation = LayoutOrientation.Vertical,
            HorizontalExpand = true,
            SeparationOverride = 4,
        };

        section.AddChild(MakeLabel(headerMarkup));

        var body = new BoxContainer
        {
            Orientation = LayoutOrientation.Vertical,
            HorizontalExpand = true,
            SeparationOverride = 6,
            Margin = new Thickness(12, 0, 4, 0),
        };

        var groups = new List<(string Key, string[] Conditions, List<ReagentEffectGuideLine> Lines)>();
        foreach (var line in lines)
        {
            var key = string.Join("\n", line.Conditions);
            var index = groups.FindIndex(g => g.Key == key);
            if (index < 0)
            {
                groups.Add((key, line.Conditions, new List<ReagentEffectGuideLine>()));
                index = groups.Count - 1;
            }

            groups[index].Lines.Add(line);
        }

        foreach (var group in groups.OrderBy(g => g.Conditions.Length == 0 ? 0 : 1))
        {
            if (group.Conditions.Length == 0)
            {
                body.AddChild(MakeEffects(group.Lines));
                continue;
            }

            body.AddChild(MakeConditionalGroup(group.Conditions, group.Lines));
        }

        if (footerMarkup != null)
            body.AddChild(MakeLabel($"[color={MutedText.ToHex()}]{footerMarkup}[/color]"));

        section.AddChild(body);
        AddChild(section);
    }

    private static Control MakeConditionalGroup(string[] conditions, List<ReagentEffectGuideLine> lines)
    {
        var panel = new PanelContainer
        {
            HorizontalExpand = true,
            PanelOverride = new StyleBoxFlat
            {
                BackgroundColor = GroupBackground,
                BorderColor = GroupBorder,
                BorderThickness = new Thickness(2, 0, 0, 0),
                ContentMarginLeftOverride = 10,
                ContentMarginRightOverride = 8,
                ContentMarginTopOverride = 5,
                ContentMarginBottomOverride = 6,
            },
        };

        var content = new BoxContainer
        {
            Orientation = LayoutOrientation.Vertical,
            HorizontalExpand = true,
            SeparationOverride = 4,
        };

        var conditionBox = new BoxContainer
        {
            Orientation = LayoutOrientation.Vertical,
            HorizontalExpand = true,
            Margin = new Thickness(0, 0, 0, 2),
        };

        foreach (var condition in conditions)
        {
            conditionBox.AddChild(MakeLabel($"[color={ConditionText.ToHex()}][italic]{Capitalize(condition)}[/italic][/color]"));
        }

        content.AddChild(conditionBox);
        content.AddChild(MakeEffects(lines));

        panel.AddChild(content);
        return panel;
    }

    private static Control MakeEffects(List<ReagentEffectGuideLine> lines)
    {
        var box = new BoxContainer
        {
            Orientation = LayoutOrientation.Vertical,
            HorizontalExpand = true,
            SeparationOverride = 2,
        };

        foreach (var line in lines)
        {
            var text = Capitalize(line.Effect.Replace("  ", " "));
            if (line.Chance < 1f)
            {
                var chance = Loc.GetString("reagent-guide-chance", ("chance", line.Chance));
                text = $"[color={ChanceText.ToHex()}][bold]{chance}[/bold][/color]  {text}";
            }

            box.AddChild(MakeLabel(text));
        }

        return box;
    }

    private static RichTextLabel MakeLabel(string markup)
    {
        var label = new RichTextLabel
        {
            HorizontalExpand = true,
        };

        var message = new FormattedMessage();
        message.AddMarkupPermissive(markup);
        label.SetMessage(message);
        return label;
    }

    private static string Capitalize(string markup)
    {
        var depth = 0;
        for (var i = 0; i < markup.Length; i++)
        {
            var c = markup[i];
            if (c == '[')
            {
                depth++;
                continue;
            }

            if (c == ']')
            {
                depth = Math.Max(0, depth - 1);
                continue;
            }

            if (depth > 0 || !char.IsLetter(c))
                continue;

            if (char.IsUpper(c))
                return markup;

            var chars = markup.ToCharArray();
            chars[i] = char.ToUpper(c);
            return new string(chars);
        }

        return markup;
    }
}
