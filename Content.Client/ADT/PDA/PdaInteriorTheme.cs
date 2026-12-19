using System.Numerics;
using Content.Client.UserInterface.Controls;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.ADT.PDA;

public readonly record struct PdaInteriorPalette(
    Color ScanLight,
    Color ScanDark,
    Color Chrome,
    Color NavInactive,
    Color NavActive,
    Color NavBorder,
    Color Fg,
    Color FgMuted,
    Color ItemBg,
    Color ItemHover,
    Color Divider,
    Color FooterFg,
    Color FooterStripe,
    Color PanelBg,
    Color ButtonBorder);

public static class PdaInteriorTheme
{
    /// <summary>
    /// Ink for text on the outer PDA plastic: white on dark frames, dark on light frames.
    /// </summary>
    public static Color ContrastingInk(Color surface)
    {
        return Color.ToHsv(surface).Z < 0.55f
            ? Color.White
            : Color.FromHex("#1A1A1A");
    }

    /// <summary>
    /// Builds a palette from the interface color. An explicit <paramref name="text"/> ink wins over <paramref name="literal"/>.
    /// </summary>
    public static PdaInteriorPalette FromSecondary(Color secondary, bool literal = false, Color? text = null)
    {
        if (text is { } ink)
            return Terminal(secondary, ink);

        var hsv = Color.ToHsv(secondary);
        var h = hsv.X;
        var s = Math.Clamp(Math.Max(hsv.Y, 0.12f), 0.12f, 0.90f);

        // An explicit bright interface color is painted as written in the prototype.
        if (literal && hsv.Z >= 0.50f && hsv.Y >= 0.75f)
            return Vivid(secondary, h, hsv.Y, hsv.Z);

        const float scanDarkV = 0.10f;
        const float scanLightV = 0.16f;

        return new PdaInteriorPalette(
            ScanLight: Color.FromHsv(new Vector4(h, s * 0.50f, scanLightV, 1f)),
            ScanDark: Color.FromHsv(new Vector4(h, s * 0.55f, scanDarkV, 1f)),
            Chrome: Color.FromHsv(new Vector4(h, s * 0.25f, 0.55f, 1f)),
            NavInactive: Color.FromHsv(new Vector4(h, s * 0.40f, 0.22f, 1f)),
            NavActive: Color.FromHsv(new Vector4(h, s * 0.40f, 0.30f, 1f)),
            NavBorder: Color.FromHsv(new Vector4(h, Math.Clamp(s * 0.55f, 0.25f, 0.70f), 0.72f, 1f)),
            Fg: Color.FromHsv(new Vector4(h, s * 0.15f, 0.95f, 1f)),
            FgMuted: Color.FromHsv(new Vector4(h, s * 0.20f, 0.55f, 1f)),
            ItemBg: Color.FromHsv(new Vector4(h, Math.Clamp(s * 0.45f, 0.18f, 0.65f), 0.28f, 1f)),
            ItemHover: Color.FromHsv(new Vector4(h, Math.Clamp(s * 0.75f, 0.35f, 0.85f), 0.48f, 1f)),
            Divider: Color.FromHsv(new Vector4(h, s * 0.40f, 0.30f, 1f)),
            FooterFg: Color.FromHsv(new Vector4(h, s * 0.15f, 0.96f, 1f)),
            FooterStripe: Color.FromHsv(new Vector4(h, Math.Clamp(s * 0.35f, 0.08f, 0.40f), 0.96f, 1f)),
            PanelBg: Color.FromHsv(new Vector4(h, s * 0.40f, 0.14f, 0.90f)),
            ButtonBorder: Color.FromHsv(new Vector4(h, Math.Clamp(s * 0.55f, 0.25f, 0.70f), 0.72f, 1f))
        );
    }

