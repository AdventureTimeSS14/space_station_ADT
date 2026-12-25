namespace Content.Client.ADT.Arena.Delta.Engine;

public sealed class DeltaRenderer
{
    public const int Width = 320;
    public const int Height = 200;
    public const int ViewHeight = 168;

    private const float CenterX = Width / 2f;
    private const float CenterY = ViewHeight / 2f;
    private const float Focal = Width / 2f;
    private const float Near = 1f;
    private const float AngleScale = (float) (Math.PI * 2 / 4294967296.0);

    public readonly byte[] Screen = new byte[Width * Height];
    public readonly byte[] Rgba = new byte[Width * Height * 4];
    public int PaletteIndex;

    private readonly float[] _depth = new float[Width * ViewHeight];
    private readonly short[] _ceilClip = new short[Width];
    private readonly short[] _floorClip = new short[Width];
    private readonly bool[] _solid = new bool[Width];
    private int _solidCount;

    private readonly float[] _dirX = new float[Width];
    private readonly float[] _dirY = new float[Width];
    private readonly float[] _columnAngle = new float[Width];

    private readonly HashSet<int> _visibleSectors = new();
    private readonly List<Masked> _masked = new();
    private readonly List<Vis> _vis = new();

    private DeltaGame _game = default!;
    private DeltaAssets _assets = default!;
    private float _viewX;
    private float _viewY;
    private float _viewZ;
    private float _cos;
    private float _sin;
    private uint _viewAngle;
    private int _extraLight;
    private int _fixedColormap = -1;
    private int _fuzz;

    private struct Masked
    {
        public int X;
        public float Z;
        public float U;
        public int Texture;
        public float TextureMid;
        public int Light;
        public short Top;
        public short Bottom;
    }

    private struct Vis
    {
        public float Z;
        public DeltaMobj Mobj;
        public DeltaPicture Picture;
        public bool Flip;
    }

    public DeltaRenderer()
    {
        for (var x = 0; x < Width; x++)
        {
            _columnAngle[x] = MathF.Atan((CenterX - (x + 0.5f)) / Focal);
        }
    }

    public void Render(DeltaGame game)
    {
        _game = game;
        _assets = game.Assets;

        var player = game.Player;
        var mo = player.Mo;

        _viewX = mo.X / 65536f;
        _viewY = mo.Y / 65536f;
        _viewZ = player.ViewZ / 65536f;
        _viewAngle = mo.Angle;

        var angle = mo.Angle * AngleScale;
        _cos = MathF.Cos(angle);
        _sin = MathF.Sin(angle);

        _extraLight = player.ExtraLight;
        _fixedColormap = player.Invulnerability > 4 * 32 || (player.Invulnerability & 8) != 0 ? 32 : player.LightAmp > 4 * 32 || (player.LightAmp & 8) != 0 ? 0 : -1;

        if (player.Invulnerability == 0 && player.LightAmp == 0)
            _fixedColormap = -1;

        _assets.Animate(game.LevelTime);

        for (var x = 0; x < Width; x++)
        {
            var offset = (x + 0.5f - CenterX) / Focal;
            _dirX[x] = _cos + _sin * offset;
            _dirY[x] = _sin - _cos * offset;
            _ceilClip[x] = -1;
            _floorClip[x] = ViewHeight;
            _solid[x] = false;
        }

        _solidCount = 0;
        Array.Fill(_depth, float.MaxValue);
        Array.Fill(Screen, (byte) 0, 0, Width * ViewHeight);

        _visibleSectors.Clear();
        _masked.Clear();
        _vis.Clear();

        var level = game.Level;

        if (level.Nodes.Length == 0)
            RenderSubsector(0);
        else
            RenderNode(level.Nodes.Length - 1);

        DrawMasked();
        DrawSprites();
        DrawPlayerSprites(player);
        DrawStatusBar(player);

        PaletteIndex = ChoosePalette(player);
        Convert();
    }

    private static int ChoosePalette(DeltaPlayer player)
    {
        var count = player.DamageCount;

        if (player.Strength > 0)
        {
            var berserk = 12 - (player.Strength >> 6);

            if (berserk > count)
                count = berserk;
        }

        if (count > 0)
            return Math.Min(8, (count + 7) >> 3);

        if (player.BonusCount > 0)
            return 8 + Math.Min(4, (player.BonusCount + 7) >> 3);

        if (player.IronFeet > 4 * 32 || (player.IronFeet & 8) != 0)
            return 13;

        return 0;
    }

