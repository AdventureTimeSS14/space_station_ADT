using System.Numerics;
using Content.Client.ADT.Arena;
using Content.Shared.ADT.Arena.Components;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;

namespace Content.Client.ADT.InconnuOS.UI;

public sealed class OsArenaRtaView : Control
{
    private static readonly string[] ErrorLines =
    {
        "adt-arena-rta-error-1",
        "adt-arena-rta-error-2",
        "adt-arena-rta-error-3",
    };

    private static readonly string[] StackLines =
    {
        "adt-arena-rta-stack-1",
        "adt-arena-rta-stack-2",
        "adt-arena-rta-stack-3",
        "adt-arena-rta-stack-4",
    };

    private readonly OsContext _context;
    private readonly ADTArenaRtaSystem _rta;
    private readonly Font _font;
    private readonly Font _bold;
    private readonly Font _caption;

    public OsArenaRtaView(OsContext context)
    {
        _context = context;
        _rta = context.Entities.System<ADTArenaRtaSystem>();
        _font = OsStyle.CreateFont(context.Cache, 12);
        _bold = OsStyle.CreateBoldFont(context.Cache, 13);
        _caption = OsStyle.CreateBoldFont(context.Cache, 22);

        HorizontalExpand = true;
        VerticalExpand = true;
        MouseFilter = MouseFilterMode.Stop;
    }

    public bool Playing => _context.Entities.TryGetComponent<ADTArenaRtaComponent>(_context.Owner, out var state) && _rta.IsPlayer(state);

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        var size = (Vector2) PixelSize;
        handle.DrawRect(new UIBox2(Vector2.Zero, size), Color.Black);

        if (!_context.Entities.TryGetComponent<ADTArenaRtaComponent>(_context.Owner, out var state))
            return;

        var scale = UIScale;
        var time = _rta.Elapsed(state);
        var intro = (float) state.IntroTime.TotalSeconds;
        var total = intro + (float) state.ErrorTime.TotalSeconds;

        var width = size.X;
        var height = width * 9f / 16f;

        if (height > size.Y)
        {
            height = size.Y;
            width = height * 16f / 9f;
        }

        var shake = Vector2.Zero;

        if (time >= intro && time < intro + 0.4f)
            shake = new Vector2(MathF.Sin(time * 90f), MathF.Cos(time * 70f)) * 6f * scale;

        var origin = (size - new Vector2(width, height)) / 2f + shake;
        var screen = UIBox2.FromDimensions(origin, new Vector2(width, height));

        if (_rta.GetTexture((_context.Owner, state)) is { } texture)
            handle.DrawTextureRect(texture, screen);

        if (time < intro)
        {
            DrawPlayer(handle, screen, time, intro, scale);
            return;
        }

