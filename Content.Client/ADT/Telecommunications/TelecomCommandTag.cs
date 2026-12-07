using System.Numerics;
using System.Text;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.RichText;
using Robust.Shared.Utility;

namespace Content.Client.ADT.Telecommunications;

/// <summary>
/// Adds a half-pixel stroke in the glyph's own colour on top of the command bold face.
/// Font size is supplied by the radio wrapper, including its accessibility fallback size.
/// </summary>
public sealed class TelecomCommandTag : IMarkupTagHandler
{
    public string Name => "telecomcommand";

    public void PushDrawContext(MarkupNode node, MarkupDrawingContext context)
    {
        context.Font.Push(new CommandFont(context.Font.Peek()));
    }

    public void PopDrawContext(MarkupNode node, MarkupDrawingContext context)
    {
        context.Font.Pop();
    }

    private sealed class CommandFont(Font inner) : Font
    {
        private const float ExtraThickness = 0.5f;

        public override int GetAscent(float scale) => inner.GetAscent(scale);
        public override int GetHeight(float scale) => inner.GetHeight(scale);
        public override int GetDescent(float scale) => inner.GetDescent(scale);
        public override int GetLineHeight(float scale) => inner.GetLineHeight(scale);

        public override float DrawChar(DrawingHandleBase handle, Rune rune, Vector2 baseline,
            float scale, Color color, bool fallback = true)
        {
            inner.DrawCharOutline(handle, rune, baseline, scale, new TextOutline(ExtraThickness, color), fallback);
            return inner.DrawChar(handle, rune, baseline, scale, color, fallback);
        }

        public override float DrawCharOutline(DrawingHandleBase handle, Rune rune, Vector2 baseline,
            float scale, TextOutline outline, bool fallback = true) =>
            inner.DrawCharOutline(handle, rune, baseline, scale,
                outline with { Thickness = outline.Thickness + ExtraThickness }, fallback);

        public override CharMetrics? GetCharMetrics(Rune rune, float scale, bool fallback = true) =>
            inner.GetCharMetrics(rune, scale, fallback);
    }
}
