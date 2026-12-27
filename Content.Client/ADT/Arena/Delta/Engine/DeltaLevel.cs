namespace Content.Client.ADT.Arena.Delta.Engine;

public sealed class DeltaVertex
{
    public int X;
    public int Y;
}

public sealed class DeltaSector
{
    public int Index;
    public int FloorHeight;
    public int CeilingHeight;
    public int FloorPic;
    public int CeilingPic;
    public int LightLevel;
    public int Special;
    public int Tag;
    public readonly List<DeltaLine> Lines = new();
    public DeltaMobj? SoundTarget;
    public int SoundTraversed;
    public int ValidCount;
    public DeltaThinker? SpecialData;
    public int CenterX;
    public int CenterY;
    public int MinX;
    public int MinY;
    public int MaxX;
    public int MaxY;
}

public sealed class DeltaSide
{
    public int TextureOffset;
    public int RowOffset;
    public int TopTexture;
    public int BottomTexture;
    public int MidTexture;
    public DeltaSector Sector = default!;
}

public sealed class DeltaLine
{
    public const int Blocking = 1;
    public const int BlockMonsters = 2;
    public const int TwoSided = 4;
    public const int DontPegTop = 8;
    public const int DontPegBottom = 16;
    public const int Secret = 32;
    public const int SoundBlock = 64;
    public const int DontDraw = 128;
    public const int Mapped = 256;

    public int Index;
    public DeltaVertex V1 = default!;
    public DeltaVertex V2 = default!;
    public int Dx;
    public int Dy;
    public int Flags;
    public int Special;
    public int Tag;
    public DeltaSide Front = default!;
    public DeltaSide? Back;
    public DeltaSector FrontSector = default!;
    public DeltaSector? BackSector;
    public int MinX;
    public int MinY;
    public int MaxX;
    public int MaxY;
    public int ValidCount;
}

public sealed class DeltaSeg
{
    public DeltaVertex V1 = default!;
    public DeltaVertex V2 = default!;
    public int Offset;
    public DeltaSide Side = default!;
    public DeltaLine Line = default!;
    public DeltaSector FrontSector = default!;
    public DeltaSector? BackSector;
}

public sealed class DeltaSubsector
{
    public DeltaSector Sector = default!;
    public int FirstSeg;
    public int SegCount;
}

public sealed class DeltaNode
{
    public const int SubsectorFlag = 0x8000;

    public int X;
    public int Y;
    public int Dx;
    public int Dy;
    public readonly int[] Bounds = new int[8];
    public readonly int[] Children = new int[2];
}

public readonly record struct DeltaMapThing(int X, int Y, int Angle, int Type, int Flags);

public sealed class DeltaLevel
{
    public const int BlockShift = 7 + DeltaMath.FracBits;

    public readonly string Name;

    public DeltaVertex[] Vertices = Array.Empty<DeltaVertex>();
    public DeltaSector[] Sectors = Array.Empty<DeltaSector>();
    public DeltaSide[] Sides = Array.Empty<DeltaSide>();
    public DeltaLine[] Lines = Array.Empty<DeltaLine>();
    public DeltaSeg[] Segs = Array.Empty<DeltaSeg>();
    public DeltaSubsector[] Subsectors = Array.Empty<DeltaSubsector>();
    public DeltaNode[] Nodes = Array.Empty<DeltaNode>();
    public DeltaMapThing[] Things = Array.Empty<DeltaMapThing>();
    public byte[] Reject = Array.Empty<byte>();

    public int BlockOriginX;
    public int BlockOriginY;
    public int BlockWidth;
    public int BlockHeight;
    public int[][] BlockLines = Array.Empty<int[]>();
    public List<DeltaMobj>[] BlockThings = Array.Empty<List<DeltaMobj>>();

    public int SkyTexture = -1;

    public DeltaLevel(DeltaAssets assets, string name)
    {
        Name = name;

        var marker = assets.Wad.Find(name);

        if (marker < 0)
            throw new InvalidOperationException($"Map {name} missing");

        byte[] Lump(int offset)
        {
            return assets.Wad.Get(marker + offset);
        }

        LoadVertices(Lump(4));
        LoadSectors(assets, Lump(8));
        LoadSides(assets, Lump(3));
        LoadLines(Lump(2));
        LoadSegs(Lump(5));
        LoadSubsectors(Lump(6));
        LoadNodes(Lump(7));
        LoadThings(Lump(1));
        Reject = Lump(9);
        LoadBlockmap(Lump(10));
        GroupLines();

        var number = 0;

        foreach (var c in name)
        {
            if (c >= '0' && c <= '9')
                number = number * 10 + (c - '0');
        }

        SkyTexture = assets.Texture(number < 12 ? "SKY1" : number < 21 ? "SKY2" : "SKY3");

        if (SkyTexture < 0)
            SkyTexture = assets.Texture("SKY1");
    }