    private void Convert()
    {
        var palette = _assets.Palette;
        var baseOffset = PaletteIndex * 768;

        for (var i = 0; i < Screen.Length; i++)
        {
            var index = baseOffset + Screen[i] * 3;
            var dst = i * 4;
            Rgba[dst] = palette[index];
            Rgba[dst + 1] = palette[index + 1];
            Rgba[dst + 2] = palette[index + 2];
            Rgba[dst + 3] = 255;
        }
    }

    private void RenderNode(int index)
    {
        if (_solidCount >= Width)
            return;

        if ((index & DeltaNode.SubsectorFlag) != 0)
        {
            RenderSubsector(index & ~DeltaNode.SubsectorFlag);
            return;
        }

        var node = _game.Level.Nodes[index];
        var dx = _viewX - node.X / 65536f;
        var dy = _viewY - node.Y / 65536f;
        var side = dy * (node.Dx / 65536f) - dx * (node.Dy / 65536f) > 0 ? 1 : 0;

        RenderNode(node.Children[side]);

        if (BoxVisible(node.Bounds, (side ^ 1) * 4))
            RenderNode(node.Children[side ^ 1]);
    }

    private bool BoxVisible(int[] bounds, int offset)
    {
        var top = bounds[offset] / 65536f;
        var bottom = bounds[offset + 1] / 65536f;
        var left = bounds[offset + 2] / 65536f;
        var right = bounds[offset + 3] / 65536f;

        if (_viewX >= left && _viewX <= right && _viewY >= bottom && _viewY <= top)
            return true;

        var minX = float.MaxValue;
        var maxX = float.MinValue;
        var behind = 0;

        for (var i = 0; i < 4; i++)
        {
            var px = (i & 1) == 0 ? left : right;
            var py = (i & 2) == 0 ? bottom : top;
            var dx = px - _viewX;
            var dy = py - _viewY;
            var tz = dx * _cos + dy * _sin;
            var tx = dx * _sin - dy * _cos;

            if (tz < Near)
            {
                behind++;
                minX = Math.Min(minX, tx < 0 ? -1f : Width);
                maxX = Math.Max(maxX, tx < 0 ? -1f : Width);
                continue;
            }

            var sx = CenterX + tx * Focal / tz;
            minX = Math.Min(minX, sx);
            maxX = Math.Max(maxX, sx);
        }

        if (behind == 4)
            return false;

        if (behind > 0)
        {
            minX = 0;
            maxX = Width;
        }

        var xl = Math.Max(0, (int) MathF.Floor(minX));
        var xr = Math.Min(Width - 1, (int) MathF.Ceiling(maxX));

        for (var x = xl; x <= xr; x++)
        {
            if (!_solid[x])
                return true;
        }

        return false;
    }

    private void RenderSubsector(int index)
    {
        var level = _game.Level;
        var sub = level.Subsectors[index];
        _visibleSectors.Add(sub.Sector.Index);

        for (var i = 0; i < sub.SegCount; i++)
        {
            RenderSeg(level.Segs[sub.FirstSeg + i]);
        }
    }

    private int LightLevel(int sectorLight, int contrast)
    {
        return Math.Clamp((sectorLight >> 4) + _extraLight + contrast, 0, 15);
    }

    private int Colormap(int light, float z)
    {
        if (_fixedColormap >= 0)
            return _fixedColormap;

        var level = (15 - light) * 4 - (int) (1280f / Math.Max(z, 1f));
        return Math.Clamp(level, 0, 31);
    }

