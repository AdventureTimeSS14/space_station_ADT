using System.Numerics;
using Content.Shared.ADT.Arena;
using Content.Shared.ADT.Arena.Components;
using Content.Shared.ADT.InconnuOS;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;

namespace Content.Client.ADT.InconnuOS.UI;

public static class OsArenaBootTimeline
{
    public const float PowerOn = 0.45f;
    public const float BarsStart = 0.7f;
    public const float BarDelay = 0.12f;
    public const float BarTime = 0.45f;
    public const float WordStart = 1.5f;
    public const float WordTime = 0.7f;
    public const float GlintStart = 2.4f;
    public const float LoadStart = 2.2f;
    public const float LoadEnd = 3.6f;
    public const float Reveal = 3.8f;
    public const float Total = 4.6f;
}

public sealed class OsArenaBootScreen : Control
{
    private const string Word = "ARENA";
    private const int GridColumns = 9;
    private const int GridRows = 10;
    private const int SunSlices = 28;

    private static readonly Color SkyTop = Color.FromHex("#05030f");
    private static readonly Color SkyBottom = Color.FromHex("#1d0b3a");
    private static readonly Color Neon = Color.FromHex("#d23cff");
    private static readonly Color NeonCold = Color.FromHex("#3fb6ff");
    private static readonly Color SunTop = Color.FromHex("#ffd25a");
    private static readonly Color SunBottom = Color.FromHex("#ff3d8b");

    private readonly OsContext _context;
    private readonly Vector2[] _quad = new Vector2[4];
    private readonly Font _word;
    private readonly Font _brand;
    private readonly Font _sub;

    private ADTOsBuiState? _state;

    public OsArenaBootScreen(OsContext context)
    {
        _context = context;
        MouseFilter = MouseFilterMode.Stop;

        _word = OsStyle.CreateBoldFont(context.Cache, 48);
        _brand = OsStyle.CreateBoldFont(context.Cache, 14);
        _sub = OsStyle.CreateFont(context.Cache, 12);
    }

    public void SetState(ADTOsBuiState state)
    {
        _state = state;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        if (_state == null)
            return;

        var time = (float) Math.Max(0, (_context.Timing.CurTime - _state.BootedAt).TotalSeconds);
        var fade = 1f - Math.Clamp((time - OsArenaBootTimeline.Reveal) / (OsArenaBootTimeline.Total - OsArenaBootTimeline.Reveal), 0f, 1f);
        var size = (Vector2) PixelSize;
        var scale = UIScale;

        handle.DrawRect(new UIBox2(Vector2.Zero, size), Color.Black.WithAlpha(fade));

        var power = OsDraw.EaseOutCubic(Math.Clamp(time / OsArenaBootTimeline.PowerOn, 0f, 1f));

        if (power < 1f)
        {
            DrawPowerOn(handle, size, power, scale);
            return;
        }

        var horizon = size.Y * 0.6f;

        DrawSky(handle, size, horizon, fade);
        DrawSun(handle, new Vector2(size.X / 2f, horizon), size.Y * 0.2f, time, fade);
        DrawGrid(handle, size, horizon, time, fade, scale);

        var center = new Vector2(size.X / 2f, size.Y * 0.36f);
        DrawBars(handle, center, time, fade, scale);
        DrawWord(handle, center, time, fade, scale);
        DrawLoading(handle, size, time, fade, scale);
        DrawScanlines(handle, size, fade, scale);
    }

    private static void DrawPowerOn(DrawingHandleScreen handle, Vector2 size, float power, float scale)
    {
        var width = size.X * power;
        var height = Math.Max(2f * scale, size.Y * 0.004f);
        var middle = size.Y / 2f;

        handle.DrawRect(new UIBox2(size.X / 2f - width / 2f, middle - height * 4f, size.X / 2f + width / 2f, middle + height * 4f), NeonCold.WithAlpha(0.15f * power));
        handle.DrawRect(new UIBox2(size.X / 2f - width / 2f, middle - height / 2f, size.X / 2f + width / 2f, middle + height / 2f), Color.White.WithAlpha(power));
    }

    private static void DrawSky(DrawingHandleScreen handle, Vector2 size, float horizon, float fade)
    {
        const int steps = 20;

        for (var i = 0; i < steps; i++)
        {
            var t = i / (float) (steps - 1);
            var y0 = horizon * i / steps;
            var y1 = horizon * (i + 1) / steps;
            handle.DrawRect(new UIBox2(0f, y0, size.X, y1 + 1f), OsStyle.Mix(SkyTop, SkyBottom, t).WithAlpha(fade));
        }

        handle.DrawRect(new UIBox2(0f, horizon, size.X, size.Y), SkyTop.WithAlpha(fade));
    }