    private void LoadVertices(byte[] data)
    {
        Vertices = new DeltaVertex[data.Length / 4];

        for (var i = 0; i < Vertices.Length; i++)
        {
            Vertices[i] = new DeltaVertex
            {
                X = DeltaWad.ReadShort(data, i * 4) << DeltaMath.FracBits,
                Y = DeltaWad.ReadShort(data, i * 4 + 2) << DeltaMath.FracBits,
            };
        }
    }

    private void LoadSectors(DeltaAssets assets, byte[] data)
    {
        Sectors = new DeltaSector[data.Length / 26];

        for (var i = 0; i < Sectors.Length; i++)
        {
            var p = i * 26;
            Sectors[i] = new DeltaSector
            {
                Index = i,
                FloorHeight = DeltaWad.ReadShort(data, p) << DeltaMath.FracBits,
                CeilingHeight = DeltaWad.ReadShort(data, p + 2) << DeltaMath.FracBits,
                FloorPic = assets.Flat(DeltaWad.ReadName(data, p + 4)),
                CeilingPic = assets.Flat(DeltaWad.ReadName(data, p + 12)),
                LightLevel = DeltaWad.ReadShort(data, p + 20),
                Special = DeltaWad.ReadShort(data, p + 22),
                Tag = DeltaWad.ReadShort(data, p + 24),
            };
        }
    }

    private void LoadSides(DeltaAssets assets, byte[] data)
    {
        Sides = new DeltaSide[data.Length / 30];

        for (var i = 0; i < Sides.Length; i++)
        {
            var p = i * 30;
            var sector = DeltaWad.ReadShort(data, p + 28);

            Sides[i] = new DeltaSide
            {
                TextureOffset = DeltaWad.ReadShort(data, p) << DeltaMath.FracBits,
                RowOffset = DeltaWad.ReadShort(data, p + 2) << DeltaMath.FracBits,
                TopTexture = assets.Texture(DeltaWad.ReadName(data, p + 4)),
                BottomTexture = assets.Texture(DeltaWad.ReadName(data, p + 12)),
                MidTexture = assets.Texture(DeltaWad.ReadName(data, p + 20)),
                Sector = Sectors[Math.Clamp((int) sector, 0, Sectors.Length - 1)],
            };
        }
    }

    private void LoadLines(byte[] data)
    {
        Lines = new DeltaLine[data.Length / 14];

        for (var i = 0; i < Lines.Length; i++)
        {
            var p = i * 14;
            var v1 = Vertices[DeltaWad.ReadUShort(data, p)];
            var v2 = Vertices[DeltaWad.ReadUShort(data, p + 2)];
            var right = DeltaWad.ReadUShort(data, p + 10);
            var left = DeltaWad.ReadUShort(data, p + 12);

            var line = new DeltaLine
            {
                Index = i,
                V1 = v1,
                V2 = v2,
                Dx = v2.X - v1.X,
                Dy = v2.Y - v1.Y,
                Flags = DeltaWad.ReadShort(data, p + 4),
                Special = DeltaWad.ReadShort(data, p + 6),
                Tag = DeltaWad.ReadShort(data, p + 8),
                Front = Sides[right < Sides.Length ? right : 0],
                Back = left != 0xFFFF && left < Sides.Length ? Sides[left] : null,
                MinX = Math.Min(v1.X, v2.X),
                MaxX = Math.Max(v1.X, v2.X),
                MinY = Math.Min(v1.Y, v2.Y),
                MaxY = Math.Max(v1.Y, v2.Y),
            };

            line.FrontSector = line.Front.Sector;
            line.BackSector = line.Back?.Sector;
            Lines[i] = line;
        }
    }

