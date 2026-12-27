using System.Numerics;
using System.Text;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.ADT.Security.SecApartment;

public sealed class SecuritySquadName : Control
{
    private readonly Label _name = new() { ClipText = true, MouseFilter = MouseFilterMode.Pass };
    private readonly Label _star = new()
    {
        Text = "★",
        StyleClasses = { "LabelKeyText" },
        MouseFilter = MouseFilterMode.Pass,
        ToolTip = Loc.GetString("security-squads-commander-mark"),
        Visible = false,
    };
    private string _text = string.Empty;

    public SecuritySquadName()
    {
        AddChild(_name);
        AddChild(_star);
    }

    public string Text
    {
        get => _text;
        set
        {
            _text = value;
            _name.Text = value;
            _name.ToolTip = value;
            InvalidateMeasure();
        }
    }

    public bool Commander
    {
        get => _star.Visible;
        set => _star.Visible = value;
    }

    public Color? FontColorOverride
    {
        set => _name.FontColorOverride = value;
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        _name.Measure(availableSize);
        _star.Measure(availableSize);
        return new Vector2(0, Math.Max(_name.DesiredSize.Y, _star.DesiredSize.Y));
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        var gap = _star.Visible ? 4f : 0f;
        var starWidth = _star.Visible ? _star.DesiredSize.X : 0f;
        var available = Math.Max(0, finalSize.X - starWidth - gap);
        var font = _name.FontOverride ?? (_name.TryGetStyleProperty<Font>(Label.StylePropertyFont, out var styled)
            ? styled : UserInterfaceManager.ThemeDefaults.LabelFont);

        int Width(Rune rune) => font.GetCharMetrics(rune, UIScale)?.Advance ?? 0;

        var fullWidth = 0;
        foreach (var rune in _text.EnumerateRunes())
            fullWidth += Width(rune);

        var text = _text;
        var width = fullWidth / UIScale;
        if (width > available)
        {
            var ellipsis = new Rune('…');
            var limit = available * UIScale - Width(ellipsis);
            var builder = new StringBuilder();
            var used = 0;
            foreach (var rune in _text.EnumerateRunes())
            {
                var next = Width(rune);
                if (used + next > limit)
                    break;

                builder.Append(rune.ToString());
                used += next;
            }

            text = limit >= 0 ? builder.Append('…').ToString() : string.Empty;
            width = limit >= 0 ? (used + Width(ellipsis)) / UIScale : 0;
        }

        if (_name.Text != text)
            _name.Text = text;

        _name.Arrange(UIBox2.FromDimensions(Vector2.Zero, new Vector2(Math.Min(available, width + 1), finalSize.Y)));
        if (_star.Visible)
            _star.Arrange(UIBox2.FromDimensions(new Vector2(Math.Min(available, width + 1) + gap, 0),
                new Vector2(starWidth, finalSize.Y)));

        return finalSize;
    }
}
