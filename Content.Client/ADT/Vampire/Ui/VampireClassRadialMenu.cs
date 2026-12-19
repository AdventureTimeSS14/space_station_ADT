using System.Numerics;
using Content.Shared.ADT.Vampire.Prototypes;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Input;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client.ADT.Vampire.Ui;

public sealed class VampireClassRadialMenu : Popup
{
    private const float OuterRadius = 190f;
    private const float InnerRadius = 92f;
    private const float RingMargin = 40f;
    private const float SectorGap = 0.045f;
    private const float HoverGrow = 16f;
    private const float HoverPush = 7f;
    private const float IconSize = 48f;
    private const float OpenDuration = 0.35f;
    private const int RimTicks = 72;
    private const int ArcSegments = 48;

    private readonly List<Entry> _entries = new();
    private readonly DrawVertexUV2DColor[] _sectorVertices = new DrawVertexUV2DColor[(ArcSegments + 1) * 2];
    private readonly Vector2[] _arcPoints = new Vector2[ArcSegments + 1];
    private readonly Font _titleFont;
    private readonly Font _bodyFont;
    private readonly Font _hintFont;

    private int? _hovered;
    private float _openProgress;
    private float _time;
    private Vector2 _mouse;

    public event Action<ProtoId<VampireClassPrototype>>? OnClassSelected;

    public VampireClassRadialMenu(IEnumerable<VampireClassPrototype> classes, SpriteSystem sprite, IResourceCache cache)
    {
        MouseFilter = MouseFilterMode.Stop;
        CloseOnClick = true;
        CloseOnEscape = true;

        foreach (var vampireClass in classes)
        {
            _entries.Add(new Entry(
                vampireClass.ID,
                Loc.GetString(vampireClass.Name),
                vampireClass.Description is { } description ? Loc.GetString(description) : string.Empty,
                vampireClass.Color,
                vampireClass.Icon is { } icon ? sprite.Frame0(icon) : null));
        }

        _titleFont = new VectorFont(cache.GetResource<FontResource>("/Fonts/NotoSans/NotoSans-Bold.ttf"), 15);
        _bodyFont = new VectorFont(cache.GetResource<FontResource>("/Fonts/NotoSans/NotoSans-Regular.ttf"), 11);
        _hintFont = new VectorFont(cache.GetResource<FontResource>("/Fonts/NotoSans/NotoSans-Italic.ttf"), 12);

        var diameter = (OuterRadius + RingMargin) * 2;
        SetSize = new Vector2(diameter, diameter);
    }

    public void OpenAtScreenPosition(Vector2 position)
    {
        var diameter = (OuterRadius + RingMargin) * 2;
        Open(UIBox2.FromDimensions(position - new Vector2(diameter, diameter) / 2, new Vector2(diameter, diameter)));
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        _time += args.DeltaSeconds;
        _openProgress = MathF.Min(1f, _openProgress + args.DeltaSeconds / OpenDuration);

        for (var i = 0; i < _entries.Count; i++)
        {
            var target = _hovered == i ? 1f : 0f;
            var entry = _entries[i];
            entry.Hover += (target - entry.Hover) * MathF.Min(1f, args.DeltaSeconds * 14f);
        }
    }

    protected override void MouseMove(GUIMouseMoveEventArgs args)
    {
        base.MouseMove(args);
        _mouse = args.RelativePosition;
        _hovered = GetSectorAt(_mouse);
    }

    protected override void MouseExited()
    {
        base.MouseExited();
        _hovered = null;
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);

        if (args.Function != EngineKeyFunctions.UIClick)
            return;

        args.Handle();

        if (GetSectorAt(args.RelativePosition) is not { } index)
        {
            Close();
            return;
        }

