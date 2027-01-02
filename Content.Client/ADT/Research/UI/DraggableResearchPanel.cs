using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;
using System.Linq;
using System.Numerics;

namespace Content.Client.ADT.Research.UI;

public sealed partial class DraggablePanel : LayoutContainer
{
    private readonly List<(ResearchConsoleItem Parent, ResearchConsoleItem Child)> _links = new();

    internal void RebuildLinks()
    {
        _links.Clear();
        var items = Children.OfType<ResearchConsoleItem>().ToDictionary(item => item.Prototype.ID);
        foreach (var item in items.Values)
        {
            foreach (var id in item.Prototype.RequiredTech)
            {
                if (items.TryGetValue(id.Id, out var parent) && parent != item)
                    _links.Add((parent, item));
            }
        }
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        foreach (var (parent, child) in _links)
        {
            var start = parent.PixelRect.Center;
            var end = child.PixelRect.Center;
            var corner = new Vector2(start.X, end.Y);
            if (start != corner)
                handle.DrawLine(start, corner, Color.White);
            if (corner != end)
                handle.DrawLine(corner, end, Color.White);
        }
    }
}
