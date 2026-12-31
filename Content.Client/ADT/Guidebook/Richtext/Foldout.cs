using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Client.Guidebook.Richtext;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.ADT.Guidebook.Richtext;

public sealed class Foldout : BoxContainer, IDocumentTag
{
    private CollapsibleHeading? _heading;
    private bool _wired;

    public bool TryParseTag(Dictionary<string, string> args, [NotNullWhen(true)] out Control? control)
    {
        Orientation = LayoutOrientation.Vertical;
        HorizontalExpand = true;
        control = this;

        args.TryGetValue("Title", out var title);
        Init(title ?? string.Empty);

        return true;
    }

    public void Init(string title)
    {
        Orientation = LayoutOrientation.Vertical;
        HorizontalExpand = true;
        _heading = new CollapsibleHeading(title) { HorizontalExpand = true };
        AddChild(_heading);
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        if (!_wired && _heading != null)
        {
            _wired = true;
            _heading.OnToggled += args => SetBodyVisible(args.Pressed);
            SetBodyVisible(_heading.Pressed);
        }

        base.Draw(handle);
    }

    private void SetBodyVisible(bool visible)
    {
        foreach (var child in Children.Skip(1))
        {
            child.Visible = visible;
        }
    }
}