    private static void DrawSun(DrawingHandleScreen handle, Vector2 anchor, float radius, float time, float fade)
    {
        var rise = OsDraw.EaseOutCubic(Math.Clamp((time - OsArenaBootTimeline.PowerOn) / 1.2f, 0f, 1f));
        var center = anchor + new Vector2(0f, radius * (1f - rise) * 0.6f);

        for (var i = 0; i < SunSlices; i++)
        {
            var t0 = i / (float) SunSlices;
            var t1 = (i + 1) / (float) SunSlices;
            var y0 = center.Y - radius + radius * t0;
            var y1 = center.Y - radius + radius * t1;

            if (y0 >= anchor.Y)
                break;

            if (t0 > 0.55f && i % 3 == 0)
                continue;

            var dy = radius - radius * (t0 + t1) / 2f;
            var half = MathF.Sqrt(Math.Max(0f, radius * radius - dy * dy));
            var color = OsStyle.Mix(SunTop, SunBottom, t0).WithAlpha(fade * rise);

            handle.DrawRect(new UIBox2(center.X - half, y0, center.X + half, Math.Min(y1, anchor.Y)), color);
        }
    }

    private static void DrawGrid(DrawingHandleScreen handle, Vector2 size, float horizon, float time, float fade, float scale)
    {
        var depth = size.Y - horizon;
        var center = size.X / 2f;
        var spread = size.X * 0.22f;
        var phase = time * 0.9f % 1f;

        handle.DrawRect(new UIBox2(0f, horizon - 1f * scale, size.X, horizon + 1f * scale), Neon.WithAlpha(0.9f * fade));
        handle.DrawRect(new UIBox2(0f, horizon - 6f * scale, size.X, horizon + 6f * scale), Neon.WithAlpha(0.12f * fade));

        for (var i = -GridColumns; i <= GridColumns; i++)
        {
            var top = new Vector2(center + i * spread * 0.06f, horizon);
            var bottom = new Vector2(center + i * spread, size.Y);
            handle.DrawLine(top, bottom, Neon.WithAlpha(0.55f * fade));
        }

        for (var k = 0; k < GridRows; k++)
        {
            var t = (k + phase) / GridRows;
            var y = horizon + depth * t * t;
            handle.DrawLine(new Vector2(0f, y), new Vector2(size.X, y), Neon.WithAlpha(t * 0.8f * fade));
        }
    }