    private void LoadSegs(byte[] data)
    {
        Segs = new DeltaSeg[data.Length / 12];

        for (var i = 0; i < Segs.Length; i++)
        {
            var p = i * 12;
            var line = Lines[DeltaWad.ReadUShort(data, p + 6)];
            var side = DeltaWad.ReadShort(data, p + 8);

            var seg = new DeltaSeg
            {
                V1 = Vertices[DeltaWad.ReadUShort(data, p)],
                V2 = Vertices[DeltaWad.ReadUShort(data, p + 2)],
                Offset = DeltaWad.ReadShort(data, p + 10) << DeltaMath.FracBits,
                Line = line,
                Side = side == 0 ? line.Front : line.Back ?? line.Front,
            };

            seg.FrontSector = seg.Side.Sector;
            seg.BackSector = side == 0 ? line.Back?.Sector : line.Front.Sector;

            if (line.Back == null)
                seg.BackSector = null;

            Segs[i] = seg;
        }
    }

    private void LoadSubsectors(byte[] data)
    {
        Subsectors = new DeltaSubsector[data.Length / 4];

        for (var i = 0; i < Subsectors.Length; i++)
        {
            var count = DeltaWad.ReadUShort(data, i * 4);
            var first = DeltaWad.ReadUShort(data, i * 4 + 2);

            Subsectors[i] = new DeltaSubsector
            {
                FirstSeg = first,
                SegCount = count,
                Sector = Segs.Length > first ? Segs[first].FrontSector : Sectors[0],
            };
        }
    }

    private void LoadNodes(byte[] data)
    {
        Nodes = new DeltaNode[data.Length / 28];

        for (var i = 0; i < Nodes.Length; i++)
        {
            var p = i * 28;
            var node = new DeltaNode
            {
                X = DeltaWad.ReadShort(data, p) << DeltaMath.FracBits,
                Y = DeltaWad.ReadShort(data, p + 2) << DeltaMath.FracBits,
                Dx = DeltaWad.ReadShort(data, p + 4) << DeltaMath.FracBits,
                Dy = DeltaWad.ReadShort(data, p + 6) << DeltaMath.FracBits,
            };

            for (var b = 0; b < 8; b++)
            {
                node.Bounds[b] = DeltaWad.ReadShort(data, p + 8 + b * 2) << DeltaMath.FracBits;
            }

            node.Children[0] = DeltaWad.ReadUShort(data, p + 24);
            node.Children[1] = DeltaWad.ReadUShort(data, p + 26);
            Nodes[i] = node;
        }
    }

    private void LoadThings(byte[] data)
    {
        Things = new DeltaMapThing[data.Length / 10];

        for (var i = 0; i < Things.Length; i++)
        {
            var p = i * 10;
            Things[i] = new DeltaMapThing(
                DeltaWad.ReadShort(data, p) << DeltaMath.FracBits,
                DeltaWad.ReadShort(data, p + 2) << DeltaMath.FracBits,
                DeltaWad.ReadShort(data, p + 4),
                DeltaWad.ReadShort(data, p + 6),
                DeltaWad.ReadShort(data, p + 8));
        }
    }

    private void LoadBlockmap(byte[] data)
    {
        BlockOriginX = DeltaWad.ReadShort(data, 0) << DeltaMath.FracBits;
        BlockOriginY = DeltaWad.ReadShort(data, 2) << DeltaMath.FracBits;
        BlockWidth = DeltaWad.ReadShort(data, 4);
        BlockHeight = DeltaWad.ReadShort(data, 6);

        var count = BlockWidth * BlockHeight;
        BlockLines = new int[count][];
        BlockThings = new List<DeltaMobj>[count];

        var list = new List<int>();

        for (var i = 0; i < count; i++)
        {
            BlockThings[i] = new List<DeltaMobj>();

            var offset = DeltaWad.ReadUShort(data, 8 + i * 2) * 2;
            list.Clear();

            for (var p = offset + 2; p + 1 < data.Length; p += 2)
            {
                var line = DeltaWad.ReadShort(data, p);

                if (line == -1)
                    break;

                if (line >= 0 && line < Lines.Length)
                    list.Add(line);
            }

            BlockLines[i] = list.ToArray();
        }
    }