    private void RenderSeg(DeltaSeg seg)
    {
        var x1 = seg.V1.X / 65536f;
        var y1 = seg.V1.Y / 65536f;
        var x2 = seg.V2.X / 65536f;
        var y2 = seg.V2.Y / 65536f;

        if ((x2 - x1) * (_viewY - y1) - (y2 - y1) * (_viewX - x1) >= 0)
            return;

        var dx1 = x1 - _viewX;
        var dy1 = y1 - _viewY;
        var dx2 = x2 - _viewX;
        var dy2 = y2 - _viewY;

        var tz1 = dx1 * _cos + dy1 * _sin;
        var tx1 = dx1 * _sin - dy1 * _cos;
        var tz2 = dx2 * _cos + dy2 * _sin;
        var tx2 = dx2 * _sin - dy2 * _cos;

        var length = MathF.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1));
        var side = seg.Side;
        var u1 = (seg.Offset + side.TextureOffset) / 65536f;
        var u2 = u1 + length;

        if (tz1 < Near && tz2 < Near)
            return;

        if (tz1 < Near)
        {
            var t = (Near - tz1) / (tz2 - tz1);
            tx1 += (tx2 - tx1) * t;
            u1 += (u2 - u1) * t;
            tz1 = Near;
        }
        else if (tz2 < Near)
        {
            var t = (Near - tz2) / (tz1 - tz2);
            tx2 += (tx1 - tx2) * t;
            u2 += (u1 - u2) * t;
            tz2 = Near;
        }

        var sx1 = CenterX + tx1 * Focal / tz1;
        var sx2 = CenterX + tx2 * Focal / tz2;

        if (sx2 <= sx1)
            return;

        var xl = Math.Max(0, (int) MathF.Ceiling(sx1 - 0.5f));
        var xr = Math.Min(Width - 1, (int) MathF.Ceiling(sx2 - 0.5f) - 1);

        if (xl > xr)
            return;

        var iz1 = 1f / tz1;
        var iz2 = 1f / tz2;
        var uz1 = u1 * iz1;
        var uz2 = u2 * iz2;
        var span = sx2 - sx1;

        var front = seg.FrontSector;
        var back = seg.BackSector;
        var line = seg.Line;

        var frontFloor = front.FloorHeight / 65536f - _viewZ;
        var frontCeiling = front.CeilingHeight / 65536f - _viewZ;

        var contrast = line.V1.Y == line.V2.Y ? -1 : line.V1.X == line.V2.X ? 1 : 0;
        var wallLight = LightLevel(front.LightLevel, contrast);
        var planeLight = LightLevel(front.LightLevel, 0);

        var skyCeiling = front.CeilingPic == _assets.SkyFlat;
        var ceilingTex = _assets.FlatTranslation[front.CeilingPic];
        var floorTex = _assets.FlatTranslation[front.FloorPic];
        var drawCeiling = frontCeiling > 0 || skyCeiling;
        var drawFloor = frontFloor < 0;

        var rowOffset = side.RowOffset / 65536f;

        var midTex = side.MidTexture >= 0 ? _assets.TextureTranslation[side.MidTexture] : -1;
        var topTex = side.TopTexture >= 0 ? _assets.TextureTranslation[side.TopTexture] : -1;
        var bottomTex = side.BottomTexture >= 0 ? _assets.TextureTranslation[side.BottomTexture] : -1;

        float backFloor = 0;
        float backCeiling = 0;
        var upper = false;
        var lower = false;
        float midMid = 0;
        float topMid = 0;
        float bottomMid = 0;

        if (back == null)
        {
            if (midTex >= 0)
            {
                var texHeight = _assets.Textures[midTex].Height;
                midMid = (line.Flags & DeltaLine.DontPegBottom) != 0 ? frontFloor + texHeight : frontCeiling;
                midMid += rowOffset;
            }
        }
        else
        {
            backFloor = back.FloorHeight / 65536f - _viewZ;
            backCeiling = back.CeilingHeight / 65536f - _viewZ;

            var bothSky = skyCeiling && back.CeilingPic == _assets.SkyFlat;

            if (bothSky)
                backCeiling = frontCeiling;

            upper = backCeiling < frontCeiling && topTex >= 0;
            lower = backFloor > frontFloor && bottomTex >= 0;

            if (upper)
            {
                topMid = (line.Flags & DeltaLine.DontPegTop) != 0 ? frontCeiling : backCeiling + _assets.Textures[topTex].Height;
                topMid += rowOffset;
            }

            if (lower)
            {
                bottomMid = (line.Flags & DeltaLine.DontPegBottom) != 0 ? frontCeiling : backFloor;
                bottomMid += rowOffset;
            }

            if (midTex >= 0)
            {
                var texHeight = _assets.Textures[midTex].Height;
                midMid = (line.Flags & DeltaLine.DontPegBottom) != 0
                    ? Math.Max(frontFloor, backFloor) + texHeight
                    : Math.Min(frontCeiling, backCeiling);
                midMid += rowOffset;
            }
        }

        for (var x = xl; x <= xr; x++)
        {
            if (_solid[x])
                continue;

            var t = (x + 0.5f - sx1) / span;
            var iz = iz1 + (iz2 - iz1) * t;
            var z = 1f / iz;
            var u = (uz1 + (uz2 - uz1) * t) * z;
            var scale = Focal * iz;

            int clipTop = _ceilClip[x] + 1;
            int clipBottom = _floorClip[x] - 1;

            var yTop = CenterY - frontCeiling * scale;
            var yBottom = CenterY - frontFloor * scale;

            var top = Math.Max(clipTop, (int) MathF.Ceiling(yTop - 0.5f));
            var bottom = Math.Min(clipBottom, (int) MathF.Ceiling(yBottom - 0.5f) - 1);

            if (drawCeiling)
            {
                var ceilingEnd = Math.Min(top - 1, clipBottom);

                if (skyCeiling)
                    DrawSky(x, clipTop, ceilingEnd);
                else
                    DrawPlane(x, clipTop, ceilingEnd, frontCeiling, ceilingTex, planeLight);
            }

            if (drawFloor)
            {
                var floorStart = Math.Max(bottom + 1, clipTop);
                DrawPlane(x, floorStart, clipBottom, frontFloor, floorTex, planeLight);
            }

            var colormap = Colormap(wallLight, z);

            if (back == null)
            {
                if (midTex >= 0)
                    DrawWallColumn(x, top, bottom, z, u, midTex, midMid, colormap);

                _ceilClip[x] = (short) ViewHeight;
                _floorClip[x] = -1;
                MarkSolid(x);
                continue;
            }

            int newTop = drawCeiling ? top - 1 : _ceilClip[x];
            int newBottom = drawFloor ? bottom + 1 : _floorClip[x];

            if (backCeiling < frontCeiling)
            {
                var yBack = CenterY - backCeiling * scale;
                var mid = Math.Min(bottom, (int) MathF.Ceiling(yBack - 0.5f) - 1);

                if (upper)
                    DrawWallColumn(x, top, mid, z, u, topTex, topMid, colormap);

                newTop = Math.Max(newTop, mid);
            }

            if (backFloor > frontFloor)
            {
                var yBack = CenterY - backFloor * scale;
                var mid = Math.Max(top, (int) MathF.Ceiling(yBack - 0.5f));

                if (lower)
                    DrawWallColumn(x, mid, bottom, z, u, bottomTex, bottomMid, colormap);

                newBottom = Math.Min(newBottom, mid);
            }

            newTop = Math.Max(newTop, _ceilClip[x]);
            newBottom = Math.Min(newBottom, _floorClip[x]);

            if (back.CeilingHeight <= front.FloorHeight || back.FloorHeight >= front.CeilingHeight || back.CeilingHeight <= back.FloorHeight)
            {
                newTop = ViewHeight;
                newBottom = -1;
            }

            if (midTex >= 0)
            {
                _masked.Add(new Masked
                {
                    X = x,
                    Z = z,
                    U = u,
                    Texture = midTex,
                    TextureMid = midMid,
                    Light = colormap,
                    Top = (short) Math.Max(newTop, _ceilClip[x]),
                    Bottom = (short) Math.Min(newBottom, _floorClip[x]),
                });
            }

            _ceilClip[x] = (short) Math.Clamp(newTop, -1, ViewHeight);
            _floorClip[x] = (short) Math.Clamp(newBottom, -1, ViewHeight);

            if (_ceilClip[x] + 1 >= _floorClip[x])
                MarkSolid(x);
        }
    }

    private void MarkSolid(int x)
    {
        if (_solid[x])
            return;

        _solid[x] = true;
        _solidCount++;
    }

    private void DrawWallColumn(int x, int top, int bottom, float z, float u, int textureIndex, float textureMid, int colormap)
    {
        if (top > bottom)
            return;

        var texture = _assets.Textures[textureIndex];
        var column = ((int) MathF.Floor(u) % texture.Width + texture.Width) % texture.Width;
        var pixels = texture.Pixels;
        var baseIndex = column * texture.Height;
        var map = _assets.Colormap;
        var mapOffset = colormap * 256;
        var step = z / Focal;
        var v = textureMid - (CenterY - (top + 0.5f)) * step;
        var h = texture.Height;

        for (var y = top; y <= bottom; y++)
        {
            var row = (int) MathF.Floor(v) % h;

            if (row < 0)
                row += h;

            var index = y * Width + x;
            Screen[index] = map[mapOffset + pixels[baseIndex + row]];
            _depth[index] = z;
            v += step;
        }
    }

    private void DrawPlane(int x, int top, int bottom, float height, int flat, int light)
    {
        if (top > bottom || height == 0)
            return;

        var pixels = _assets.Flats[flat];
        var map = _assets.Colormap;
        var dirX = _dirX[x];
        var dirY = _dirY[x];

        for (var y = top; y <= bottom; y++)
        {
            var dy = CenterY - (y + 0.5f);

            if (dy == 0 || (dy > 0) != (height > 0))
                continue;

            var dist = height * Focal / dy;
            var wx = _viewX + dirX * dist;
            var wy = _viewY + dirY * dist;
            var tx = (int) MathF.Floor(wx) & 63;
            var ty = (int) MathF.Floor(-wy) & 63;
            var colormap = Colormap(light, dist);
            var index = y * Width + x;

            Screen[index] = map[colormap * 256 + pixels[ty * 64 + tx]];
            _depth[index] = dist;
        }
    }

    private void DrawSky(int x, int top, int bottom)
    {
        if (top > bottom)
            return;

        var skyIndex = _game.Level.SkyTexture;

        if (skyIndex < 0)
            return;

        var texture = _assets.Textures[_assets.TextureTranslation[skyIndex]];
        var angle = _viewAngle * AngleScale + _columnAngle[x];
        var turns = angle / (MathF.PI * 2f);
        var column = (int) MathF.Floor(turns * 1024f) % texture.Width;

        if (column < 0)
            column += texture.Width;

        var map = _assets.Colormap;
        var colormap = _fixedColormap >= 0 ? _fixedColormap : 0;

        for (var y = top; y <= bottom; y++)
        {
            var row = Math.Clamp((int) (y + 100 - CenterY), 0, texture.Height - 1);
            Screen[y * Width + x] = map[colormap * 256 + texture.Pixels[column * texture.Height + row]];
        }
    }

    private void DrawMasked()
    {
        for (var i = _masked.Count - 1; i >= 0; i--)
        {
            var m = _masked[i];
            var texture = _assets.Textures[m.Texture];

            if (!texture.Masked && m.Top + 1 > m.Bottom - 1)
                continue;

            var column = ((int) MathF.Floor(m.U) % texture.Width + texture.Width) % texture.Width;
            var step = m.Z / Focal;
            var map = _assets.Colormap;
            var top = m.Top + 1;
            var bottom = m.Bottom - 1;
            var v = m.TextureMid - (CenterY - (top + 0.5f)) * step;

            for (var y = top; y <= bottom; y++, v += step)
            {
                var row = (int) MathF.Floor(v);

                if (row < 0 || row >= texture.Height)
                    continue;

                var index = y * Width + m.X;

                if (_depth[index] < m.Z)
                    continue;

                var texel = column * texture.Height + row;

                if (!texture.Opaque[texel])
                    continue;

                Screen[index] = map[m.Light * 256 + texture.Pixels[texel]];
                _depth[index] = m.Z;
            }
        }
    }

    private void DrawSprites()
    {
        foreach (var mo in _game.Mobjs)
        {
            if (mo.Removed || mo.Player != null || !_visibleSectors.Contains(mo.Sector.Index))
                continue;

            if (mo.Sprite <= 0 || mo.Sprite >= DeltaInfo.SpriteNames.Count)
                continue;

            if (!_assets.Sprites.TryGetValue(DeltaInfo.SpriteNames[mo.Sprite], out var sprite) || sprite.Get(mo.Frame) is not { } frame)
                continue;

            var dx = mo.X / 65536f - _viewX;
            var dy = mo.Y / 65536f - _viewY;
            var tz = dx * _cos + dy * _sin;

            if (tz < 4f)
                continue;

            var rotation = 0;

            if (frame.Rotates)
            {
                var toThing = DeltaMath.PointToAngle(mo.X - _game.Player.Mo.X, mo.Y - _game.Player.Mo.Y);
                rotation = (int) ((toThing - mo.Angle + (DeltaMath.Ang45 / 2) * 9) >> 29);
            }

            if (frame.Pictures[rotation] is not { } picture)
                continue;

            _vis.Add(new Vis
            {
                Z = tz,
                Mobj = mo,
                Picture = picture,
                Flip = frame.Flip[rotation],
            });
        }

        _vis.Sort((a, b) => b.Z.CompareTo(a.Z));

        foreach (var vis in _vis)
        {
            DrawVis(vis);
        }
    }

    private void DrawVis(Vis vis)
    {
        var mo = vis.Mobj;
        var picture = vis.Picture;
        var dx = mo.X / 65536f - _viewX;
        var dy = mo.Y / 65536f - _viewY;
        var tz = vis.Z;
        var tx = dx * _sin - dy * _cos;
        var scale = Focal / tz;
        var centerX = CenterX + tx * scale;
        var leftOffset = vis.Flip ? picture.Width - picture.LeftOffset : picture.LeftOffset;
        var x1 = centerX - leftOffset * scale;
        var x2 = x1 + picture.Width * scale;
        var yTop = CenterY - (mo.Z / 65536f + picture.TopOffset - _viewZ) * scale;
        var yBottom = yTop + picture.Height * scale;

        var xl = Math.Max(0, (int) MathF.Ceiling(x1 - 0.5f));
        var xr = Math.Min(Width - 1, (int) MathF.Ceiling(x2 - 0.5f) - 1);
        var top = Math.Max(0, (int) MathF.Ceiling(yTop - 0.5f));
        var bottom = Math.Min(ViewHeight - 1, (int) MathF.Ceiling(yBottom - 0.5f) - 1);

        if (xl > xr || top > bottom)
            return;

        var shadow = (mo.Flags & DeltaFlags.Shadow) != 0;
        var light = mo.Bright ? 0 : Colormap(LightLevel(mo.Sector.LightLevel, 0), tz);

        if (_fixedColormap >= 0)
            light = _fixedColormap;

        var map = _assets.Colormap;
        var h = Math.Max(1, picture.Height);

        for (var x = xl; x <= xr; x++)
        {
            var column = (int) ((x + 0.5f - x1) / scale);

            if (vis.Flip)
                column = picture.Width - 1 - column;

            if (column < 0 || column >= picture.Width)
                continue;

            for (var y = top; y <= bottom; y++)
            {
                var row = (int) ((y + 0.5f - yTop) / scale);

                if (row < 0 || row >= picture.Height)
                    continue;

                var texel = column * h + row;

                if (!picture.Opaque[texel])
                    continue;

                var index = y * Width + x;

                if (_depth[index] < tz)
                    continue;

                if (shadow)
                {
                    _fuzz = (_fuzz * 1103515245 + 12345) & 0x7FFFFFFF;
                    var source = Math.Clamp(y + ((_fuzz >> 16) & 1) * 2 - 1, 0, ViewHeight - 1) * Width + x;
                    Screen[index] = map[6 * 256 + Screen[source]];
                    continue;
                }

                Screen[index] = map[light * 256 + picture.Pixels[texel]];
            }
        }
    }

    private void DrawPlayerSprites(DeltaPlayer player)
    {
        var light = LightLevel(player.Mo.Sector.LightLevel, 0);

        DrawPsprite(player.Weapon, light);
        DrawPsprite(player.Flash, light);
    }

    private void DrawPsprite(DeltaPsprite psp, int light)
    {
        if (psp.State < 0)
            return;

        var state = DeltaInfo.States[psp.State];

        if (!_assets.Sprites.TryGetValue(DeltaInfo.SpriteNames[state.Sprite], out var sprite) || sprite.Get(state.Frame) is not { } frame)
            return;

        if (frame.Pictures[0] is not { } picture)
            return;

        var colormap = _fixedColormap >= 0 ? _fixedColormap : state.Bright ? 0 : Math.Clamp((15 - light) * 4 - 23, 0, 31);

        if ((_game.Player.Mo.Flags & DeltaFlags.Shadow) != 0)
        {
            DrawPicture(picture, (psp.Sx >> DeltaMath.FracBits) - picture.LeftOffset, (psp.Sy >> DeltaMath.FracBits) - picture.TopOffset - 16, 6, ViewHeight, true);
            return;
        }

        DrawPicture(picture, (psp.Sx >> DeltaMath.FracBits) - picture.LeftOffset, (psp.Sy >> DeltaMath.FracBits) - picture.TopOffset - 16, colormap, ViewHeight, false);
    }

    private void DrawPicture(DeltaPicture picture, int x0, int y0, int colormap, int clipBottom, bool fuzz)
    {
        var map = _assets.Colormap;
        var h = Math.Max(1, picture.Height);

        for (var col = 0; col < picture.Width; col++)
        {
            var x = x0 + col;

            if (x < 0 || x >= Width)
                continue;

            for (var row = 0; row < picture.Height; row++)
            {
                var y = y0 + row;

                if (y < 0 || y >= clipBottom)
                    continue;

                var texel = col * h + row;

                if (!picture.Opaque[texel])
                    continue;

                var index = y * Width + x;

                if (fuzz)
                {
                    Screen[index] = map[colormap * 256 + Screen[Math.Max(0, index - Width)]];
                    continue;
                }

                Screen[index] = map[colormap * 256 + picture.Pixels[texel]];
            }
        }
    }

    private void Graphic(string name, int x, int y)
    {
        if (_assets.Graphic(name) is { } picture)
            DrawPicture(picture, x - picture.LeftOffset, y - picture.TopOffset, 0, Height, false);
    }

    private void Number(string prefix, int value, int right, int y, int digitWidth)
    {
        value = Math.Max(0, value);

        do
        {
            right -= digitWidth;
            Graphic(prefix + value % 10, right, y);
            value /= 10;
        }
        while (value > 0);
    }

    private void DrawStatusBar(DeltaPlayer player)
    {
        Array.Fill(Screen, (byte) 0, Width * ViewHeight, Width * (Height - ViewHeight));

        Graphic("STBAR", 0, ViewHeight);
        Graphic("STARMS", 104, ViewHeight);

        var ammoType = DeltaInfo.Weapons[(int) player.ReadyWeapon].Ammo;

        if (ammoType != DeltaAmmo.None)
            Number("STTNUM", player.Ammo[(int) ammoType], 44, 171, 14);

        Number("STTNUM", player.Health, 90, 171, 14);
        Graphic("STTPRCNT", 90, 171);
        Number("STTNUM", player.Armor, 221, 171, 14);
        Graphic("STTPRCNT", 221, 171);

        var owned = new[]
        {
            player.Weapons[(int) DeltaWeapon.Pistol],
            player.Weapons[(int) DeltaWeapon.Shotgun] || player.Weapons[(int) DeltaWeapon.SuperShotgun],
            player.Weapons[(int) DeltaWeapon.Chaingun],
            player.Weapons[(int) DeltaWeapon.Missile],
            player.Weapons[(int) DeltaWeapon.Plasma],
            player.Weapons[(int) DeltaWeapon.Bfg],
        };

        for (var i = 0; i < 6; i++)
        {
            Graphic((owned[i] ? "STYSNUM" : "STGNUM") + (i + 2), 111 + i % 3 * 12, 172 + i / 3 * 10);
        }

        var pain = Math.Clamp((100 - player.Health) * 5 / 101, 0, 4);
        var look = _game.LevelTime / 17 % 3;
        Graphic(player.Health <= 0 ? "STFDEAD0" : $"STFST{pain}{look}", 143, ViewHeight);

        var keys = new[] { (0, 0, 171), (2, 1, 181), (1, 2, 191) };

        foreach (var (card, graphic, y) in keys)
        {
            if (player.Cards[card + 3])
                Graphic("STKEYS" + (graphic + 3), 239, y);
            else if (player.Cards[card])
                Graphic("STKEYS" + graphic, 239, y);
        }

        var rows = new[] { (DeltaAmmo.Clip, 173), (DeltaAmmo.Shell, 179), (DeltaAmmo.Cell, 185), (DeltaAmmo.Missile, 191) };

        foreach (var (ammo, y) in rows)
        {
            Number("STYSNUM", player.Ammo[(int) ammo], 288, y, 4);
            Number("STYSNUM", player.MaxAmmo[(int) ammo], 314, y, 4);
        }
    }
}
