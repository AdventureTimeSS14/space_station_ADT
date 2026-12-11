using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface.CustomControls;

namespace Content.Client.ADT.Devil;

internal static class DevilWindowLayout
{
    internal static PanelContainer Scroll(Control page)
    {
        var frame = new StyleBoxTexture
        {
            Texture = IoCManager.Resolve<IResourceCache>()
                .GetResource<TextureResource>("/Textures/ADT/Interface/Devil/scroll_frame.png").Texture,
        };
        frame.SetPatchMargin(StyleBox.Margin.All, 16);
        frame.SetContentMarginOverride(StyleBox.Margin.All, 16);
        var panel = new PanelContainer { PanelOverride = frame };
        panel.AddChild(page);
        return panel;
    }

    internal static void Open(DefaultWindow window, Vector2 size)
    {
        var available = IoCManager.Resolve<IUserInterfaceManager>().WindowRoot.Size - new Vector2(32);
        if (available.X > 0 && available.Y > 0)
        {
            window.MinSize = Vector2.Min(window.MinSize, available);
            size = Vector2.Min(size, available);
        }

        window.SetSize = size;
        window.OpenCentered();
    }
}
