namespace Content.Client.ADT.Arena.Delta.Engine;

public sealed class DeltaMobj
{
    public int Id;
    public DeltaThingDef Def = default!;
    public int X;
    public int Y;
    public int Z;
    public uint Angle;
    public int MomX;
    public int MomY;
    public int MomZ;
    public int Radius;
    public int Height;
    public int FloorZ;
    public int CeilingZ;
    public DeltaFlags Flags;
    public int Health;
    public int State;
    public int Tics;
    public int Sprite;
    public int Frame;
    public bool Bright;
    public DeltaMobj? Target;
    public DeltaMobj? Tracer;
    public int ReactionTime;
    public int Threshold;
    public int MoveDir;
    public int MoveCount;
    public DeltaSubsector Subsector = default!;
    public DeltaPlayer? Player;
    public bool Removed;
    public int BlockIndex = -1;
    public int ValidCount;
    public int SpawnFlags;
    public int SpawnX;
    public int SpawnY;

    public DeltaSector Sector => Subsector.Sector;
}

public sealed class DeltaPsprite
{
    public int State = -1;
    public int Tics;
    public int Sx = DeltaMath.FracUnit;
    public int Sy = 32 * DeltaMath.FracUnit;
}

public sealed class DeltaPlayer
{
    public const int ViewHeight = 41 * DeltaMath.FracUnit;

    public DeltaMobj Mo = default!;
    public bool Dead;
    public int ViewZ;
    public int ViewHeightCurrent = ViewHeight;
    public int DeltaViewHeight;
    public int Bob;
    public int Health = 100;
    public int Armor;
    public int ArmorType;
    public readonly bool[] Weapons = new bool[9];
    public readonly int[] Ammo = new int[4];
    public readonly int[] MaxAmmo = new int[4];
    public bool Backpack;
    public readonly bool[] Cards = new bool[6];
    public DeltaWeapon ReadyWeapon = DeltaWeapon.Pistol;
    public DeltaWeapon? PendingWeapon;
    public readonly DeltaPsprite Weapon = new();
    public readonly DeltaPsprite Flash = new();
    public bool AttackDown;
    public bool UseDown;
    public int Refire;
    public int DamageCount;
    public int BonusCount;
    public int ExtraLight;
    public DeltaMobj? Attacker;
    public int Invulnerability;
    public int Strength;
    public int Invisibility;
    public int IronFeet;
    public int LightAmp;
    public int Kills;
    public int Items;
    public int Secrets;
    public int DeadTics;
    public string? Message;
    public int MessageTics;
    public int MessageCount;

    public void Reset()
    {
        Health = 100;
        Armor = 0;
        ArmorType = 0;
        Backpack = false;
        Array.Clear(Weapons);
        Array.Clear(Ammo);
        Array.Clear(Cards);

        for (var i = 0; i < 4; i++)
        {
            MaxAmmo[i] = DeltaInfo.MaxAmmo[i];
        }

        Weapons[(int) DeltaWeapon.Fist] = true;
        Weapons[(int) DeltaWeapon.Pistol] = true;
        Ammo[(int) DeltaAmmo.Clip] = 50;
        ReadyWeapon = DeltaWeapon.Pistol;
        Strength = 0;
    }

    public void Copy(DeltaPlayer other)
    {
        Health = other.Health;
        Armor = other.Armor;
        ArmorType = other.ArmorType;
        Backpack = other.Backpack;
        Array.Copy(other.Weapons, Weapons, Weapons.Length);
        Array.Copy(other.Ammo, Ammo, Ammo.Length);
        Array.Copy(other.MaxAmmo, MaxAmmo, MaxAmmo.Length);
        ReadyWeapon = other.ReadyWeapon;
        Strength = other.Strength;
    }
}

public struct DeltaCommand
{
    public const int Size = 5;

    public const byte Attack = 1;
    public const byte Use = 2;
    public const byte Change = 4;

    public sbyte Forward;
    public sbyte Side;
    public short Turn;
    public byte Buttons;

    public int WeaponSlot => Buttons >> 3;

    public void Write(byte[] data, int pos)
    {
        data[pos] = (byte) Forward;
        data[pos + 1] = (byte) Side;
        data[pos + 2] = (byte) (Turn & 0xFF);
        data[pos + 3] = (byte) ((Turn >> 8) & 0xFF);
        data[pos + 4] = Buttons;
    }

    public static DeltaCommand Read(byte[] data, int pos)
    {
        return new DeltaCommand
        {
            Forward = (sbyte) data[pos],
            Side = (sbyte) data[pos + 1],
            Turn = (short) (data[pos + 2] | data[pos + 3] << 8),
            Buttons = data[pos + 4],
        };
    }
}

public readonly record struct DeltaSound(string Name, int X, int Y, bool Local);
