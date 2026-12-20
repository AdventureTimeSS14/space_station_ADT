using Content.Client.Resources;
using Content.Shared.ADT.Casino;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using System.Numerics;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Input;
using Robust.Shared.Maths;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Client.ADT.Casino;

public static class SlotMachineUiColors
{
    public static readonly Color PanelBg = Color.FromHex("#14142e");
    public static readonly Color PanelBorder = Color.FromHex("#333333");
    public static readonly Color ReelBg = Color.FromHex("#0a0a1a");
    public static readonly Color ReelBorder = Color.FromHex("#444444");
    public static readonly Color Gold = Color.FromHex("#ffd700");
    public static readonly Color GoldDark = Color.FromHex("#1a0a00");
    public static readonly Color GoldBorder = Color.FromHex("#daa520");
    public static readonly Color GreenWin = Color.FromHex("#00ff88");
    public static readonly Color BlueText = Color.FromHex("#88ccff");
    public static readonly Color PinkBonus = Color.FromHex("#ff6eff");
    public static readonly Color OrangeHot = Color.FromHex("#ffaa33");
    public static readonly Color GreyLose = Color.FromHex("#888888");
    public static readonly Color GreyText = Color.FromHex("#bbbbbb");

    public static readonly Color LineRed = Color.FromHex("#ff4444");
    public static readonly Color LineBlue = Color.FromHex("#4488ff");
    public static readonly Color LineGreen = Color.FromHex("#00ff88");
    public static readonly Color LinePink = Color.FromHex("#ff6eff");
    public static readonly Color[] LineColors = { Gold, LineRed, LineBlue, LineGreen, LinePink };

    public static readonly Color[] ConfettiColors =
    {
        Color.FromHex("#ffd700"),
        Color.FromHex("#ff6eff"),
        Color.FromHex("#00ff88"),
        Color.FromHex("#ff4444"),
        Color.FromHex("#4488ff"),
    };
}

public sealed class SlotMachineFonts
{
    private const string Regular = "/Fonts/NotoSans/NotoSans-Regular.ttf";
    private const string Bold = "/Fonts/NotoSans/NotoSans-Bold.ttf";
    private const string Italic = "/Fonts/NotoSans/NotoSans-Italic.ttf";

    private readonly IResourceCache _res;
    private readonly Dictionary<(int Size, bool Bold), Font> _cache = new();


    public SlotMachineFonts(IResourceCache res)
    {
        _res = res;
    }

    public Font Get(int size, bool bold = false)
    {
        var key = (size, bold);
        if (_cache.TryGetValue(key, out var font))
            return font;

        font = _res.GetFont(bold ? Bold : Regular, size);
        _cache[key] = font;
        return font;
    }

    public Font ItalicFont(int size) => _res.GetFont(Italic, size);
}

public sealed class ReelsControl : Control
{
    private const int PadX = 8;
    private const int PadY = 8;
    private const int ReelW = 68;
    private const int Gap = 6;
    private const int CellH = 68;
    private const int IconSize = 60;
    private const int Rows = 3;
    private const float ScrollSpeed = 260f;
    private const int LandingWindows = 2;

    public string[][] Reels = Array.Empty<string[]>();
    public bool[] Stopped = Array.Empty<bool>();
    public bool Working;
    public int WinningLine;
    public Dictionary<string, Texture> Symbols = new();
    public float Time;

    private readonly float[] _scroll = new float[5];
    private readonly List<string>?[] _landStrip = new List<string>?[5];
    private readonly float[] _landFrom = new float[5];
    private readonly float[] _landLen = new float[5];
    private readonly float[] _landDur = new float[5];
    private readonly float[] _landT = new float[5];
    private readonly bool[] _wasStopped = new bool[5];
    private readonly bool[] _wasWorking = new bool[5];
    private float _rampT = 1f;

    public bool AllLanded
    {
        get
        {
            for (var i = 0; i < 5; i++)
            {
                if (_landStrip[i] != null && _landT[i] < 1f)
                    return false;
            }
            return true;
        }
    }

