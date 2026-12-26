namespace Content.Client.ADT.Arena.Delta.Engine;

public static class DeltaMath
{
    public const int FracBits = 16;
    public const int FracUnit = 1 << FracBits;

    public const uint Ang45 = 0x20000000;
    public const uint Ang90 = 0x40000000;
    public const uint Ang180 = 0x80000000;
    public const uint Ang270 = 0xC0000000;

    public const int FineAngles = 8192;
    public const int FineMask = FineAngles - 1;
    public const int AngleToFineShift = 19;

    public const int SlopeRange = 2048;

    public static int[] FineSine = new int[FineAngles + FineAngles / 4];
    public static uint[] TanToAngle = new uint[SlopeRange + 1];

    public static void Load(byte[] data)
    {
        var pos = 0;

        for (var i = 0; i < FineSine.Length; i++)
        {
            FineSine[i] = DeltaWad.ReadInt(data, pos);
            pos += 4;
        }

        for (var i = 0; i < TanToAngle.Length; i++)
        {
            TanToAngle[i] = (uint) DeltaWad.ReadInt(data, pos);
            pos += 4;
        }
    }

    public static int Sin(uint angle)
    {
        return FineSine[angle >> AngleToFineShift];
    }

    public static int Cos(uint angle)
    {
        return FineSine[(angle >> AngleToFineShift) + FineAngles / 4];
    }

    public static int FineSin(int fine)
    {
        return FineSine[fine & FineMask];
    }

    public static int FineCos(int fine)
    {
        return FineSine[(fine & FineMask) + FineAngles / 4];
    }

    public static int Mul(int a, int b)
    {
        return (int) (((long) a * b) >> FracBits);
    }

    public static int Div(int a, int b)
    {
        if ((Math.Abs((long) a) >> 14) >= Math.Abs((long) b))
            return (a ^ b) < 0 ? int.MinValue : int.MaxValue;

        return (int) (((long) a << FracBits) / b);
    }

    public static int Units(int units)
    {
        return units << FracBits;
    }

    public static int ApproxDistance(int dx, int dy)
    {
        dx = Math.Abs(dx);
        dy = Math.Abs(dy);

        if (dx < dy)
            return dx + dy - (dx >> 1);

        return dx + dy - (dy >> 1);
    }

    private static int SlopeDiv(long num, long den)
    {
        if (den < 512)
            return SlopeRange;

        var ans = (num << 3) / (den >> 8);
        return ans <= SlopeRange ? (int) ans : SlopeRange;
    }

    public static uint PointToAngle(int dx, int dy)
    {
        if (dx == 0 && dy == 0)
            return 0;

        long x = dx;
        long y = dy;

        if (x >= 0)
        {
            if (y >= 0)
            {
                if (x > y)
                    return TanToAngle[SlopeDiv(y, x)];

                return Ang90 - 1 - TanToAngle[SlopeDiv(x, y)];
            }

            y = -y;

            if (x > y)
                return 0u - TanToAngle[SlopeDiv(y, x)];

            return Ang270 + TanToAngle[SlopeDiv(x, y)];
        }

        x = -x;

        if (y >= 0)
        {
            if (x > y)
                return Ang180 - 1 - TanToAngle[SlopeDiv(y, x)];

            return Ang90 + TanToAngle[SlopeDiv(x, y)];
        }

        y = -y;

        if (x > y)
            return Ang180 + TanToAngle[SlopeDiv(y, x)];

        return Ang270 - 1 - TanToAngle[SlopeDiv(x, y)];
    }
}

public sealed class DeltaRandom
{
    private uint _state;

    public DeltaRandom(uint seed)
    {
        Seed(seed);
    }

    public void Seed(uint seed)
    {
        _state = seed == 0 ? 0x9E3779B9u : seed;
    }

    public int Next()
    {
        var x = _state;
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        _state = x;
        return (int) (x >> 24);
    }

    public int Sub()
    {
        return Next() - Next();
    }
}
