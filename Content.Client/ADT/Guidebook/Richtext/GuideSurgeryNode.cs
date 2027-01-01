using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Client.Guidebook.Controls;
using Content.Client.Guidebook.Richtext;
using Content.Shared.ADT.Surgery.Prototypes;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client.ADT.Guidebook.Richtext;

public sealed class GuideSurgeryNode : BoxContainer, IDocumentTag
{
    [Dependency] private readonly IPrototypeManager _proto = default!;

    public GuideSurgeryNode()
    {
        IoCManager.InjectDependencies(this);
        Orientation = LayoutOrientation.Vertical;
        HorizontalExpand = true;
    }

    public bool TryParseTag(Dictionary<string, string> args, [NotNullWhen(true)] out Control? control)
    {
        control = this;

        if (!args.TryGetValue("Graph", out var graphId)
            || !args.TryGetValue("Node", out var nodeName)
            || !_proto.TryIndex<SurgeryGraphPrototype>(graphId, out var graph))
            return false;

        if (graph.Nodes.FirstOrDefault(x => x.Name == nodeName) is not { } node)
            return false;

        args.TryGetValue("Skip", out var skipRaw);
        var skip = (skipRaw ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var edges = node.Edges.ToList();
        foreach (var packId in node.Packages)
        {
            if (_proto.TryIndex(packId, out var pack))
                edges.AddRange(pack.Edges);
        }

        foreach (var edge in edges)
        {
            if (edge.Label == string.Empty || skip.Contains(edge.Id))
                continue;

            AddChild(BuildEdge(edge));
        }

        return true;
    }

    private Control BuildEdge(SurgeryGraphEdge edge)
    {
        var foldout = new Foldout();
        foldout.Init(Loc.GetString(edge.Label));

        var body = new BoxContainer
        {
            Orientation = LayoutOrientation.Vertical,
            HorizontalExpand = true,
            Margin = new Thickness(20, 0, 0, 5),
        };

        for (var i = 0; i < edge.Steps.Count; i++)
        {
            body.AddChild(BuildStep(edge.Steps[i], i + 1, edge.Steps.Count));
        }

        foldout.AddChild(body);
        return foldout;
    }

    private Control BuildStep(SurgeryStepEntry step, int index, int total)
    {
        var row = new BoxContainer
        {
            Orientation = LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            VerticalAlignment = VAlignment.Center,
        };

        if (step.Quality is { } qualityId
            && _proto.TryIndex(qualityId, out var quality)
            && quality.GuidebookIcon is { } icon)
        {
            row.AddChild(new GuideEntityEmbed(icon, false, true));
        }

        var label = new RichTextLabel { HorizontalExpand = true, VerticalAlignment = VAlignment.Center };
        var text = Loc.GetString(step.Name);
        label.SetMessage(total > 1 ? $"{index}. {text}" : text);
        row.AddChild(label);

        return row;
    }
}