    public ReelsControl()
    {
        HorizontalExpand = true;
        MinSize = new Vector2(5 * ReelW + 4 * Gap + 2 * PadX, Rows * CellH + 2 * PadY);
        for (var i = 0; i < _wasStopped.Length; i++)
            _wasStopped[i] = true;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        var dt = args.DeltaSeconds;
        for (var i = 0; i < 5; i++)
        {
            var stopped = !Working || (Stopped.Length > i && Stopped[i]);

            if (stopped && !_wasStopped[i] && Reels.Length > i && Reels[i]!.Length == Rows)
            {
                var step = (int)MathF.Floor(_scroll[i] / CellH);
                var land = new List<string>(3 + LandingWindows * 3 + 3);
                for (var j = step - 1; j < step + LandingWindows * 3; j++)
                    land.Add(SymbolAt(j));
                land.AddRange(Reels[i]);
                land.Add(SymbolAt(step + LandingWindows * 3));
                land.Add(SymbolAt(step + LandingWindows * 3 + 1));
                _landStrip[i] = land;
                _landFrom[i] = _scroll[i] - step * CellH;
                _landLen[i] = LandingWindows * 3 * CellH - _landFrom[i];

                _landDur[i] = 2f * _landLen[i] / ScrollSpeed;
                _landT[i] = 0f;
            }
            _wasStopped[i] = stopped;

            if (!stopped)
            {
                if (!_wasWorking[i])
                    _rampT = 0f;
                _rampT = MathF.Min(1f, _rampT + dt / 0.5f);
                _scroll[i] += ScrollSpeed * _rampT * _rampT * dt;
            }
            else if (_landStrip[i] != null && _landT[i] < 1f)
            {
                _landT[i] = MathF.Min(1f, _landT[i] + dt / _landDur[i]);
            }
            _wasWorking[i] = !stopped;
        }
    }

    private static string SymbolAt(int cell)
    {
        var ids = SlotMachineCasinoComponent.SymbolIds;
        return ids[((-cell) % ids.Length + ids.Length) % ids.Length];
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        var scale = UIScale;
        var paddingX = PadX * scale;
        var paddingY = PadY * scale;
        var gap = Gap * scale;
        var cellHeight = CellH * scale;
        var reelsWidth = PixelSize.X - 2 * paddingX;
        var reelWidth = (reelsWidth - 4 * gap) / 5f;
        var iconSize = MathF.Min(IconSize * scale, reelWidth - 8 * scale);

        for (var i = 0; i < 5; i++)
        {
            var x = paddingX + i * (reelWidth + gap);
            var reelWindow = UIBox2.FromDimensions(x, paddingY, reelWidth, Rows * cellHeight);
            handle.DrawRect(reelWindow, SlotMachineUiColors.ReelBg);
            DrawBorder(handle, reelWindow, SlotMachineUiColors.ReelBorder, scale);

            var stopped = !Working || (Stopped.Length > i && Stopped[i]);
            var land = _landStrip[i];

            if (!stopped)
            {
                var pixelOffset = _scroll[i] % CellH * scale;
                var step = (int)MathF.Floor(_scroll[i] / CellH);
                for (var r = -1; r <= Rows; r++)
                {
                    var sym = Symbols.GetValueOrDefault(SymbolAt(step + r));
                    var iconW = sym != null ? iconSize * sym.Width / (float) sym.Height : iconSize;
                    var pos = new Vector2(x + (reelWidth - iconW) / 2f, paddingY + r * cellHeight - pixelOffset + (cellHeight - iconSize) / 2f);
                    if (sym != null)
                        DrawClipped(handle, sym, pos, reelWindow, iconSize);
                    else
                        DrawPlaceholder(handle, pos, reelWindow, iconSize);
                }
            }
            else if (land != null && _landT[i] < 1f)
            {
                var u = _landT[i];
                var offset = (_landFrom[i] + _landLen[i] * (2f * u - u * u)) * scale;
                for (var k = 0; k < land.Count; k++)
                {
                    var sym = Symbols.GetValueOrDefault(land[k]);
                    var iconW = sym != null ? iconSize * sym.Width / (float) sym.Height : iconSize;
                    var pos = new Vector2(x + (reelWidth - iconW) / 2f, paddingY + (k - 1) * cellHeight - offset + (cellHeight - iconSize) / 2f);
                    if (sym != null)
                        DrawClipped(handle, sym, pos, reelWindow, iconSize);
                    else
                        DrawPlaceholder(handle, pos, reelWindow, iconSize);
                }
            }
            else if (Reels.Length > i && Reels[i]!.Length == Rows)
            {
                for (var r = 0; r < Rows; r++)
                {
                    var sym = Symbols.GetValueOrDefault(Reels[i][r]);
                    var iconW = sym != null ? iconSize * sym.Width / (float) sym.Height : iconSize;
                    var pos = new Vector2(x + (reelWidth - iconW) / 2f, paddingY + r * cellHeight + (cellHeight - iconSize) / 2f);
                    if (sym != null)
                        DrawClipped(handle, sym, pos, reelWindow, iconSize);
                    else
                        DrawPlaceholder(handle, pos, reelWindow, iconSize);
                }

                handle.DrawRect(UIBox2.FromDimensions(x + scale, paddingY + cellHeight, reelWidth - 2 * scale, cellHeight), SlotMachineUiColors.Gold.WithAlpha(0.1f));
            }
        }

        var lineY = paddingY + Rows * cellHeight / 2f;
        handle.DrawRect(UIBox2.FromDimensions(paddingX, lineY - scale, reelsWidth, 2 * scale), SlotMachineUiColors.Gold.WithAlpha(0.4f));

        if (!Working && WinningLine > 0 && WinningLine <= SlotMachineCasinoComponent.Paylines.Length && Reels.Length == 5)
        {
            var color = SlotMachineUiColors.LineColors[WinningLine - 1];
            var pulse = 0.55f + 0.35f * MathF.Sin(Time * 5f);
            var payline = SlotMachineCasinoComponent.Paylines[WinningLine - 1];
            Vector2? prev = null;
            for (var col = 0; col < 5; col++)
            {
                var point = new Vector2(
                    paddingX + col * (reelWidth + gap) + reelWidth / 2f,
                    paddingY + payline[col] * cellHeight + cellHeight / 2f);
                if (prev != null)
                    DrawThickLine(handle, prev.Value, point, color * new Color(1, 1, 1, pulse), scale);
                prev = point;
            }
        }
    }