    private void DrawBars(DrawingHandleScreen handle, Vector2 center, float time, float fade, float scale)
    {
        var width = 22f * scale;
        var height = 74f * scale;
        var slant = 26f * scale;
        var gap = 10f * scale;
        var total = ADTArenaTeams.All.Length * (width + gap) - gap + slant;
        var left = center.X - total / 2f;
        var top = center.Y - height - 18f * scale;

        for (var i = 0; i < ADTArenaTeams.All.Length; i++)
        {
            var local = (time - OsArenaBootTimeline.BarsStart - i * OsArenaBootTimeline.BarDelay) / OsArenaBootTimeline.BarTime;

            if (local <= 0f)
                continue;

            var t = OsDraw.EaseOutCubic(Math.Clamp(local, 0f, 1f));
            var x = left + i * (width + gap) + (1f - t) * (i % 2 == 0 ? -1f : 1f) * 400f * scale;
            var y = top + (1f - t) * (i % 2 == 0 ? -60f : 60f) * scale;
            var color = ADTArenaTeams.GetColor(ADTArenaTeams.All[i]);

            _quad[0] = new Vector2(x + slant, y);
            _quad[1] = new Vector2(x + slant + width, y);
            _quad[2] = new Vector2(x + width, y + height);
            _quad[3] = new Vector2(x, y + height);

            handle.DrawPrimitives(DrawPrimitiveTopology.TriangleFan, _quad, color.WithAlpha(t * fade));

            _quad[2] = new Vector2(x + width * 0.45f + slant * 0.55f, y + height * 0.45f);
            _quad[3] = new Vector2(x + slant * 0.55f, y + height * 0.45f);

            handle.DrawPrimitives(DrawPrimitiveTopology.TriangleFan, _quad, Color.White.WithAlpha(0.18f * t * fade));
        }

        var glint = (time - OsArenaBootTimeline.GlintStart) / 0.5f;

        if (glint is <= 0f or >= 1f)
            return;

        var gx = left - 30f * scale + (total + 60f * scale) * glint;
        _quad[0] = new Vector2(gx + slant, top);
        _quad[1] = new Vector2(gx + slant + 12f * scale, top);
        _quad[2] = new Vector2(gx + 12f * scale, top + height);
        _quad[3] = new Vector2(gx, top + height);

        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleFan, _quad, Color.White.WithAlpha((1f - glint) * 0.7f * fade));
    }

    private void DrawWord(DrawingHandleScreen handle, Vector2 center, float time, float fade, float scale)
    {
        var local = (time - OsArenaBootTimeline.WordStart) / OsArenaBootTimeline.WordTime;

        if (local <= 0f)
            return;

        var t = OsDraw.EaseOutCubic(Math.Clamp(local, 0f, 1f));
        var size = handle.GetDimensions(_word, Word, scale);
        var position = new Vector2(center.X - size.X / 2f, center.Y);
        var split = (1f - t) * 14f * scale;

        handle.DrawString(_word, position - new Vector2(split, 0f), Word, scale, NeonCold.WithAlpha(0.6f * t * fade));
        handle.DrawString(_word, position + new Vector2(split, 0f), Word, scale, Neon.WithAlpha(0.6f * t * fade));
        handle.DrawString(_word, position, Word, scale, Color.White.WithAlpha(t * fade));

        var brand = Loc.GetString("adt-arena-boot-brand");
        var brandSize = handle.GetDimensions(_brand, brand, scale);
        handle.DrawString(_brand, new Vector2(center.X - brandSize.X / 2f, position.Y - brandSize.Y - 2f * scale), brand, scale, Color.White.WithAlpha(0.7f * t * fade));

        var model = Loc.GetString("adt-arena-boot-model");
        var modelSize = handle.GetDimensions(_sub, model, scale);
        handle.DrawString(_sub, new Vector2(center.X - modelSize.X / 2f, position.Y + size.Y + 2f * scale), model, scale, SunTop.WithAlpha(0.8f * t * fade));
    }

    private void DrawLoading(DrawingHandleScreen handle, Vector2 size, float time, float fade, float scale)
    {
        var local = (time - OsArenaBootTimeline.LoadStart) / (OsArenaBootTimeline.LoadEnd - OsArenaBootTimeline.LoadStart);

        if (local <= 0f)
            return;

        var appear = Math.Clamp(local * 4f, 0f, 1f) * fade;
        var progress = OsDraw.EaseInOutSine(Math.Clamp(local, 0f, 1f));
        var width = Math.Min(320f * scale, size.X * 0.5f);
        var y = size.Y - 64f * scale;
        var bar = new UIBox2(size.X / 2f - width / 2f, y, size.X / 2f + width / 2f, y + 4f * scale);

        OsDraw.RoundedRect(handle, bar, 2f * scale, Color.White.WithAlpha(0.15f * appear));
        OsDraw.RoundedRect(handle, new UIBox2(bar.Left, bar.Top, bar.Left + bar.Width * progress, bar.Bottom), 2f * scale, Color.White.WithAlpha(0.9f * appear));

        _context.Entities.TryGetComponent<ADTArenaConsoleComponent>(_context.Owner, out var console);

        var pad = 26f * scale;
        var padGap = 12f * scale;
        var padsWidth = ADTArenaTeams.All.Length * (pad + padGap) - padGap;
        var x = size.X / 2f - padsWidth / 2f;
        var padY = y + 16f * scale;

        for (var i = 0; i < ADTArenaTeams.All.Length; i++)
        {
            var team = ADTArenaTeams.All[i];
            var lit = console != null && console.Pads.ContainsKey(team) && local > 0.25f + i * 0.15f;
            var color = ADTArenaTeams.GetColor(team);
            var box = new UIBox2(x, padY, x + pad, padY + 12f * scale);

            if (lit)
                OsDraw.RoundedRect(handle, OsDraw.Shrink(box, -3f * scale), 8f * scale, color.WithAlpha(0.25f * appear));

            OsDraw.RoundedRect(handle, box, 6f * scale, color.WithAlpha((lit ? 1f : 0.2f) * appear));

            x += pad + padGap;
        }
    }

    private static void DrawScanlines(DrawingHandleScreen handle, Vector2 size, float fade, float scale)
    {
        var step = Math.Max(3f, 3f * scale);

        for (var y = 0f; y < size.Y; y += step)
        {
            handle.DrawRect(new UIBox2(0f, y, size.X, y + 1f), Color.Black.WithAlpha(0.12f * fade));
        }
    }
}