        OnClassSelected?.Invoke(_entries[index].Id);
        Close();
    }

    private int? GetSectorAt(Vector2 position)
    {
        if (_entries.Count == 0)
            return null;

        var offset = position - Size / 2;
        var distance = offset.Length();
        if (distance < InnerRadius || distance > OuterRadius + HoverGrow)
            return null;

        var angle = MathF.Atan2(offset.Y, offset.X) + MathF.PI / 2;
        angle = (angle % MathF.Tau + MathF.Tau) % MathF.Tau;
        return Math.Clamp((int) (angle / (MathF.Tau / _entries.Count)), 0, _entries.Count - 1);
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        if (_entries.Count == 0)
            return;

        var scale = UIScale;
        var open = EaseOutBack(_openProgress);
        var fade = MathF.Min(1f, _openProgress * 1.6f);
        var center = PixelSize / 2f;
        var spin = (1f - EaseOutCubic(_openProgress)) * -0.9f;
        var sweep = MathF.Tau / _entries.Count;

        var accent = _hovered is { } hoveredIndex ? _entries[hoveredIndex].Color : Color.FromHex("#8a0f1a");

        DrawBackdrop(handle, center, scale * open, fade, accent);

        for (var i = 0; i < _entries.Count; i++)
        {
            var entry = _entries[i];
            var start = -MathF.PI / 2 + i * sweep + SectorGap / 2 + spin;
            var end = start + sweep - SectorGap;
            var middle = (start + end) / 2;
            var push = new Vector2(MathF.Cos(middle), MathF.Sin(middle)) * HoverPush * entry.Hover * scale;
            var sectorCenter = center + push;

            var inner = InnerRadius * scale * open;
            var outer = (OuterRadius + HoverGrow * entry.Hover) * scale * open;

            if (entry.Hover > 0.01f)
            {
                var pulse = 0.5f + 0.5f * MathF.Sin(_time * 5f);
                for (var layer = 1; layer <= 3; layer++)
                {
                    var glowAlpha = (0.22f - layer * 0.05f) * entry.Hover * (0.75f + 0.25f * pulse) * fade;
                    DrawSector(handle, sectorCenter, outer, outer + layer * 5f * scale, start, end,
                        entry.Color.WithAlpha(glowAlpha), entry.Color.WithAlpha(0f));
                }
            }

            var innerColor = Darken(entry.Color, 0.28f + 0.12f * entry.Hover).WithAlpha(0.92f * fade);
            var outerColor = Color.InterpolateBetween(entry.Color, Color.White, 0.22f * entry.Hover).WithAlpha((0.82f + 0.18f * entry.Hover) * fade);
            DrawSector(handle, sectorCenter, inner, outer, start, end, innerColor, outerColor);

            var rim = Color.InterpolateBetween(entry.Color, Color.White, 0.45f).WithAlpha((0.55f + 0.45f * entry.Hover) * fade);
            DrawArc(handle, sectorCenter, outer, start, end, rim);
            DrawArc(handle, sectorCenter, inner + 1f, start, end, Darken(entry.Color, 0.5f).WithAlpha(0.8f * fade));

            if (entry.Icon is { } icon)
            {
                var iconRadius = (inner + outer) / 2;
                var iconCenter = sectorCenter + new Vector2(MathF.Cos(middle), MathF.Sin(middle)) * iconRadius;
                var bob = MathF.Sin(_time * 3f + i) * 1.5f * entry.Hover * scale;
                var size = IconSize * scale * open * (1f + 0.18f * entry.Hover);
                var shadowOffset = new Vector2(2f, 3f) * scale;
                var iconBox = UIBox2.FromDimensions(iconCenter - new Vector2(size, size) / 2 + new Vector2(0, bob), new Vector2(size, size));

                handle.DrawTextureRect(icon, iconBox.Translated(shadowOffset), Color.Black.WithAlpha(0.45f * fade));
                handle.DrawTextureRect(icon, iconBox, Color.White.WithAlpha(fade));
            }
        }

        DrawCenter(handle, center, scale * open, fade, accent);
    }

    private void DrawBackdrop(DrawingHandleScreen handle, Vector2 center, float scale, float fade, Color accent)
    {
        handle.DrawCircle(center, (OuterRadius + 10f) * scale, Color.Black.WithAlpha(0.35f * fade));

        var tickRadius = (OuterRadius + 26f) * scale;
        for (var i = 0; i < RimTicks; i++)
        {
            var angle = i * MathF.Tau / RimTicks + _time * 0.12f;
            var direction = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            var length = (i % 6 == 0 ? 9f : 4f) * scale;
            var alpha = (i % 6 == 0 ? 0.55f : 0.25f) * fade;
            handle.DrawLine(center + direction * tickRadius, center + direction * (tickRadius + length), accent.WithAlpha(alpha));
        }

        handle.DrawCircle(center, (OuterRadius + 22f) * scale, accent.WithAlpha(0.35f * fade), false);
    }

    private void DrawCenter(DrawingHandleScreen handle, Vector2 center, float scale, float fade, Color accent)
    {
        var radius = (InnerRadius - 8f) * scale;
        handle.DrawCircle(center, radius, Color.FromHex("#120608").WithAlpha(0.94f * fade));

        var pulse = 0.5f + 0.5f * MathF.Sin(_time * 2.4f);
        handle.DrawCircle(center, radius, accent.WithAlpha((0.55f + 0.3f * pulse) * fade), false);
        handle.DrawCircle(center, radius - 4f * scale, accent.WithAlpha(0.25f * fade), false);

        if (_openProgress < 0.6f)
            return;

        var textAlpha = MathF.Min(1f, (_openProgress - 0.6f) / 0.4f) * fade;
        var maxWidth = radius * 1.6f;

        if (_hovered is not { } index)
        {
            DrawCenteredLines(handle, center, _hintFont, Loc.GetString("vampire-class-menu-hint"), maxWidth,
                Color.FromHex("#c9a3a3").WithAlpha(textAlpha), 0f);
            return;
        }

        var entry = _entries[index];
        var titleHeight = _titleFont.GetLineHeight(UIScale);
        var bodyLines = WrapText(handle, _bodyFont, entry.Description, maxWidth);
        var bodyHeight = _bodyFont.GetLineHeight(UIScale) * bodyLines.Count;
        var top = center.Y - (titleHeight + 4f * UIScale + bodyHeight) / 2;

        var titleColor = Color.InterpolateBetween(entry.Color, Color.White, 0.35f).WithAlpha(textAlpha);
        var titleWidth = handle.GetDimensions(_titleFont, entry.Name, UIScale).X;
        handle.DrawString(_titleFont, new Vector2(center.X - titleWidth / 2, top), entry.Name, UIScale, titleColor);

        var y = top + titleHeight + 4f * UIScale;
        foreach (var line in bodyLines)
        {
            var width = handle.GetDimensions(_bodyFont, line, UIScale).X;
            handle.DrawString(_bodyFont, new Vector2(center.X - width / 2, y), line, UIScale, Color.FromHex("#e6d6d6").WithAlpha(textAlpha));
            y += _bodyFont.GetLineHeight(UIScale);
        }
    }

    private void DrawCenteredLines(DrawingHandleScreen handle, Vector2 center, Font font, string text, float maxWidth, Color color, float yOffset)
    {
        var lines = WrapText(handle, font, text, maxWidth);
        var lineHeight = font.GetLineHeight(UIScale);
        var y = center.Y - lineHeight * lines.Count / 2f + yOffset;

        foreach (var line in lines)
        {
            var width = handle.GetDimensions(font, line, UIScale).X;
            handle.DrawString(font, new Vector2(center.X - width / 2, y), line, UIScale, color);
            y += lineHeight;
        }
    }

    private List<string> WrapText(DrawingHandleScreen handle, Font font, string text, float maxWidth)
    {
        var lines = new List<string>();
        var current = string.Empty;

        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = current.Length == 0 ? word : current + " " + word;
            if (current.Length > 0 && handle.GetDimensions(font, candidate, UIScale).X > maxWidth)
            {
                lines.Add(current);
                current = word;
                continue;
            }

            current = candidate;
        }

        if (current.Length > 0)
            lines.Add(current);

        return lines;
    }

    private void DrawSector(DrawingHandleScreen handle, Vector2 center, float inner, float outer, float start, float end,
        Color innerColor, Color outerColor)
    {
        var vertices = _sectorVertices;
        var innerLinear = Color.FromSrgb(innerColor);
        var outerLinear = Color.FromSrgb(outerColor);
        var uv = new Vector2(0.5f, 0.5f);

        for (var i = 0; i <= ArcSegments; i++)
        {
            var angle = start + (end - start) * i / ArcSegments;
            var direction = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            vertices[i * 2] = new DrawVertexUV2DColor(center + direction * outer, uv, outerLinear);
            vertices[i * 2 + 1] = new DrawVertexUV2DColor(center + direction * inner, uv, innerLinear);
        }

        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleStrip, Texture.White, vertices);
    }

    private void DrawArc(DrawingHandleScreen handle, Vector2 center, float radius, float start, float end, Color color)
    {
        var points = _arcPoints;
        for (var i = 0; i <= ArcSegments; i++)
        {
            var angle = start + (end - start) * i / ArcSegments;
            points[i] = center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
        }

        handle.DrawPrimitives(DrawPrimitiveTopology.LineStrip, points, color);
    }

    private static Color Darken(Color color, float factor)
    {
        return new Color(color.R * factor, color.G * factor, color.B * factor, color.A);
    }

    private static float EaseOutCubic(float t)
    {
        return 1f - MathF.Pow(1f - t, 3f);
    }

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.4f;
        const float c3 = c1 + 1f;
        return 1f + c3 * MathF.Pow(t - 1f, 3f) + c1 * MathF.Pow(t - 1f, 2f);
    }

    private sealed class Entry(ProtoId<VampireClassPrototype> id, string name, string description, Color color, Texture? icon)
    {
        public readonly ProtoId<VampireClassPrototype> Id = id;
        public readonly string Name = name;
        public readonly string Description = description;
        public readonly Color Color = color;
        public readonly Texture? Icon = icon;
        public float Hover;
    }
}