    private static void DrawPlaceholder(DrawingHandleScreen handle, Vector2 pos, UIBox2 clip, float iconSize)
    {
        var dest = UIBox2.FromDimensions(pos.X, pos.Y, iconSize, iconSize);
        var left = MathF.Max(dest.Left, clip.Left);
        var top = MathF.Max(dest.Top, clip.Top);
        var right = MathF.Min(dest.Right, clip.Right);
        var bottom = MathF.Min(dest.Bottom, clip.Bottom);
        if (right <= left || bottom <= top)
            return;
        var inter = new UIBox2(left, top, right, bottom);
        handle.DrawRect(inter, Color.FromHex("#301030"));
        handle.DrawRect(UIBox2.FromDimensions(inter.Left, inter.Top, inter.Width, 1), Color.FromHex("#804080"));
        handle.DrawRect(UIBox2.FromDimensions(inter.Left, inter.Bottom - 1, inter.Width, 1), Color.FromHex("#804080"));
        handle.DrawRect(UIBox2.FromDimensions(inter.Left, inter.Top, 1, inter.Height), Color.FromHex("#804080"));
        handle.DrawRect(UIBox2.FromDimensions(inter.Right - 1, inter.Top, 1, inter.Height), Color.FromHex("#804080"));
    }

    private static void DrawClipped(DrawingHandleScreen handle, Texture tex, Vector2 pos, UIBox2 clip, float iconSize)
    {
        var destW = iconSize * tex.Width / (float) tex.Height;
        var dest = UIBox2.FromDimensions(pos.X, pos.Y, destW, iconSize);
        var left = MathF.Max(dest.Left, clip.Left);
        var top = MathF.Max(dest.Top, clip.Top);
        var right = MathF.Min(dest.Right, clip.Right);
        var bottom = MathF.Min(dest.Bottom, clip.Bottom);
        if (right <= left || bottom <= top)
            return;
        var inter = new UIBox2(left, top, right, bottom);
        var u0 = (inter.Left - dest.Left) / dest.Width * tex.Width;
        var v0 = (inter.Top - dest.Top) / dest.Height * tex.Height;
        var u1 = (inter.Right - dest.Left) / dest.Width * tex.Width;
        var v1 = (inter.Bottom - dest.Top) / dest.Height * tex.Height;
        handle.DrawTextureRectRegion(tex, inter, UIBox2.FromDimensions(u0, v0, u1 - u0, v1 - v0));
    }

