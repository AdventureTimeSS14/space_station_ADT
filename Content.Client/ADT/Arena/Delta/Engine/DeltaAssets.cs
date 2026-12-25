namespace Content.Client.ADT.Arena.Delta.Engine;

public sealed class DeltaPicture
{
    public int Width;
    public int Height;
    public int LeftOffset;
    public int TopOffset;
    public byte[] Pixels = Array.Empty<byte>();
    public bool[] Opaque = Array.Empty<bool>();

    public static DeltaPicture Parse(byte[] data)
    {
        if (data.Length < 8)
            return new DeltaPicture();

        var picture = new DeltaPicture
        {
            Width = DeltaWad.ReadShort(data, 0),
            Height = DeltaWad.ReadShort(data, 2),
            LeftOffset = DeltaWad.ReadShort(data, 4),
            TopOffset = DeltaWad.ReadShort(data, 6),
        };

        if (picture.Width <= 0 || picture.Height <= 0 || picture.Width > 2048 || picture.Height > 2048 || 8 + picture.Width * 4 > data.Length)
        {
            picture.Width = 0;
            picture.Height = 0;
            return picture;
        }

        var w = picture.Width;
        var h = picture.Height;
        picture.Pixels = new byte[w * h];
        picture.Opaque = new bool[w * h];

        for (var x = 0; x < picture.Width; x++)
        {
            var pos = DeltaWad.ReadInt(data, 8 + x * 4);
            var top = -1;

            while (pos >= 0 && pos + 3 < data.Length)
            {
                var delta = data[pos];

                if (delta == 255)
                    break;

                top = delta <= top ? top + delta : delta;

                var length = data[pos + 1];
                var src = pos + 3;

                for (var i = 0; i < length; i++)
                {
                    var y = top + i;

                    if (y < 0 || y >= picture.Height || src + i >= data.Length)
                        continue;

                    picture.Pixels[x * h + y] = data[src + i];
                    picture.Opaque[x * h + y] = true;
                }

                pos += length + 4;
            }
        }

        return picture;
    }
}

public sealed class DeltaTexture
{
    public string Name = string.Empty;
    public int Width;
    public int Height;
    public byte[] Pixels = Array.Empty<byte>();
    public bool[] Opaque = Array.Empty<bool>();
    public bool Masked;
}

public sealed class DeltaSpriteFrame
{
    public bool Rotates;
    public DeltaPicture?[] Pictures = new DeltaPicture?[8];
    public bool[] Flip = new bool[8];
}

public sealed class DeltaSprite
{
    public readonly List<DeltaSpriteFrame?> Frames = new();

    public DeltaSpriteFrame? Get(int frame)
    {
        return frame >= 0 && frame < Frames.Count ? Frames[frame] : null;
    }
}

public sealed class DeltaAnim
{
    public bool Flat;
    public int First;
    public int Count;
}

public sealed class DeltaAssets
{
    public const int Palettes = 14;
    public const int Colormaps = 34;

    public readonly DeltaWad Wad;

    public readonly byte[] Palette;
    public readonly byte[] Colormap;

    public readonly List<DeltaTexture> Textures = new();
    public readonly Dictionary<string, int> TextureIndex = new();

    public readonly List<byte[]> Flats = new();
    public readonly List<string> FlatNames = new();
    public readonly Dictionary<string, int> FlatIndex = new();

    public readonly Dictionary<string, DeltaSprite> Sprites = new();
    public readonly Dictionary<string, DeltaPicture> Graphics = new();

    public readonly List<DeltaAnim> Anims = new();
    public readonly Dictionary<int, int> Switches = new();

    public int[] TextureTranslation = Array.Empty<int>();
    public int[] FlatTranslation = Array.Empty<int>();

    public int SkyFlat = -1;

    private static readonly string[][] AnimTextures =
    {
        new[] { "BLODGR1", "BLODGR4" },
        new[] { "SLADRIP1", "SLADRIP3" },
        new[] { "BLODRIP1", "BLODRIP4" },
        new[] { "FIREWALA", "FIREWALL" },
        new[] { "GSTFONT1", "GSTFONT3" },
        new[] { "FIRELAVA", "FIRELAV3" },
        new[] { "FIREMAG1", "FIREMAG3" },
        new[] { "FIREBLU1", "FIREBLU2" },
        new[] { "ROCKRED1", "ROCKRED3" },
        new[] { "BFALL1", "BFALL4" },
        new[] { "SFALL1", "SFALL4" },
        new[] { "WFALL1", "WFALL4" },
        new[] { "DBRAIN1", "DBRAIN4" },
    };

