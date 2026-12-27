using SixLabors.ImageSharp.PixelFormats;

namespace Content.Client.ADT.Arena;

public sealed class ADTArenaRtaRenderer
{
    public const int Width = 96;
    public const int Height = 54;
    public const float FrameRate = 9f;
    public const float BlackTime = 1.2f;
    public const float BufferStart = 5.5f;
    public const float BufferEnd = 6.7f;
    public const float ShuttleStart = 6.7f;
    public const float LogoStart = 9.5f;
    public const float GlitchTime = 1.5f;

    public readonly Rgba32[] Pixels = new Rgba32[Width * Height];

    private readonly int[] _r = new int[Width * Height];
    private readonly int[] _g = new int[Width * Height];
    private readonly int[] _b = new int[Width * Height];
    private readonly int[] _prevR = new int[Width * Height];
    private readonly int[] _prevG = new int[Width * Height];
    private readonly int[] _prevB = new int[Width * Height];

    private uint _seed;
    private int _lastFrame = int.MinValue;

    private static readonly string[] GlyphR =
    {
        "####.",
        "#...#",
        "#...#",
        "####.",
        "#....",
        "#....",
        "#....",
    };

    private static readonly string[] GlyphT =
    {
        "#####",
        "..#..",
        "..#..",
        "..#..",
        "..#..",
        "..#..",
        "..#..",
    };

    private static readonly string[] GlyphA =
    {
        ".###.",
        "#...#",
        "#...#",
        "#####",
        "#...#",
        "#...#",
        "#...#",
    };

    private static readonly string[] GlyphV =
    {
        "#...#",
        "#...#",
        "#...#",
        "#...#",
        ".#.#.",
        ".#.#.",
        "..#..",
    };

    private static readonly string[] GlyphI =
    {
        "###",
        ".#.",
        ".#.",
        ".#.",
        ".#.",
        ".#.",
        "###",
    };

    public bool Render(float time, float introTime)
    {
        var frozen = time >= BufferStart && time < BufferEnd;
        var sceneTime = frozen ? BufferStart : time;
        var frame = (int) MathF.Floor(sceneTime * FrameRate);

        if (time >= introTime)
            frame = int.MaxValue;

        if (frame == _lastFrame)
            return false;

        _lastFrame = frame;
        _seed = (uint) frame * 2654435761u + 12345u;

        Array.Copy(_r, _prevR, _r.Length);
        Array.Copy(_g, _prevG, _g.Length);
        Array.Copy(_b, _prevB, _b.Length);

        var logoEnd = introTime - GlitchTime;
        var frameTime = MathF.Min(frame, introTime * FrameRate) / FrameRate;

        if (time >= introTime)
        {
            Glitch(1f);
            Dim(0.35f);
        }
        else if (frameTime < BlackTime)
        {
            Fill(0, 0, 0);
        }
        else if (frameTime < ShuttleStart)
        {
            Sunset(frameTime - BlackTime);
            Shakal(0.55f);
        }
        else if (frameTime < LogoStart)
        {
            Shuttle(frameTime - ShuttleStart);
            Shakal(0.6f);
        }
        else if (frameTime < logoEnd)
        {
            Logo(frameTime - LogoStart);
            Shakal(0.5f);
        }
        else
        {
            Logo(logoEnd - LogoStart);
            Shakal(0.5f);
            Glitch((frameTime - logoEnd) / GlitchTime);
        }

        for (var i = 0; i < Pixels.Length; i++)
        {
            Pixels[i] = new Rgba32((byte) Math.Clamp(_r[i], 0, 255), (byte) Math.Clamp(_g[i], 0, 255), (byte) Math.Clamp(_b[i], 0, 255), 255);
        }

        return true;
    }

    private int Random(int max)
    {
        _seed ^= _seed << 13;
        _seed ^= _seed >> 17;
        _seed ^= _seed << 5;
        return (int) (_seed % (uint) Math.Max(1, max));
    }

