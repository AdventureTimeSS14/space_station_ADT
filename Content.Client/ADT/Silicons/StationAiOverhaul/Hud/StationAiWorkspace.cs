using System.Numerics;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.ADT.Silicons.StationAiOverhaul.Hud;

public sealed class StationAiWorkspace : SplitContainer
{
    public const float DefaultSidebarWidth = 320;
    private float? _pendingSidebarWidth = DefaultSidebarWidth;

    public void SetSidebarWidth(float width)
    {
        _pendingSidebarWidth = width;
        InvalidateArrange();
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        if (_pendingSidebarWidth is { } width && finalSize.X > 0)
        {
            SetSplitFractionOnNextArrange((width + SplitWidth / 2) / finalSize.X);
            _pendingSidebarWidth = null;
        }
        return base.ArrangeOverride(finalSize);
    }
}