        DrawError(handle, size, time, total, scale);
    }

    private void DrawPlayer(DrawingHandleScreen handle, UIBox2 screen, float time, float intro, float scale)
    {
        if (time < ADTArenaRtaRenderer.BlackTime)
            DrawCentered(handle, _bold, Loc.GetString("adt-arena-rta-presents"), screen.Center, scale, Color.White);

        var caption = time switch
        {
            >= 2.2f and < ADTArenaRtaRenderer.BufferStart => "adt-arena-rta-caption-1",
            >= ADTArenaRtaRenderer.ShuttleStart + 0.5f and < ADTArenaRtaRenderer.LogoStart => "adt-arena-rta-caption-2",
            _ when time >= ADTArenaRtaRenderer.LogoStart + 1f && time < intro - ADTArenaRtaRenderer.GlitchTime => "adt-arena-rta-caption-3",
            _ => null,
        };

        if (caption != null)
        {
            var jitter = new Vector2(MathF.Floor(time * 9f) % 3f - 1f, MathF.Floor(time * 7f) % 2f) * scale;
            var position = new Vector2(screen.Center.X, screen.Bottom - screen.Height * 0.17f) + jitter;
            DrawCentered(handle, _caption, Loc.GetString(caption), position, scale, Color.FromHex("#f2e6b0"));
        }

        if (time >= ADTArenaRtaRenderer.BufferStart && time < ADTArenaRtaRenderer.BufferEnd)
            DrawSpinner(handle, screen.Center, time, scale);

        var badge = Loc.GetString("adt-arena-rta-quality");
        var badgeSize = handle.GetDimensions(_bold, badge, scale);
        var badgeBox = UIBox2.FromDimensions(new Vector2(screen.Right - badgeSize.X - 18f * scale, screen.Top + 10f * scale), badgeSize + new Vector2(8f, 4f) * scale);
        handle.DrawRect(badgeBox, Color.Black.WithAlpha(0.6f));
        handle.DrawString(_bold, badgeBox.TopLeft + new Vector2(4f, 2f) * scale, badge, scale, Color.FromHex("#ff5b5b"));

        var bar = new UIBox2(screen.Left + 12f * scale, screen.Bottom - 26f * scale, screen.Right - 12f * scale, screen.Bottom - 22f * scale);
        var progress = Math.Clamp(time / intro, 0f, 1f);
        handle.DrawRect(bar, Color.White.WithAlpha(0.25f));
        handle.DrawRect(new UIBox2(bar.Left, bar.Top, bar.Left + bar.Width * progress, bar.Bottom), Color.FromHex("#e0303a"));

        var file = Loc.GetString("adt-arena-rta-file");
        handle.DrawString(_font, new Vector2(bar.Left, bar.Bottom + 3f * scale), file, scale, Color.White.WithAlpha(0.7f));
    }

    private static void DrawSpinner(DrawingHandleScreen handle, Vector2 center, float time, float scale)
    {
        for (var i = 0; i < 8; i++)
        {
            var angle = i / 8f * MathF.Tau + time * 6f;
            var point = center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 22f * scale;
            var alpha = 0.2f + 0.8f * i / 8f;
            handle.DrawCircle(point, 4f * scale, Color.White.WithAlpha(alpha));
        }
    }

    private void DrawError(DrawingHandleScreen handle, Vector2 size, float time, float total, float scale)
    {
        var seconds = Math.Max(0, (int) MathF.Ceiling(total - time));
        var head = Loc.GetString("adt-arena-rta-error-head");
        var stack = Loc.GetString("adt-arena-rta-stack");
        var countdown = Loc.GetString("adt-arena-rta-shutdown", ("seconds", seconds));

        var errors = new string[ErrorLines.Length];

        for (var i = 0; i < errors.Length; i++)
        {
            errors[i] = Loc.GetString(ErrorLines[i]);
        }

        var calls = new string[StackLines.Length];

        for (var i = 0; i < calls.Length; i++)
        {
            calls[i] = Loc.GetString(StackLines[i]);
        }

        var textWidth = handle.GetDimensions(_bold, head, 1f).X;
        textWidth = Math.Max(textWidth, handle.GetDimensions(_font, countdown, 1f).X);

        foreach (var line in errors)
        {
            textWidth = Math.Max(textWidth, handle.GetDimensions(_font, line, 1f).X);
        }

        foreach (var line in calls)
        {
            textWidth = Math.Max(textWidth, handle.GetDimensions(_font, line, 1f).X + 14f);
        }

        const float iconArea = 64f;
        const float padding = 20f;
        var desired = (iconArea + textWidth + padding) * scale;
        var available = size.X - 40f * scale;
        var text = desired > available ? scale * available / desired : scale;

        var lineHeight = 18f * text;
        var titleHeight = 24f * scale;
        var buttonHeight = 26f * scale;
        var bodyHeight = lineHeight * (1.6f + errors.Length + 0.5f + 1f + calls.Length + 0.6f + 1f);
        var windowSize = new Vector2(Math.Min(desired, available), 3f * scale + titleHeight + 12f * scale + bodyHeight + buttonHeight + 14f * scale);
        var window = UIBox2.FromDimensions((size - windowSize) / 2f, windowSize);

        handle.DrawRect(new UIBox2(window.TopLeft + new Vector2(5f, 5f) * scale, window.BottomRight + new Vector2(5f, 5f) * scale), Color.Black.WithAlpha(0.5f));
        handle.DrawRect(window, Color.FromHex("#c8c8c8"));
        handle.DrawRect(window, Color.FromHex("#f4f4f4"), false);

        var title = new UIBox2(window.Left + 3f * scale, window.Top + 3f * scale, window.Right - 3f * scale, window.Top + 3f * scale + titleHeight);
        handle.DrawRect(title, Color.FromHex("#0a246a"));
        handle.DrawString(_bold, title.TopLeft + new Vector2(6f, 4f) * scale, Loc.GetString("adt-arena-rta-error-title"), scale, Color.White);

        var close = UIBox2.FromDimensions(new Vector2(title.Right - 20f * scale, title.Top + 4f * scale), new Vector2(16f, 16f) * scale);
        handle.DrawRect(close, Color.FromHex("#c8c8c8"));
        DrawCentered(handle, _bold, "x", close.Center, scale, Color.Black, false);

        var iconCenter = new Vector2(window.Left + iconArea / 2f * text, title.Bottom + 30f * text);
        handle.DrawCircle(iconCenter, 17f * text, Color.FromHex("#d01818"));
        DrawCentered(handle, _caption, "x", iconCenter, text, Color.White, false);

        var cursor = new Vector2(window.Left + iconArea * text, title.Bottom + 12f * scale);
        handle.DrawString(_bold, cursor, head, text, Color.Black);
        cursor.Y += lineHeight * 1.6f;

        foreach (var line in errors)
        {
            handle.DrawString(_font, cursor, line, text, Color.Black);
            cursor.Y += lineHeight;
        }

        cursor.Y += lineHeight * 0.5f;
        handle.DrawString(_bold, cursor, stack, text, Color.FromHex("#303030"));
        cursor.Y += lineHeight;

        foreach (var line in calls)
        {
            handle.DrawString(_font, cursor + new Vector2(14f * text, 0f), line, text, Color.FromHex("#404040"));
            cursor.Y += lineHeight;
        }

        cursor.Y += lineHeight * 0.6f;
        handle.DrawString(_font, cursor, countdown, text, Color.FromHex("#a01010"));

        var button = UIBox2.FromDimensions(new Vector2(window.Right - 96f * scale, window.Bottom - buttonHeight - 10f * scale), new Vector2(80f * scale, buttonHeight));
        handle.DrawRect(button, Color.FromHex("#d8d8d8"));
        handle.DrawRect(button, Color.FromHex("#404040"), false);
        DrawCentered(handle, _bold, Loc.GetString("adt-arena-rta-ok"), button.Center, scale, Color.Black, false);
    }

    private static void DrawCentered(DrawingHandleScreen handle, Font font, string text, Vector2 center, float scale, Color color, bool plate = true)
    {
        var dimensions = handle.GetDimensions(font, text, scale);
        var position = center - dimensions / 2f;

        if (plate)
            handle.DrawRect(new UIBox2(position - new Vector2(8f, 4f) * scale, position + dimensions + new Vector2(8f, 4f) * scale), Color.Black.WithAlpha(0.55f));

        handle.DrawString(font, position, text, scale, color);
    }
}