    private void Set(int x, int y, int r, int g, int b)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height)
            return;

        var i = y * Width + x;
        _r[i] = r;
        _g[i] = g;
        _b[i] = b;
    }

    private void Fill(int r, int g, int b)
    {
        Array.Fill(_r, r);
        Array.Fill(_g, g);
        Array.Fill(_b, b);
    }

    private void Sunset(float t)
    {
        const int horizon = 34;

        for (var y = 0; y < horizon; y++)
        {
            var k = y / (float) horizon;
            var r = (int) (40 + 215 * k);
            var g = (int) (10 + 90 * k * k);
            var b = (int) (90 - 40 * k);

            for (var x = 0; x < Width; x++)
            {
                Set(x, y, r, g, b);
            }
        }

        var sunX = 48;
        var sunY = 30;

        for (var y = sunY - 14; y < horizon; y++)
        {
            if (y > 20 && (y - 20) % 4 == 0)
                continue;

            for (var x = sunX - 14; x <= sunX + 14; x++)
            {
                var dx = x - sunX;
                var dy = y - sunY;

                if (dx * dx + dy * dy <= 196)
                    Set(x, y, 255, 200 - (y - sunY + 14) * 4, 60);
            }
        }

        var pan = (int) (t * 6f);

        for (var x = 0; x < Width; x++)
        {
            var wx = x + pan;
            var height = (wx * 37 % 23 < 9) ? 6 + wx * 13 % 7 : 0;

            if (wx % 31 < 3)
                height = 13;

            for (var y = horizon - height; y < horizon; y++)
            {
                Set(x, y, 30, 12, 45);
            }

            if (height > 8 && wx % 31 == 1 && (int) (t * 3f) % 2 == 0)
                Set(x, horizon - height - 1, 255, 40, 40);
        }

        for (var y = horizon; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                Set(x, y, 35, 12, 50);
            }
        }

        var scroll = t * 8f % 4f;

        for (var row = 0; row < 8; row++)
        {
            var y = horizon + (int) MathF.Pow(row + scroll / 4f, 1.6f);

            for (var x = 0; x < Width; x++)
            {
                Set(x, y, 240, 70, 200);
            }
        }

        for (var i = -8; i <= 8; i++)
        {
            for (var y = horizon; y < Height; y++)
            {
                var x = 48 + i * (y - horizon + 2);
                Set(x, y, 240, 70, 200);
            }
        }
    }

    private void Shuttle(float t)
    {
        Fill(4, 4, 14);

        for (var i = 0; i < 70; i++)
        {
            var x = (i * 53 + (int) (t * 20f * (1 + i % 3))) % Width;
            var y = i * 29 % Height;
            var bright = 120 + i * 37 % 135;
            Set(Width - 1 - x, y, bright, bright, bright);
        }

        for (var y = 30; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                var dx = x - 70;
                var dy = y - 110;

                if (dx * dx + dy * dy < 85 * 85)
                    Set(x, y, 70 + (x + y) % 5 * 6, 45, 90);
            }
        }

        var sx = (int) (-20 + t * 42f);
        var sy = 20 - (int) (t * 2f);

        for (var x = -40; x < 0; x++)
        {
            var heat = 255 + x * 6;
            Set(sx + x, sy + 1 + Random(2) - 1, heat, heat / 2, 255 - heat / 3);
        }

        for (var x = 0; x < 16; x++)
        {
            var half = x < 10 ? 2 : 2 - (x - 10) / 3;

            for (var y = -half; y <= half; y++)
            {
                Set(sx + x, sy + y, 190, 195, 205);
            }
        }

        for (var x = 9; x < 13; x++)
        {
            Set(sx + x, sy - 1, 90, 200, 255);
        }

        for (var x = 3; x < 8; x++)
        {
            Set(sx + x, sy - 4 + x / 3, 150, 150, 160);
            Set(sx + x, sy + 4 - x / 3, 150, 150, 160);
        }
    }

    private void Logo(float t)
    {
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                var dx = (x - 48) / 48f;
                var dy = (y - 27) / 27f;
                var glow = Math.Clamp(1f - MathF.Sqrt(dx * dx + dy * dy), 0f, 1f);
                Set(x, y, (int) (20 + 160 * glow), (int) (8 + 40 * glow), (int) (40 + 120 * glow));
            }
        }

        var scale = Math.Clamp((int) (1 + t * 2.4f), 1, 3);
        var glyphs = new[] { GlyphR, GlyphT, GlyphA };
        var spacing = 6 * scale;
        var left = Width / 2 - 14 * scale;
        var top = Height / 2 - 7 * scale / 2 - 4;

        for (var g = 0; g < glyphs.Length; g++)
        {
            DrawGlyph(glyphs[g], left + g * spacing, top, scale, 255, 214, 40);
        }

        var numeralLeft = left + 19 * scale;
        DrawGlyph(GlyphV, numeralLeft, top, scale, 60, 230, 220);
        DrawGlyph(GlyphI, numeralLeft + 6 * scale, top, scale, 60, 230, 220);

        if (t < 0.6f)
            Dim(t / 0.6f);
    }

    private void DrawGlyph(string[] glyph, int left, int top, int scale, int r, int g, int b)
    {
        for (var gy = 0; gy < glyph.Length; gy++)
        {
            for (var gx = 0; gx < glyph[gy].Length; gx++)
            {
                if (glyph[gy][gx] != '#')
                    continue;

                for (var py = -1; py <= scale; py++)
                {
                    for (var px = -1; px <= scale; px++)
                    {
                        var x = left + gx * scale + px;
                        var y = top + gy * scale + py;
                        var inside = px >= 0 && px < scale && py >= 0 && py < scale;

                        if (inside)
                            Set(x, y, r, g, b);
                        else if (x >= 0 && y >= 0 && x < Width && y < Height && _r[y * Width + x] < 200)
                            Set(x, y, 140, 20, 30);
                    }
                }
            }
        }
    }

    private void Shakal(float smear)
    {
        for (var by = 0; by < Height; by += 8)
        {
            for (var bx = 0; bx < Width; bx += 8)
            {
                if (Random(100) < 9)
                {
                    CopyPrevious(bx, by);
                    continue;
                }

                var sumR = 0;
                var sumG = 0;
                var sumB = 0;
                var count = 0;

                for (var y = by; y < Math.Min(by + 8, Height); y++)
                {
                    for (var x = bx; x < Math.Min(bx + 8, Width); x++)
                    {
                        var i = y * Width + x;
                        sumR += _r[i];
                        sumG += _g[i];
                        sumB += _b[i];
                        count++;
                    }
                }

                var avgR = sumR / count;
                var avgG = sumG / count;
                var avgB = sumB / count;
                var noise = Random(25) - 12;

                for (var y = by; y < Math.Min(by + 8, Height); y++)
                {
                    for (var x = bx; x < Math.Min(bx + 8, Width); x++)
                    {
                        var i = y * Width + x;
                        _r[i] = Posterize((int) (_r[i] + (avgR - _r[i]) * smear) + noise);
                        _g[i] = Posterize((int) (_g[i] + (avgG - _g[i]) * smear) + noise);
                        _b[i] = Posterize((int) (_b[i] + (avgB - _b[i]) * smear) + noise);
                    }
                }
            }
        }
    }

    private static int Posterize(int value)
    {
        return Math.Clamp(value / 42 * 42 + 21, 0, 255);
    }

    private void CopyPrevious(int bx, int by)
    {
        for (var y = by; y < Math.Min(by + 8, Height); y++)
        {
            for (var x = bx; x < Math.Min(bx + 8, Width); x++)
            {
                var i = y * Width + x;
                _r[i] = _prevR[i];
                _g[i] = _prevG[i];
                _b[i] = _prevB[i];
            }
        }
    }

    private void Glitch(float amount)
    {
        amount = Math.Clamp(amount, 0f, 1f);

        var rows = (int) (amount * 14) + 2;

        for (var n = 0; n < rows; n++)
        {
            var y = Random(Height);
            var shift = Random(17) - 8;
            var line = new int[Width * 3];

            for (var x = 0; x < Width; x++)
            {
                var src = y * Width + (x - shift + Width) % Width;
                line[x * 3] = _r[src];
                line[x * 3 + 1] = _g[src];
                line[x * 3 + 2] = _b[src];
            }

            for (var x = 0; x < Width; x++)
            {
                Set(x, y, line[x * 3], line[x * 3 + 1], line[x * 3 + 2]);
            }
        }

        for (var y = 0; y < Height; y++)
        {
            for (var x = Width - 1; x >= 2; x--)
            {
                var i = y * Width + x;
                _r[i] = _r[i - 2];
            }
        }

        var blocks = (int) (amount * 10);

        for (var n = 0; n < blocks; n++)
        {
            var bx = Random(Width / 8) * 8;
            var by = Random(Height / 8 + 1) * 8;
            var color = Random(3);

            for (var y = by; y < by + 8; y++)
            {
                for (var x = bx; x < bx + 8; x++)
                {
                    Set(x, y, color == 0 ? 255 : 0, color == 1 ? 255 : 0, color == 2 ? 255 : 0);
                }
            }
        }
    }

    private void Dim(float factor)
    {
        for (var i = 0; i < _r.Length; i++)
        {
            _r[i] = (int) (_r[i] * factor);
            _g[i] = (int) (_g[i] * factor);
            _b[i] = (int) (_b[i] * factor);
        }
    }
}