    private void GroupLines()
    {
        foreach (var line in Lines)
        {
            line.FrontSector.Lines.Add(line);

            if (line.BackSector != null && line.BackSector != line.FrontSector)
                line.BackSector.Lines.Add(line);
        }

        foreach (var sector in Sectors)
        {
            sector.MinX = int.MaxValue;
            sector.MinY = int.MaxValue;
            sector.MaxX = int.MinValue;
            sector.MaxY = int.MinValue;

            foreach (var line in sector.Lines)
            {
                sector.MinX = Math.Min(sector.MinX, line.MinX);
                sector.MinY = Math.Min(sector.MinY, line.MinY);
                sector.MaxX = Math.Max(sector.MaxX, line.MaxX);
                sector.MaxY = Math.Max(sector.MaxY, line.MaxY);
            }

            if (sector.Lines.Count == 0)
            {
                sector.MinX = 0;
                sector.MinY = 0;
                sector.MaxX = 0;
                sector.MaxY = 0;
            }

            sector.CenterX = (int) (((long) sector.MinX + sector.MaxX) / 2);
            sector.CenterY = (int) (((long) sector.MinY + sector.MaxY) / 2);
        }
    }

    public static bool PointOnNodeSide(int x, int y, DeltaNode node)
    {
        if (node.Dx == 0)
            return x <= node.X ? node.Dy > 0 : node.Dy < 0;

        if (node.Dy == 0)
            return y <= node.Y ? node.Dx < 0 : node.Dx > 0;

        var dx = (long) (x - node.X);
        var dy = (long) (y - node.Y);
        var left = (node.Dy >> DeltaMath.FracBits) * dx;
        var right = dy * (node.Dx >> DeltaMath.FracBits);
        return right >= left;
    }

    public DeltaSubsector PointInSubsector(int x, int y)
    {
        if (Nodes.Length == 0)
            return Subsectors[0];

        var node = Nodes.Length - 1;

        while ((node & DeltaNode.SubsectorFlag) == 0)
        {
            var n = Nodes[node];
            node = n.Children[PointOnNodeSide(x, y, n) ? 1 : 0];
        }

        return Subsectors[node & ~DeltaNode.SubsectorFlag];
    }

    public static int PointOnLineSide(int x, int y, DeltaLine line)
    {
        if (line.Dx == 0)
            return x <= line.V1.X ? (line.Dy > 0 ? 1 : 0) : (line.Dy < 0 ? 1 : 0);

        if (line.Dy == 0)
            return y <= line.V1.Y ? (line.Dx < 0 ? 1 : 0) : (line.Dx > 0 ? 1 : 0);

        var dx = (long) (x - line.V1.X);
        var dy = (long) (y - line.V1.Y);
        var left = (line.Dy >> DeltaMath.FracBits) * dx;
        var right = dy * (line.Dx >> DeltaMath.FracBits);
        return right < left ? 0 : 1;
    }

    public static int BoxOnLineSide(int left, int right, int bottom, int top, DeltaLine line)
    {
        int p1;
        int p2;

        if (line.Dy == 0)
        {
            p1 = top > line.V1.Y ? 1 : 0;
            p2 = bottom > line.V1.Y ? 1 : 0;

            if (line.Dx < 0)
            {
                p1 ^= 1;
                p2 ^= 1;
            }
        }
        else if (line.Dx == 0)
        {
            p1 = right < line.V1.X ? 1 : 0;
            p2 = left < line.V1.X ? 1 : 0;

            if (line.Dy < 0)
            {
                p1 ^= 1;
                p2 ^= 1;
            }
        }
        else if ((line.Dy > 0) == (line.Dx > 0))
        {
            p1 = PointOnLineSide(left, top, line);
            p2 = PointOnLineSide(right, bottom, line);
        }
        else
        {
            p1 = PointOnLineSide(right, top, line);
            p2 = PointOnLineSide(left, bottom, line);
        }

        return p1 == p2 ? p1 : -1;
    }

    public bool Rejected(DeltaSector a, DeltaSector b)
    {
        var bit = a.Index * Sectors.Length + b.Index;
        var index = bit >> 3;

        if (index >= Reject.Length)
            return false;

        return (Reject[index] & (1 << (bit & 7))) != 0;
    }

    public int BlockX(int x)
    {
        return (int) (((long) x - BlockOriginX) >> BlockShift);
    }

    public int BlockY(int y)
    {
        return (int) (((long) y - BlockOriginY) >> BlockShift);
    }

    public bool ValidBlock(int bx, int by)
    {
        return bx >= 0 && by >= 0 && bx < BlockWidth && by < BlockHeight;
    }
}