    private static readonly string[][] AnimFlats =
    {
        new[] { "NUKAGE1", "NUKAGE3" },
        new[] { "FWATER1", "FWATER4" },
        new[] { "SWATER1", "SWATER4" },
        new[] { "LAVA1", "LAVA4" },
        new[] { "BLOOD1", "BLOOD3" },
        new[] { "RROCK05", "RROCK08" },
        new[] { "SLIME01", "SLIME04" },
        new[] { "SLIME05", "SLIME08" },
        new[] { "SLIME09", "SLIME12" },
    };

    public DeltaAssets(DeltaWad wad)
    {
        Wad = wad;

        Palette = wad.Get("PLAYPAL") ?? throw new InvalidOperationException("PLAYPAL missing");
        Colormap = wad.Get("COLORMAP") ?? throw new InvalidOperationException("COLORMAP missing");

        DeltaMath.Load(wad.Get("DLTTRIG") ?? throw new InvalidOperationException("DLTTRIG missing"));

        LoadFlats();
        LoadTextures();
        LoadSprites();
        LoadAnims();
        LoadSwitches();
    }

    private void LoadFlats()
    {
        foreach (var index in Wad.Section("F_START", "F_END"))
        {
            var data = Wad.Get(index);

            if (data.Length < 4096)
                continue;

            FlatIndex[Wad.Lumps[index].Name] = Flats.Count;
            FlatNames.Add(Wad.Lumps[index].Name);
            Flats.Add(data);
        }

        FlatTranslation = new int[Flats.Count];

        for (var i = 0; i < FlatTranslation.Length; i++)
        {
            FlatTranslation[i] = i;
        }

        SkyFlat = FlatIndex.TryGetValue("F_SKY1", out var sky) ? sky : -1;
    }

    private void LoadTextures()
    {
        var pnames = Wad.Get("PNAMES");
        var texture1 = Wad.Get("TEXTURE1");

        if (pnames == null || texture1 == null)
            return;

        var patchCount = DeltaWad.ReadInt(pnames, 0);
        var patches = new DeltaPicture?[patchCount];

        for (var i = 0; i < patchCount; i++)
        {
            var data = Wad.Get(DeltaWad.ReadName(pnames, 4 + i * 8));
            patches[i] = data == null ? null : DeltaPicture.Parse(data);
        }

        var count = DeltaWad.ReadInt(texture1, 0);

        for (var i = 0; i < count; i++)
        {
            var offset = DeltaWad.ReadInt(texture1, 4 + i * 4);
            var texture = new DeltaTexture
            {
                Name = DeltaWad.ReadName(texture1, offset),
                Width = Math.Max(1, (int) DeltaWad.ReadShort(texture1, offset + 12)),
                Height = Math.Max(1, (int) DeltaWad.ReadShort(texture1, offset + 14)),
            };

            texture.Pixels = new byte[texture.Width * texture.Height];
            texture.Opaque = new bool[texture.Width * texture.Height];

            var patchesInTexture = DeltaWad.ReadShort(texture1, offset + 20);

            for (var p = 0; p < patchesInTexture; p++)
            {
                var entry = offset + 22 + p * 10;
                var originX = DeltaWad.ReadShort(texture1, entry);
                var originY = DeltaWad.ReadShort(texture1, entry + 2);
                var patchIndex = DeltaWad.ReadShort(texture1, entry + 4);

                if (patchIndex < 0 || patchIndex >= patches.Length || patches[patchIndex] is not { } patch)
                    continue;

                Blit(texture, patch, originX, originY);
            }

            foreach (var opaque in texture.Opaque)
            {
                if (opaque)
                    continue;

                texture.Masked = true;
                break;
            }

            TextureIndex[texture.Name] = Textures.Count;
            Textures.Add(texture);
        }

        TextureTranslation = new int[Textures.Count];

        for (var i = 0; i < TextureTranslation.Length; i++)
        {
            TextureTranslation[i] = i;
        }
    }