    private static PdaInteriorPalette Vivid(Color source, float h, float s, float v)
    {
        var ink = Color.FromHex("#10140A");
        var scanDark = Color.FromHsv(new Vector4(h, s, v * 0.86f, 1f));
        var line = Color.FromHsv(new Vector4(h, s, Math.Clamp(v * 0.55f, 0.28f, 0.70f), 1f));

        return new PdaInteriorPalette(
            ScanLight: source,
            ScanDark: scanDark,
            Chrome: source,
            NavInactive: scanDark,
            NavActive: source,
            NavBorder: line,
            Fg: ink,
            FgMuted: Color.FromHsv(new Vector4(h, s, 0.28f, 1f)),
            ItemBg: scanDark,
            ItemHover: source,
            Divider: line,
            FooterFg: ink,
            FooterStripe: source,
            PanelBg: source.WithAlpha(0.92f),
            ButtonBorder: line);
    }

    /// Dark screen in the interface color, phosphor text in the given ink.
    private static PdaInteriorPalette Terminal(Color screen, Color ink)
    {
        var bg = Color.ToHsv(screen);
        var fg = Color.ToHsv(ink);
        var scanLight = Color.FromHsv(new Vector4(bg.X, bg.Y, Math.Clamp(bg.Z + 0.045f, 0.06f, 0.22f), 1f));
        var nav = Color.FromHsv(new Vector4(bg.X, bg.Y, Math.Clamp(bg.Z + 0.03f, 0.05f, 0.18f), 1f));
        var muted = Color.FromHsv(new Vector4(fg.X, fg.Y, Math.Clamp(fg.Z * 0.55f, 0.35f, 0.75f), 1f));
        var line = Color.FromHsv(new Vector4(fg.X, Math.Clamp(fg.Y, 0.45f, 0.95f), Math.Clamp(fg.Z * 0.32f, 0.20f, 0.42f), 1f));

        return new PdaInteriorPalette(
            ScanLight: scanLight,
            ScanDark: screen,
            Chrome: line,
            NavInactive: screen,
            NavActive: nav,
            NavBorder: line,
            Fg: ink,
            FgMuted: muted,
            ItemBg: screen,
            ItemHover: nav,
            Divider: line,
            FooterFg: ink,
            FooterStripe: line,
            PanelBg: screen.WithAlpha(0.94f),
            ButtonBorder: line);
    }

    /// <summary>
    /// Recursively restyles <paramref name="root"/> and its children. It does not only recolor the root.
    /// </summary>
    public static void ApplyTo(Control root, in PdaInteriorPalette palette)
    {
        ApplyRecursive(root, palette);
    }

    private static void ApplyRecursive(Control control, in PdaInteriorPalette palette)
    {
        switch (control)
        {
            case PanelContainer panel:
                ThemePanel(panel, palette);
                break;
            case Label label when !OwnedByButton(label):
                ThemeLabel(label, palette);
                break;
            case RichTextLabel rich:
                if (rich.ModulateSelfOverride is { } mod && IsDark(mod))
                    rich.ModulateSelfOverride = null;
                break;
            case Button button:
                ThemeButton(button, palette);
                break;
            case LineEdit lineEdit:
                ThemeLineEdit(lineEdit, palette);
                break;
            case StripeBack stripe:
                stripe.ModulateSelfOverride = palette.FooterStripe;
                break;
            case TextureButton textureButton:
                textureButton.ModulateSelfOverride = palette.Fg;
                break;
        }

        foreach (var child in control.Children)
            ApplyRecursive(child, palette);
    }

    private static void ThemePanel(PanelContainer panel, in PdaInteriorPalette palette)
    {
        if (panel.HasStyleClass("BackgroundDark"))
        {
            panel.PanelOverride = new StyleBoxFlat(palette.PanelBg);
            return;
        }

        if (panel.PanelOverride is StyleBoxFlat flat && flat.BackgroundColor.A > 0.2f)
        {
            var hsv = Color.ToHsv(flat.BackgroundColor);
            if (hsv.Y > 0.55f && flat.BackgroundColor.A > 0.9f && !float.IsNaN(panel.SetWidth) && panel.SetWidth <= 12)
                return;

            if (!IsDark(flat.BackgroundColor) && !IsLight(flat.BackgroundColor))
                return;

            panel.PanelOverride = new StyleBoxFlat(flat)
            {
                BackgroundColor = palette.ItemBg,
                BorderColor = flat.BorderColor.A > 0 ? palette.ButtonBorder : Color.Transparent,
            };
        }
    }

