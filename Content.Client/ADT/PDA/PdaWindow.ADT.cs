using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.PDA;

public partial class PdaWindow
{
    private const float VerticalBandInset = 220f;

    protected void SetAccentOverlays(List<PdaAccentOverlay> overlays)
    {
        var position = AccentV.GetPositionInParent() + 1;
        foreach (var overlay in overlays)
        {
            var band = CreateAccentBand(overlay);
            AddChild(band);
            band.SetPositionInParent(position++);
        }
    }

    private static BoxContainer CreateAccentBand(PdaAccentOverlay overlay)
    {
        var vertical = overlay.Axis == PdaAccentAxis.Vertical;
        var inset = overlay.BandInset ?? (vertical ? VerticalBandInset : 0f);
        var start = Math.Clamp(overlay.Start, 0f, 1f);
        var end = Math.Clamp(overlay.End, start, 1f);

        var band = new BoxContainer
        {
            Orientation = vertical
                ? BoxContainer.LayoutOrientation.Horizontal
                : BoxContainer.LayoutOrientation.Vertical,
            Margin = vertical
                ? new Thickness(inset, -1f, inset, -1f)
                : new Thickness(-1f, inset, -2f, inset),
            MouseFilter = MouseFilterMode.Ignore,
        };

        var stripe = new PanelContainer
        {
            PanelOverride = new StyleBoxFlat(overlay.Color),
        };

        AddAccentPart(band, new Control(), start);
        AddAccentPart(band, stripe, end - start);
        AddAccentPart(band, new Control(), 1f - end);
        return band;
    }

    private static void AddAccentPart(BoxContainer band, Control part, float ratio)
    {
        if (ratio <= 0f)
            return;

        part.HorizontalExpand = true;
        part.VerticalExpand = true;
        part.SizeFlagsStretchRatio = ratio;
        part.MouseFilter = MouseFilterMode.Ignore;
        band.AddChild(part);
    }
}
