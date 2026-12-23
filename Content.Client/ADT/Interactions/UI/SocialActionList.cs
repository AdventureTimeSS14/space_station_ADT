using System.Numerics;
using Content.Client.UserInterface.Controls;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.ADT.Interactions.UI;

public sealed class SocialActionList : ListContainer
{
    public event Action<float>? ContentWidthChanged;
    private float _contentWidth;

    public bool HasScrollBar
    {
        get
        {
            foreach (var child in Children)
            {
                if (child is VScrollBar { Visible: true })
                    return true;
            }

            return false;
        }
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        var result = base.ArrangeOverride(finalSize);
        var width = finalSize.X;
        var hasRow = false;
        foreach (var child in Children)
        {
            if (child is ListContainerButton button)
            {
                width = button.Width;
                hasRow = true;
                break;
            }
        }

        if (!hasRow)
        {
            foreach (var child in Children)
            {
                if (child is VScrollBar { Visible: true } scrollBar)
                {
                    width -= scrollBar.DesiredSize.X;
                    break;
                }
            }
        }

        if (MathF.Abs(width - _contentWidth) > 0.5f)
        {
            _contentWidth = width;
            ContentWidthChanged?.Invoke(width);
        }

        return result;
    }
}