    private static bool OwnedByButton(Control control)
    {
        for (var parent = control.Parent; parent != null; parent = parent.Parent)
        {
            if (parent is Button or ListContainerButton)
                return true;
        }

        return false;
    }

    private static void ThemeLabel(Label label, in PdaInteriorPalette palette)
    {
        if (label.FontColorOverride is not { } current || IsDark(current) || current == Color.Black)
            label.FontColorOverride = palette.Fg;
        else if (IsDarkGray(current))
            label.FontColorOverride = palette.FgMuted;
    }

    private sealed class ThemedButton
    {
        public Color Background;
        public Color Hover;
        public Color Pressed;
        public Color Border;
        public Color Foreground;
        public bool Hovered;
        public bool Down;
    }

    private static readonly Dictionary<Button, ThemedButton> ButtonThemes = new();

    private static void ThemeButton(Button button, in PdaInteriorPalette palette)
    {
        if (ButtonThemes.Count > 64)
        {
            List<Button>? stale = null;
            foreach (var (existing, _) in ButtonThemes)
            {
                if (!existing.Disposed)
                    continue;

                stale ??= new List<Button>();
                stale.Add(existing);
            }

            if (stale != null)
            {
                foreach (var existing in stale)
                    ButtonThemes.Remove(existing);
            }
        }

        if (!ButtonThemes.TryGetValue(button, out var theme))
        {
            theme = new ThemedButton();
            ButtonThemes.Add(button, theme);
            button.OnMouseEntered += _ =>
            {
                theme.Hovered = true;
                PaintThemedButton(button, theme);
            };
            button.OnMouseExited += _ =>
            {
                theme.Hovered = false;
                theme.Down = false;
                PaintThemedButton(button, theme);
            };
            button.OnButtonDown += _ =>
            {
                theme.Down = true;
                PaintThemedButton(button, theme);
            };
            button.OnButtonUp += _ =>
            {
                theme.Down = false;
                PaintThemedButton(button, theme);
            };
            button.OnToggled += _ => PaintThemedButton(button, theme);
        }

        theme.Background = palette.ItemBg;
        theme.Hover = Color.InterpolateBetween(palette.ItemBg, palette.ItemHover, 0.28f);
        theme.Pressed = Color.InterpolateBetween(palette.ItemBg, palette.ItemHover, 0.45f);
        theme.Border = palette.ButtonBorder;
        theme.Foreground = palette.Fg;
        PaintThemedButton(button, theme);
    }

    private static void PaintThemedButton(Button button, ThemedButton theme)
    {
        var marked = theme.Down || button.Pressed;
        var box = new StyleBoxFlat
        {
            BackgroundColor = marked ? theme.Pressed : theme.Hovered ? theme.Hover : theme.Background,
            BorderColor = marked || theme.Hovered ? theme.Foreground : theme.Border,
            BorderThickness = new Thickness(1),
        };
        box.SetContentMarginOverride(StyleBox.Margin.Horizontal, 8);
        box.SetContentMarginOverride(StyleBox.Margin.Vertical, 4);
        button.StyleBoxOverride = box;
        button.ModulateSelfOverride = Color.White;
        button.Label.FontColorOverride = theme.Foreground;
    }

    private static void ThemeLineEdit(LineEdit lineEdit, in PdaInteriorPalette palette)
    {
        var box = new StyleBoxFlat
        {
            BackgroundColor = palette.ItemHover,
            BorderColor = palette.ButtonBorder,
            BorderThickness = new Thickness(1),
        };
        box.SetContentMarginOverride(StyleBox.Margin.All, 4);
        lineEdit.StyleBoxOverride = box;
    }

    private static bool IsLight(Color color)
    {
        var hsv = Color.ToHsv(color);
        return hsv.Z >= 0.75f;
    }

    private static bool IsDark(Color color)
    {
        var hsv = Color.ToHsv(color);
        return hsv.Z <= 0.35f;
    }

    private static bool IsDarkGray(Color color)
    {
        var hsv = Color.ToHsv(color);
        return hsv.Z is >= 0.25f and <= 0.55f && hsv.Y < 0.25f;
    }
}