    private static void Blit(DeltaTexture texture, DeltaPicture patch, int originX, int originY)
    {
        var ph = Math.Max(1, patch.Height);

        for (var x = 0; x < patch.Width; x++)
        {
            var tx = originX + x;

            if (tx < 0 || tx >= texture.Width)
                continue;

            for (var y = 0; y < patch.Height; y++)
            {
                var ty = originY + y;

                if (ty < 0 || ty >= texture.Height || !patch.Opaque[x * ph + y])
                    continue;

                texture.Pixels[tx * texture.Height + ty] = patch.Pixels[x * ph + y];
                texture.Opaque[tx * texture.Height + ty] = true;
            }
        }
    }

    private void LoadSprites()
    {
        foreach (var index in Wad.Section("S_START", "S_END"))
        {
            var name = Wad.Lumps[index].Name;

            if (name.Length < 6)
                continue;

            var picture = DeltaPicture.Parse(Wad.Get(index));
            var prefix = name.Substring(0, 4);

            if (!Sprites.TryGetValue(prefix, out var sprite))
            {
                sprite = new DeltaSprite();
                Sprites[prefix] = sprite;
            }

            AddFrame(sprite, name[4] - 'A', name[5] - '0', picture, false);

            if (name.Length >= 8)
                AddFrame(sprite, name[6] - 'A', name[7] - '0', picture, true);
        }

        var marker = Wad.Find("P_START");

        for (var i = 0; i < Wad.Lumps.Count && (marker < 0 || i < marker); i++)
        {
            var lump = Wad.Lumps[i];

            if (!lump.Name.StartsWith("ST") || lump.Size < 8 || Graphics.ContainsKey(lump.Name))
                continue;

            Graphics[lump.Name] = DeltaPicture.Parse(Wad.Get(i));
        }
    }

    private static void AddFrame(DeltaSprite sprite, int frame, int rotation, DeltaPicture picture, bool flip)
    {
        if (frame < 0 || frame > 28 || rotation < 0 || rotation > 8)
            return;

        while (sprite.Frames.Count <= frame)
        {
            sprite.Frames.Add(null);
        }

        var entry = sprite.Frames[frame] ??= new DeltaSpriteFrame();

        if (rotation == 0)
        {
            entry.Rotates = false;

            for (var r = 0; r < 8; r++)
            {
                entry.Pictures[r] = picture;
                entry.Flip[r] = flip;
            }

            return;
        }

        entry.Rotates = true;
        entry.Pictures[rotation - 1] = picture;
        entry.Flip[rotation - 1] = flip;
    }

    private void LoadAnims()
    {
        foreach (var pair in AnimTextures)
        {
            if (!TextureIndex.TryGetValue(pair[0], out var first) || !TextureIndex.TryGetValue(pair[1], out var last) || last <= first)
                continue;

            Anims.Add(new DeltaAnim
            {
                Flat = false,
                First = first,
                Count = last - first + 1,
            });
        }

        foreach (var pair in AnimFlats)
        {
            if (!FlatIndex.TryGetValue(pair[0], out var first) || !FlatIndex.TryGetValue(pair[1], out var last) || last <= first)
                continue;

            Anims.Add(new DeltaAnim
            {
                Flat = true,
                First = first,
                Count = last - first + 1,
            });
        }
    }

    private void LoadSwitches()
    {
        foreach (var (name, index) in TextureIndex)
        {
            if (!name.StartsWith("SW1"))
                continue;

            if (!TextureIndex.TryGetValue("SW2" + name.Substring(3), out var other))
                continue;

            Switches[index] = other;
            Switches[other] = index;
        }
    }

    public void Animate(int time)
    {
        foreach (var anim in Anims)
        {
            for (var i = 0; i < anim.Count; i++)
            {
                var frame = anim.First + (i + time / 8) % anim.Count;

                if (anim.Flat)
                    FlatTranslation[anim.First + i] = frame;
                else
                    TextureTranslation[anim.First + i] = frame;
            }
        }
    }

    public int Texture(string name)
    {
        if (name.Length == 0 || name == "-")
            return -1;

        return TextureIndex.TryGetValue(name, out var index) ? index : -1;
    }

    public int Flat(string name)
    {
        return FlatIndex.TryGetValue(name, out var index) ? index : 0;
    }

    public DeltaPicture? Graphic(string name)
    {
        return Graphics.TryGetValue(name, out var picture) ? picture : null;
    }
}