    private static void DrawBorder(DrawingHandleScreen handle, UIBox2 box, Color color, float thickness)
    {
        handle.DrawRect(UIBox2.FromDimensions(box.Left, box.Top, box.Width, thickness), color);
        handle.DrawRect(UIBox2.FromDimensions(box.Left, box.Bottom - thickness, box.Width, thickness), color);
        handle.DrawRect(UIBox2.FromDimensions(box.Left, box.Top, thickness, box.Height), color);
        handle.DrawRect(UIBox2.FromDimensions(box.Right - thickness, box.Top, thickness, box.Height), color);
    }

    private static void DrawThickLine(DrawingHandleScreen handle, Vector2 from, Vector2 to, Color color, float scale)
    {
        var dir = to - from;
        var len = dir.Length();
        if (len < 0.1f)
            return;
        dir /= len;
        for (var d = 0f; d <= len; d += 2.5f * scale)
        {
            var p = from + dir * d;
            handle.DrawRect(UIBox2.FromDimensions(p.X - 1.5f * scale, p.Y - 1.5f * scale, 3 * scale, 3 * scale), color);
        }
    }
}

public sealed class ConfettiControl : Control
{
    private float _time;

    public void Restart()
    {
        _time = 0;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        _time += args.DeltaSeconds;
        if (_time > 2.6f)
            Visible = false;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        for (var i = 0; i < 30; i++)
        {
            var delay = (i * 0.13f) % 2f;
            var duration = 1.5f + i % 3 * 0.5f;
            var progress = (_time - delay) / duration;
            if (progress < 0f || progress > 1f)
                continue;
            var x = (i * 37) % 100 / 100f * PixelSize.X;
            var y = -10 + progress * (PixelSize.Y + 20);
            handle.DrawRect(
                UIBox2.FromDimensions(x, y, 8, 8),
                SlotMachineUiColors.ConfettiColors[i % SlotMachineUiColors.ConfettiColors.Length] * new Color(1, 1, 1, 1f - progress));
        }
    }
}

public sealed class IntroControl : PanelContainer
{
    public Label? ClickLabel;
    public float Time;

    public IntroControl()
    {
        MouseFilter = MouseFilterMode.Stop;
        AddStyleClass("PanelDeep");
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        if (ClickLabel != null)
        {
            var pulse = 0.5f + 0.5f * MathF.Sin(Time * 4f);
            ClickLabel.ModulateSelfOverride = Color.White * new Color(1, 1, 1, 0.45f + 0.55f * pulse);
        }
    }
}

public sealed class ResultOverlayControl : Control
{
    private const float HoldTime = 2.0f;
    private const float FadeTime = 0.3f;

    public readonly Label Label = new();
    private float _time;
    private float _fadeAlpha = 1f;

    public ResultOverlayControl()
    {
        Visible = false;
        MouseFilter = MouseFilterMode.Ignore;
        HorizontalExpand = true;
        VerticalExpand = true;

        Label.Align = Label.AlignMode.Center;
        Label.VAlign = Label.VAlignMode.Center;
        Label.HorizontalExpand = true;
        Label.VerticalExpand = true;
        AddChild(Label);
    }

    public void Show(string text, Color color, Font font)
    {
        Label.Text = text;
        Label.FontColorOverride = color;
        Label.FontOverride = font;
        _time = 0f;
        _fadeAlpha = 1f;
        Visible = true;
    }

    public void Hide() => Visible = false;

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        if (!Visible)
            return;

        _time += args.DeltaSeconds;
        _fadeAlpha = _time <= HoldTime
            ? 1f
            : MathF.Max(0f, 1f - (_time - HoldTime) / FadeTime);

        var pulse = 0.85f + 0.15f * MathF.Sin(_time * 6f);
        Label.ModulateSelfOverride = Color.White * new Color(1, 1, 1, pulse * _fadeAlpha);

        if (_time >= HoldTime + FadeTime)
            Visible = false;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        handle.DrawRect(
            UIBox2.FromDimensions(0, 0, PixelSize.X, PixelSize.Y),
            Color.FromHex("#05050f") * new Color(1, 1, 1, 0.78f * _fadeAlpha));
    }
}
