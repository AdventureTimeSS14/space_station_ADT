namespace Content.Client.ADT.Arena.Delta.Engine;

public sealed class DeltaWad
{
    public readonly byte[] Data;
    public readonly List<DeltaLump> Lumps = new();

    private readonly Dictionary<string, int> _index = new();

    public DeltaWad(byte[] data)
    {
        Data = data;

        if (data.Length < 12 || data[1] != 'W' || data[2] != 'A' || data[3] != 'D')
            throw new InvalidOperationException("Not a WAD file");

        var count = ReadInt(data, 4);
        var directory = ReadInt(data, 8);

        for (var i = 0; i < count; i++)
        {
            var entry = directory + i * 16;
            var lump = new DeltaLump(ReadName(data, entry + 8), ReadInt(data, entry), ReadInt(data, entry + 4));
            Lumps.Add(lump);
            _index[lump.Name] = i;
        }
    }

    public int Find(string name)
    {
        return _index.TryGetValue(name, out var index) ? index : -1;
    }

    public byte[]? Get(string name)
    {
        var index = Find(name);
        return index < 0 ? null : Get(index);
    }

    public byte[] Get(int index)
    {
        var lump = Lumps[index];
        var result = new byte[lump.Size];
        Array.Copy(Data, lump.Offset, result, 0, lump.Size);
        return result;
    }

    public List<int> Section(string start, string end)
    {
        var result = new List<int>();
        var inside = false;

        for (var i = 0; i < Lumps.Count; i++)
        {
            var name = Lumps[i].Name;

            if (name == start)
            {
                inside = true;
                continue;
            }

            if (name == end)
            {
                inside = false;
                continue;
            }

            if (inside && Lumps[i].Size > 0)
                result.Add(i);
        }

        return result;
    }

    public static int ReadInt(byte[] data, int pos)
    {
        return data[pos] | data[pos + 1] << 8 | data[pos + 2] << 16 | data[pos + 3] << 24;
    }

    public static short ReadShort(byte[] data, int pos)
    {
        return (short) (data[pos] | data[pos + 1] << 8);
    }

    public static ushort ReadUShort(byte[] data, int pos)
    {
        return (ushort) (data[pos] | data[pos + 1] << 8);
    }

    public static string ReadName(byte[] data, int pos)
    {
        var chars = new char[8];
        var length = 0;

        for (var i = 0; i < 8; i++)
        {
            var c = data[pos + i];

            if (c == 0)
                break;

            chars[length++] = char.ToUpperInvariant((char) c);
        }

        return new string(chars, 0, length);
    }
}

public readonly record struct DeltaLump(string Name, int Offset, int Size);
