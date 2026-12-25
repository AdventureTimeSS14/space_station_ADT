namespace Content.Client.ADT.Arena.Delta.Engine;

[Flags]
public enum DeltaFlags
{
    None = 0,
    Special = 1 << 0,
    Solid = 1 << 1,
    Shootable = 1 << 2,
    NoBlockmap = 1 << 3,
    Ambush = 1 << 4,
    JustHit = 1 << 5,
    JustAttacked = 1 << 6,
    SpawnCeiling = 1 << 7,
    NoGravity = 1 << 8,
    Dropoff = 1 << 9,
    Pickup = 1 << 10,
    NoClip = 1 << 11,
    Float = 1 << 12,
    Missile = 1 << 13,
    Dropped = 1 << 14,
    Shadow = 1 << 15,
    NoBlood = 1 << 16,
    Corpse = 1 << 17,
    CountKill = 1 << 18,
    CountItem = 1 << 19,
    SkullFly = 1 << 20,
    Hidden = 1 << 21,
}

public enum DeltaAction : byte
{
    None,
    Look,
    Chase,
    FaceTarget,
    PosAttack,
    SPosAttack,
    CPosAttack,
    CPosRefire,
    TroopAttack,
    SargAttack,
    HeadAttack,
    SkullAttack,
    BruisAttack,
    Pain,
    Scream,
    XScream,
    Fall,
    Explode,
    PlayerScream,
    WeaponReady,
    Lower,
    Raise,
    ReFire,
    GunFlash,
    Punch,
    Saw,
    FirePistol,
    FireShotgun,
    FireShotgun2,
    CheckReload,
    OpenShotgun2,
    LoadShotgun2,
    CloseShotgun2,
    FireCGun,
    FireMissile,
    FirePlasma,
    FireBfg,
    BfgSound,
    Light0,
    Light1,
    Light2,
}

public enum DeltaItem : byte
{
    None,
    Clip,
    ClipBox,
    Shells,
    ShellBox,
    Rocket,
    RocketBox,
    Cell,
    CellPack,
    Backpack,
    Stimpack,
    Medikit,
    HealthBonus,
    ArmorBonus,
    GreenArmor,
    BlueArmor,
    Soulsphere,
    Megasphere,
    Invulnerability,
    Berserk,
    Invisibility,
    RadSuit,
    Computer,
    LightAmp,
    BlueCard,
    RedCard,
    YellowCard,
    BlueSkull,
    RedSkull,
    YellowSkull,
    Shotgun,
    SuperShotgun,
    Chaingun,
    Launcher,
    PlasmaGun,
    Chainsaw,
    Bfg,
}

public enum DeltaWeapon : byte
{
    Fist,
    Pistol,
    Shotgun,
    Chaingun,
    Missile,
    Plasma,
    Bfg,
    Chainsaw,
    SuperShotgun,
}

public enum DeltaAmmo : byte
{
    Clip,
    Shell,
    Cell,
    Missile,
    None,
}

public sealed class DeltaState
{
    public int Sprite;
    public int Frame;
    public bool Bright;
    public int Tics;
    public DeltaAction Action;
    public int Next = -1;
}

public sealed class DeltaThingDef
{
    public int DoomEd = -1;
    public int SpawnState = -1;
    public int SeeState = -1;
    public int PainState = -1;
    public int MeleeState = -1;
    public int MissileState = -1;
    public int DeathState = -1;
    public int XDeathState = -1;
    public int SpawnHealth = 1000;
    public int ReactionTime = 8;
    public int PainChance;
    public int Speed;
    public int Radius = 20 << DeltaMath.FracBits;
    public int Height = 16 << DeltaMath.FracBits;
    public int Mass = 100;
    public int Damage;
    public DeltaFlags Flags;
    public string? SeeSound;
    public string? AttackSound;
    public string? PainSound;
    public string? DeathSound;
    public string? ActiveSound;
    public DeltaItem Item;
    public DeltaThingDef? Drop;
}

public sealed class DeltaWeaponDef
{
    public DeltaAmmo Ammo;
    public int Up;
    public int Down;
    public int Ready;
    public int Attack;
    public int Flash = -1;
    public int Cost = 1;
}

public static class DeltaInfo
{
    public static readonly List<DeltaState> States = new();
    public static readonly List<string> SpriteNames = new();
    public static readonly Dictionary<int, DeltaThingDef> ByDoomEd = new();

    public static readonly DeltaWeaponDef[] Weapons = new DeltaWeaponDef[9];

    public static readonly int[] MaxAmmo = { 200, 50, 300, 50 };
    public static readonly int[] ClipAmmo = { 10, 4, 20, 1 };

    public static DeltaThingDef Player = default!;
    public static DeltaThingDef Zombie = default!;
    public static DeltaThingDef Sergeant = default!;
    public static DeltaThingDef Chaingunner = default!;
    public static DeltaThingDef Imp = default!;
    public static DeltaThingDef Demon = default!;
    public static DeltaThingDef LostSoul = default!;
    public static DeltaThingDef Caco = default!;
    public static DeltaThingDef Knight = default!;
    public static DeltaThingDef Baron = default!;
    public static DeltaThingDef Barrel = default!;
    public static DeltaThingDef ImpBall = default!;
    public static DeltaThingDef CacoBall = default!;
    public static DeltaThingDef BaronBall = default!;
    public static DeltaThingDef Rocket = default!;
    public static DeltaThingDef PlasmaBall = default!;
    public static DeltaThingDef BfgBall = default!;
    public static DeltaThingDef Puff = default!;
    public static DeltaThingDef Blood = default!;
    public static DeltaThingDef TeleportFog = default!;
    public static DeltaThingDef DropClip = default!;
    public static DeltaThingDef DropShotgun = default!;
    public static DeltaThingDef DropChaingun = default!;

    public static int PlayerDeadState;

    private static bool _built;

    private readonly struct Chain
    {
        public readonly int First;
        public readonly int Last;

        public Chain(int first, int last)
        {
            First = first;
            Last = last;
        }

        public Chain Then(string sprite, string frames, int tics, DeltaAction action = DeltaAction.None, bool bright = false)
        {
            var next = Add(sprite, frames, tics, action, bright);
            States[Last].Next = next.First;
            return new Chain(First, next.Last);
        }

        public Chain Loop()
        {
            States[Last].Next = First;
            return this;
        }

        public Chain Goto(int state)
        {
            States[Last].Next = state;
            return this;
        }
    }

    private static int SpriteIndex(string name)
    {
        var index = SpriteNames.IndexOf(name);

        if (index >= 0)
            return index;

        SpriteNames.Add(name);
        return SpriteNames.Count - 1;
    }

    private static Chain Add(string sprite, string frames, int tics, DeltaAction action = DeltaAction.None, bool bright = false)
    {
        var first = States.Count;
        var spriteIndex = SpriteIndex(sprite);

        for (var i = 0; i < frames.Length; i++)
        {
            States.Add(new DeltaState
            {
                Sprite = spriteIndex,
                Frame = frames[i] - 'A',
                Bright = bright,
                Tics = tics,
                Action = action,
                Next = States.Count + 1,
            });
        }

        States[States.Count - 1].Next = -1;
        return new Chain(first, States.Count - 1);
    }

    private static int Units(int units)
    {
        return units << DeltaMath.FracBits;
    }

    public static void Build()
    {
        if (_built)
            return;

        _built = true;

        Add("TNT1", "A", -1);

        BuildPlayer();
        BuildMonsters();
        BuildProjectiles();
        BuildItems();
        BuildDecorations();
        BuildWeapons();
    }

    private static DeltaThingDef Register(int doomEd, DeltaThingDef def)
    {
        def.DoomEd = doomEd;

        if (doomEd >= 0)
            ByDoomEd[doomEd] = def;

        return def;
    }

    private static void BuildPlayer()
    {
        var spawn = Add("PLAY", "A", -1);
        var pain = Add("PLAY", "G", 4).Then("PLAY", "G", 4, DeltaAction.Pain).Goto(spawn.First);
        var death = Add("PLAY", "H", 10).Then("PLAY", "I", 10, DeltaAction.PlayerScream).Then("PLAY", "J", 10, DeltaAction.Fall).Then("PLAY", "KLM", 10).Then("PLAY", "N", -1);
        var xdeath = Add("PLAY", "O", 5).Then("PLAY", "P", 5, DeltaAction.XScream).Then("PLAY", "Q", 5, DeltaAction.Fall).Then("PLAY", "RSTUV", 5).Then("PLAY", "W", -1);

        PlayerDeadState = death.Last;

        Player = Register(-1, new DeltaThingDef
        {
            SpawnState = spawn.First,
            SeeState = spawn.First,
            PainState = pain.First,
            DeathState = death.First,
            XDeathState = xdeath.First,
            SpawnHealth = 100,
            PainChance = 255,
            Radius = Units(16),
            Height = Units(56),
            Flags = DeltaFlags.Solid | DeltaFlags.Shootable | DeltaFlags.Dropoff | DeltaFlags.Pickup,
            PainSound = "plpain",
            DeathSound = "pldeth",
        });
    }

    private static DeltaThingDef Humanoid(int doomEd, string sprite, int health, int painChance, DeltaAction attack, int attackTics, string see, string death, int seeTics)
    {
        var spawn = Add(sprite, "AB", 10, DeltaAction.Look).Loop();
        var chase = Add(sprite, "AABBCCDD", seeTics, DeltaAction.Chase).Loop();
        var missile = Add(sprite, "E", 10, DeltaAction.FaceTarget).Then(sprite, "F", attackTics, attack, true).Then(sprite, "E", attackTics).Goto(chase.First);
        var pain = Add(sprite, "G", 3).Then(sprite, "G", 3, DeltaAction.Pain).Goto(chase.First);
        var dead = Add(sprite, "H", 5).Then(sprite, "I", 5, DeltaAction.Scream).Then(sprite, "J", 5, DeltaAction.Fall).Then(sprite, "K", 5).Then(sprite, "L", -1);
        var gib = Add(sprite, "M", 5).Then(sprite, "N", 5, DeltaAction.XScream).Then(sprite, "O", 5, DeltaAction.Fall).Then(sprite, "PQRST", 5).Then(sprite, "U", -1);

        return Register(doomEd, new DeltaThingDef
        {
            SpawnState = spawn.First,
            SeeState = chase.First,
            MissileState = missile.First,
            PainState = pain.First,
            DeathState = dead.First,
            XDeathState = gib.First,
            SpawnHealth = health,
            PainChance = painChance,
            Speed = 8,
            Radius = Units(20),
            Height = Units(56),
            Flags = DeltaFlags.Solid | DeltaFlags.Shootable | DeltaFlags.CountKill,
            SeeSound = see,
            DeathSound = death,
            PainSound = "popain",
            ActiveSound = "posact",
        });
    }

    private static void BuildMonsters()
    {
        Zombie = Humanoid(3004, "POSS", 20, 200, DeltaAction.PosAttack, 8, "posit1", "podth1", 4);
        Zombie.AttackSound = "pistol";
        Sergeant = Humanoid(9, "SPOS", 30, 170, DeltaAction.SPosAttack, 10, "posit2", "podth2", 3);
        Sergeant.AttackSound = "shotgn";

        {
            var spawn = Add("CPOS", "AB", 10, DeltaAction.Look).Loop();
            var chase = Add("CPOS", "AABBCCDD", 3, DeltaAction.Chase).Loop();
            var fire = Add("CPOS", "F", 4, DeltaAction.CPosAttack, true).Then("CPOS", "E", 4, DeltaAction.CPosAttack, true).Then("CPOS", "F", 1, DeltaAction.CPosRefire);
            fire.Goto(fire.First);
            var missile = Add("CPOS", "E", 10, DeltaAction.FaceTarget).Goto(fire.First);
            var pain = Add("CPOS", "G", 3).Then("CPOS", "G", 3, DeltaAction.Pain).Goto(chase.First);
            var dead = Add("CPOS", "H", 5).Then("CPOS", "I", 5, DeltaAction.Scream).Then("CPOS", "J", 5, DeltaAction.Fall).Then("CPOS", "KLM", 5).Then("CPOS", "N", -1);
            var gib = Add("CPOS", "O", 5).Then("CPOS", "P", 5, DeltaAction.XScream).Then("CPOS", "Q", 5, DeltaAction.Fall).Then("CPOS", "RS", 5).Then("CPOS", "T", -1);

            Chaingunner = Register(65, new DeltaThingDef
            {
                SpawnState = spawn.First,
                SeeState = chase.First,
                MissileState = missile.First,
                PainState = pain.First,
                DeathState = dead.First,
                XDeathState = gib.First,
                SpawnHealth = 70,
                PainChance = 170,
                Speed = 8,
                Radius = Units(20),
                Height = Units(56),
                Flags = DeltaFlags.Solid | DeltaFlags.Shootable | DeltaFlags.CountKill,
                SeeSound = "posit2",
                DeathSound = "podth2",
                PainSound = "popain",
                ActiveSound = "posact",
                AttackSound = "shotgn",
            });
        }

        {
            var spawn = Add("TROO", "AB", 10, DeltaAction.Look).Loop();
            var chase = Add("TROO", "AABBCCDD", 3, DeltaAction.Chase).Loop();
            var attack = Add("TROO", "EF", 8, DeltaAction.FaceTarget).Then("TROO", "G", 6, DeltaAction.TroopAttack).Goto(chase.First);
            var pain = Add("TROO", "H", 2).Then("TROO", "H", 2, DeltaAction.Pain).Goto(chase.First);
            var dead = Add("TROO", "I", 8).Then("TROO", "J", 8, DeltaAction.Scream).Then("TROO", "K", 6).Then("TROO", "L", 6, DeltaAction.Fall).Then("TROO", "M", -1);
            var gib = Add("TROO", "N", 5).Then("TROO", "O", 5, DeltaAction.XScream).Then("TROO", "P", 5).Then("TROO", "Q", 5, DeltaAction.Fall).Then("TROO", "RST", 5).Then("TROO", "U", -1);

            Imp = Register(3001, new DeltaThingDef
            {
                SpawnState = spawn.First,
                SeeState = chase.First,
                MeleeState = attack.First,
                MissileState = attack.First,
                PainState = pain.First,
                DeathState = dead.First,
                XDeathState = gib.First,
                SpawnHealth = 60,
                PainChance = 200,
                Speed = 8,
                Radius = Units(20),
                Height = Units(56),
                Flags = DeltaFlags.Solid | DeltaFlags.Shootable | DeltaFlags.CountKill,
                SeeSound = "bgsit1",
                DeathSound = "bgdth1",
                PainSound = "popain",
                ActiveSound = "bgact",
            });
        }

        DeltaThingDef Demonic(int doomEd, DeltaFlags extra)
        {
            var spawn = Add("SARG", "AB", 10, DeltaAction.Look).Loop();
            var chase = Add("SARG", "AABBCCDD", 2, DeltaAction.Chase).Loop();
            var attack = Add("SARG", "EF", 8, DeltaAction.FaceTarget).Then("SARG", "G", 8, DeltaAction.SargAttack).Goto(chase.First);
            var pain = Add("SARG", "H", 2).Then("SARG", "H", 2, DeltaAction.Pain).Goto(chase.First);
            var dead = Add("SARG", "I", 8).Then("SARG", "J", 8, DeltaAction.Scream).Then("SARG", "KL", 4).Then("SARG", "M", 4, DeltaAction.Fall).Then("SARG", "N", -1);

            return Register(doomEd, new DeltaThingDef
            {
                SpawnState = spawn.First,
                SeeState = chase.First,
                MeleeState = attack.First,
                PainState = pain.First,
                DeathState = dead.First,
                SpawnHealth = 150,
                PainChance = 180,
                Speed = 10,
                Radius = Units(30),
                Height = Units(56),
                Mass = 400,
                Flags = DeltaFlags.Solid | DeltaFlags.Shootable | DeltaFlags.CountKill | extra,
                SeeSound = "sgtsit",
                AttackSound = "sgtatk",
                DeathSound = "sgtdth",
                PainSound = "dmpain",
                ActiveSound = "dmact",
            });
        }

        Demon = Demonic(3002, DeltaFlags.None);
        Demonic(58, DeltaFlags.Shadow);

        {
            var spawn = Add("SKUL", "AB", 10, DeltaAction.Look, true).Loop();
            var chase = Add("SKUL", "AB", 6, DeltaAction.Chase, true).Loop();
            var fly = Add("SKUL", "CD", 4, DeltaAction.None, true).Loop();
            var missile = Add("SKUL", "C", 10, DeltaAction.FaceTarget, true).Then("SKUL", "D", 4, DeltaAction.SkullAttack, true).Goto(fly.First);
            var pain = Add("SKUL", "E", 3, DeltaAction.None, true).Then("SKUL", "E", 3, DeltaAction.Pain, true).Goto(chase.First);
            var dead = Add("SKUL", "F", 6, DeltaAction.None, true).Then("SKUL", "G", 6, DeltaAction.Scream, true).Then("SKUL", "H", 6, DeltaAction.None, true).Then("SKUL", "I", 6, DeltaAction.Fall, true).Then("SKUL", "JK", 6);

            LostSoul = Register(3006, new DeltaThingDef
            {
                SpawnState = spawn.First,
                SeeState = chase.First,
                MissileState = missile.First,
                PainState = pain.First,
                DeathState = dead.First,
                SpawnHealth = 100,
                PainChance = 256,
                Speed = 8,
                Radius = Units(16),
                Height = Units(56),
                Mass = 50,
                Damage = 3,
                Flags = DeltaFlags.Solid | DeltaFlags.Shootable | DeltaFlags.Float | DeltaFlags.NoGravity | DeltaFlags.CountKill,
                AttackSound = "sklatk",
                DeathSound = "firxpl",
                PainSound = "dmpain",
                ActiveSound = "dmact",
            });
        }

        {
            var spawn = Add("HEAD", "A", 10, DeltaAction.Look).Loop();
            var chase = Add("HEAD", "A", 3, DeltaAction.Chase).Loop();
            var missile = Add("HEAD", "BC", 5, DeltaAction.FaceTarget).Then("HEAD", "D", 5, DeltaAction.HeadAttack, true).Goto(chase.First);
            var pain = Add("HEAD", "E", 3).Then("HEAD", "E", 3, DeltaAction.Pain).Then("HEAD", "F", 6).Goto(chase.First);
            var dead = Add("HEAD", "G", 8).Then("HEAD", "H", 8, DeltaAction.Scream).Then("HEAD", "IJ", 8).Then("HEAD", "K", 8, DeltaAction.Fall).Then("HEAD", "L", -1);

            Caco = Register(3005, new DeltaThingDef
            {
                SpawnState = spawn.First,
                SeeState = chase.First,
                MissileState = missile.First,
                PainState = pain.First,
                DeathState = dead.First,
                SpawnHealth = 400,
                PainChance = 128,
                Speed = 8,
                Radius = Units(31),
                Height = Units(56),
                Mass = 400,
                Flags = DeltaFlags.Solid | DeltaFlags.Shootable | DeltaFlags.Float | DeltaFlags.NoGravity | DeltaFlags.CountKill,
                SeeSound = "cacsit",
                DeathSound = "cacdth",
                PainSound = "dmpain",
                ActiveSound = "dmact",
            });
        }

        DeltaThingDef Bruiser(int doomEd, string sprite, int health, string see, string death)
        {
            var spawn = Add(sprite, "AB", 10, DeltaAction.Look).Loop();
            var chase = Add(sprite, "AABBCCDD", 3, DeltaAction.Chase).Loop();
            var attack = Add(sprite, "EF", 8, DeltaAction.FaceTarget).Then(sprite, "G", 8, DeltaAction.BruisAttack).Goto(chase.First);
            var pain = Add(sprite, "H", 2).Then(sprite, "H", 2, DeltaAction.Pain).Goto(chase.First);
            var dead = Add(sprite, "I", 8).Then(sprite, "J", 8, DeltaAction.Scream).Then(sprite, "K", 8).Then(sprite, "L", 8, DeltaAction.Fall).Then(sprite, "MN", 8).Then(sprite, "O", -1);

            return Register(doomEd, new DeltaThingDef
            {
                SpawnState = spawn.First,
                SeeState = chase.First,
                MeleeState = attack.First,
                MissileState = attack.First,
                PainState = pain.First,
                DeathState = dead.First,
                SpawnHealth = health,
                PainChance = 50,
                Speed = 8,
                Radius = Units(24),
                Height = Units(64),
                Mass = 1000,
                Flags = DeltaFlags.Solid | DeltaFlags.Shootable | DeltaFlags.CountKill,
                SeeSound = see,
                DeathSound = death,
                PainSound = "dmpain",
                ActiveSound = "dmact",
            });
        }

        Knight = Bruiser(69, "BOS2", 500, "kntsit", "kntdth");
        Baron = Bruiser(3003, "BOSS", 1000, "brssit", "brsdth");

        {
            var spawn = Add("BAR1", "AB", 6).Loop();
            var dead = Add("BEXP", "A", 5, DeltaAction.None, true).Then("BEXP", "B", 5, DeltaAction.Scream, true).Then("BEXP", "C", 5, DeltaAction.None, true).Then("BEXP", "D", 10, DeltaAction.Explode, true).Then("BEXP", "E", 10, DeltaAction.None, true);

            Barrel = Register(2035, new DeltaThingDef
            {
                SpawnState = spawn.First,
                DeathState = dead.First,
                SpawnHealth = 20,
                Radius = Units(10),
                Height = Units(42),
                Flags = DeltaFlags.Solid | DeltaFlags.Shootable | DeltaFlags.NoBlood,
                DeathSound = "barexp",
            });
        }
    }

    private static DeltaThingDef Projectile(string sprite, string flyFrames, string deathSprite, string deathFrames, int speed, int radius, int height, int damage, string? see, string? death, DeltaAction deathAction = DeltaAction.None)
    {
        var fly = Add(sprite, flyFrames, flyFrames.Length > 1 ? 4 : 1, DeltaAction.None, true).Loop();
        var dead = Add(deathSprite, deathFrames.Substring(0, 1), 8, deathAction, true);

        if (deathFrames.Length > 1)
            dead = dead.Then(deathSprite, deathFrames.Substring(1), 6, DeltaAction.None, true);

        return Register(-1, new DeltaThingDef
        {
            SpawnState = fly.First,
            DeathState = dead.First,
            Speed = Units(speed),
            Radius = Units(radius),
            Height = Units(height),
            Damage = damage,
            Flags = DeltaFlags.NoBlockmap | DeltaFlags.Missile | DeltaFlags.Dropoff | DeltaFlags.NoGravity,
            SeeSound = see,
            DeathSound = death,
        });
    }

    private static void BuildProjectiles()
    {
        ImpBall = Projectile("BAL1", "AB", "BAL1", "CDE", 10, 6, 8, 3, "firsht", "firxpl");
        CacoBall = Projectile("BAL2", "AB", "BAL2", "CDE", 10, 6, 8, 5, "firsht", "firxpl");
        BaronBall = Projectile("BAL7", "AB", "BAL7", "CDE", 15, 6, 16, 8, "firsht", "firxpl");
        Rocket = Projectile("MISL", "A", "MISL", "BCD", 20, 11, 8, 20, "rlaunc", "barexp", DeltaAction.Explode);
        PlasmaBall = Projectile("PLSS", "AB", "PLSE", "ABCDE", 25, 13, 8, 5, null, "firxpl");
        BfgBall = Projectile("BFS1", "AB", "BFE1", "ABCDEF", 25, 13, 8, 100, null, "rxplod", DeltaAction.Explode);

        Puff = Register(-1, new DeltaThingDef
        {
            SpawnState = Add("PUFF", "A", 4, DeltaAction.None, true).Then("PUFF", "BCD", 4).First,
            Flags = DeltaFlags.NoBlockmap | DeltaFlags.NoGravity,
        });

        Blood = Register(-1, new DeltaThingDef
        {
            SpawnState = Add("BLUD", "CBA", 8).First,
            Flags = DeltaFlags.NoBlockmap,
        });

        TeleportFog = Register(-1, new DeltaThingDef
        {
            SpawnState = Add("TFOG", "ABABCDEFGHIJ", 6, DeltaAction.None, true).First,
            Flags = DeltaFlags.NoBlockmap | DeltaFlags.NoGravity,
        });
    }

    private static DeltaThingDef Pickup(int doomEd, string sprite, string frames, DeltaItem item, bool bright = false, bool countItem = false)
    {
        var spawn = Add(sprite, frames, frames.Length > 1 ? 6 : -1, DeltaAction.None, bright);

        if (frames.Length > 1)
            spawn = spawn.Loop();

        return Register(doomEd, new DeltaThingDef
        {
            SpawnState = spawn.First,
            Radius = Units(20),
            Height = Units(16),
            Item = item,
            Flags = DeltaFlags.Special | (countItem ? DeltaFlags.CountItem : DeltaFlags.None),
        });
    }

    private static void BuildItems()
    {
        DropClip = Pickup(2007, "CLIP", "A", DeltaItem.Clip);
        Pickup(2048, "AMMO", "A", DeltaItem.ClipBox);
        Pickup(2008, "SHEL", "A", DeltaItem.Shells);
        Pickup(2049, "SBOX", "A", DeltaItem.ShellBox);
        Pickup(2010, "ROCK", "A", DeltaItem.Rocket);
        Pickup(2046, "BROK", "A", DeltaItem.RocketBox);
        Pickup(2047, "CELL", "A", DeltaItem.Cell);
        Pickup(17, "CELP", "A", DeltaItem.CellPack);
        Pickup(8, "BPAK", "A", DeltaItem.Backpack);
        Pickup(2011, "STIM", "A", DeltaItem.Stimpack);
        Pickup(2012, "MEDI", "A", DeltaItem.Medikit);
        Pickup(2014, "BON1", "ABCDCB", DeltaItem.HealthBonus, false, true);
        Pickup(2015, "BON2", "ABCDCB", DeltaItem.ArmorBonus, false, true);
        Pickup(2018, "ARM1", "AB", DeltaItem.GreenArmor, true);
        Pickup(2019, "ARM2", "AB", DeltaItem.BlueArmor, true);
        Pickup(2013, "SOUL", "ABCDCB", DeltaItem.Soulsphere, true, true);
        Pickup(83, "MEGA", "ABCD", DeltaItem.Megasphere, true, true);
        Pickup(2022, "PINV", "ABCD", DeltaItem.Invulnerability, true, true);
        Pickup(2023, "PSTR", "A", DeltaItem.Berserk, true, true);
        Pickup(2024, "PINS", "ABCD", DeltaItem.Invisibility, true, true);
        Pickup(2025, "SUIT", "A", DeltaItem.RadSuit, true);
        Pickup(2026, "PMAP", "ABCDCB", DeltaItem.Computer, true, true);
        Pickup(2045, "PVIS", "AB", DeltaItem.LightAmp, true, true);
        Pickup(5, "BKEY", "AB", DeltaItem.BlueCard, true);
        Pickup(13, "RKEY", "AB", DeltaItem.RedCard, true);
        Pickup(6, "YKEY", "AB", DeltaItem.YellowCard, true);
        Pickup(40, "BSKU", "AB", DeltaItem.BlueSkull, true);
        Pickup(38, "RSKU", "AB", DeltaItem.RedSkull, true);
        Pickup(39, "YSKU", "AB", DeltaItem.YellowSkull, true);
        DropShotgun = Pickup(2001, "SHOT", "A", DeltaItem.Shotgun);
        Pickup(82, "SGN2", "A", DeltaItem.SuperShotgun);
        DropChaingun = Pickup(2002, "MGUN", "A", DeltaItem.Chaingun);
        Pickup(2003, "LAUN", "A", DeltaItem.Launcher);
        Pickup(2004, "PLAS", "A", DeltaItem.PlasmaGun);
        Pickup(2005, "CSAW", "A", DeltaItem.Chainsaw);
        Pickup(2006, "BFUG", "A", DeltaItem.Bfg);

        Zombie.Drop = DropClip;
        Sergeant.Drop = DropShotgun;
        Chaingunner.Drop = DropChaingun;
    }

    private static void Decoration(int doomEd, string sprite, string frames, bool solid, int radius = 16, bool bright = false, bool hanging = false, int tics = 6)
    {
        var spawn = Add(sprite, frames, frames.Length > 1 ? tics : -1, DeltaAction.None, bright);

        if (frames.Length > 1)
            spawn = spawn.Loop();

        var flags = solid ? DeltaFlags.Solid : DeltaFlags.None;

        if (hanging)
            flags |= DeltaFlags.SpawnCeiling | DeltaFlags.NoGravity;

        Register(doomEd, new DeltaThingDef
        {
            SpawnState = spawn.First,
            Radius = Units(radius),
            Height = Units(hanging ? 68 : 16),
            Flags = flags,
        });
    }

    private static void BuildDecorations()
    {
        Decoration(2028, "COLU", "A", true, 16, true);
        Decoration(48, "ELEC", "A", true);
        Decoration(30, "COL1", "A", true);
        Decoration(31, "COL2", "A", true);
        Decoration(32, "COL3", "A", true);
        Decoration(33, "COL4", "A", true);
        Decoration(36, "COL5", "AB", true, 16, false, false, 14);
        Decoration(37, "COL6", "A", true);
        Decoration(41, "CEYE", "ABCB", true, 16, true);
        Decoration(42, "FSKU", "ABC", true, 16, true);
        Decoration(43, "TRE1", "A", true);
        Decoration(44, "TBLU", "ABCD", true, 16, true, false, 4);
        Decoration(45, "TGRN", "ABCD", true, 16, true, false, 4);
        Decoration(46, "TRED", "ABCD", true, 16, true, false, 4);
        Decoration(47, "SMIT", "A", true);
        Decoration(54, "TRE2", "A", true, 32);
        Decoration(55, "SMBT", "ABCD", true, 16, true, false, 4);
        Decoration(56, "SMGT", "ABCD", true, 16, true, false, 4);
        Decoration(57, "SMRT", "ABCD", true, 16, true, false, 4);
        Decoration(34, "CAND", "A", false, 20, true);
        Decoration(35, "CBRA", "A", true, 16, true);
        Decoration(70, "FCAN", "ABC", true, 16, true, false, 4);
        Decoration(85, "TLMP", "ABCD", true, 16, true, false, 4);
        Decoration(86, "TLP2", "ABCD", true, 16, true, false, 4);
        Decoration(10, "PLAY", "W", false);
        Decoration(12, "PLAY", "W", false);
        Decoration(15, "PLAY", "N", false);
        Decoration(18, "POSS", "L", false);
        Decoration(19, "SPOS", "L", false);
        Decoration(20, "TROO", "M", false);
        Decoration(21, "SARG", "N", false);
        Decoration(22, "HEAD", "L", false);
        Decoration(24, "POL5", "A", false);
        Decoration(25, "POL1", "A", true);
        Decoration(26, "POL6", "AB", true);
        Decoration(27, "POL4", "A", true);
        Decoration(28, "POL2", "A", true);
        Decoration(29, "POL3", "AB", true, 16, true);
        Decoration(79, "POB1", "A", false);
        Decoration(80, "POB2", "A", false);
        Decoration(81, "BRS1", "A", false);
        Decoration(49, "GOR1", "ABCB", true, 16, false, true, 10);
        Decoration(50, "GOR2", "A", true, 16, false, true);
        Decoration(51, "GOR3", "A", true, 16, false, true);
        Decoration(52, "GOR4", "A", true, 16, false, true);
        Decoration(53, "GOR5", "A", true, 16, false, true);
        Decoration(59, "GOR2", "A", false, 20, false, true);
        Decoration(60, "GOR4", "A", false, 20, false, true);
        Decoration(61, "GOR3", "A", false, 20, false, true);
        Decoration(62, "GOR5", "A", false, 20, false, true);
        Decoration(63, "GOR1", "ABCB", false, 20, false, true, 10);
        Decoration(73, "HDB1", "A", true, 16, false, true);
        Decoration(74, "HDB2", "A", true, 16, false, true);
        Decoration(75, "HDB3", "A", true, 16, false, true);
        Decoration(76, "HDB4", "A", true, 16, false, true);
        Decoration(77, "HDB5", "A", true, 16, false, true);
        Decoration(78, "HDB6", "A", true, 16, false, true);
    }

    private static DeltaWeaponDef Weapon(DeltaWeapon weapon, DeltaAmmo ammo, string sprite, string ready, Chain attack, int flash, int cost = 1, int readyTics = 1)
    {
        var readyChain = Add(sprite, ready, readyTics, DeltaAction.WeaponReady).Loop();
        var down = Add(sprite, ready.Substring(0, 1), 1, DeltaAction.Lower).Loop();
        var up = Add(sprite, ready.Substring(0, 1), 1, DeltaAction.Raise).Loop();
        attack.Goto(readyChain.First);

        var def = new DeltaWeaponDef
        {
            Ammo = ammo,
            Ready = readyChain.First,
            Down = down.First,
            Up = up.First,
            Attack = attack.First,
            Flash = flash,
            Cost = cost,
        };

        Weapons[(int) weapon] = def;
        return def;
    }

    private static void BuildWeapons()
    {
        var light0 = Add("SHTG", "E", 0, DeltaAction.Light0).First;

        int Flash(Chain chain)
        {
            chain.Goto(light0);
            return chain.First;
        }

        Weapon(DeltaWeapon.Fist, DeltaAmmo.None, "PUNG", "A",
            Add("PUNG", "B", 4).Then("PUNG", "C", 4, DeltaAction.Punch).Then("PUNG", "D", 5).Then("PUNG", "C", 4).Then("PUNG", "B", 5, DeltaAction.ReFire), -1);

        Weapon(DeltaWeapon.Pistol, DeltaAmmo.Clip, "PISG", "A",
            Add("PISG", "A", 4).Then("PISG", "B", 6, DeltaAction.FirePistol).Then("PISG", "C", 4).Then("PISG", "B", 5, DeltaAction.ReFire),
            Flash(Add("PISF", "A", 7, DeltaAction.Light1, true)));

        Weapon(DeltaWeapon.Shotgun, DeltaAmmo.Shell, "SHTG", "A",
            Add("SHTG", "A", 3).Then("SHTG", "A", 7, DeltaAction.FireShotgun).Then("SHTG", "BC", 5).Then("SHTG", "D", 4).Then("SHTG", "CB", 5).Then("SHTG", "A", 3).Then("SHTG", "A", 7, DeltaAction.ReFire),
            Flash(Add("SHTF", "A", 4, DeltaAction.Light1, true).Then("SHTF", "B", 3, DeltaAction.Light2, true)));

        Weapon(DeltaWeapon.SuperShotgun, DeltaAmmo.Shell, "SHT2", "A",
            Add("SHT2", "A", 3).Then("SHT2", "A", 7, DeltaAction.FireShotgun2).Then("SHT2", "B", 7).Then("SHT2", "C", 7, DeltaAction.CheckReload).Then("SHT2", "D", 7, DeltaAction.OpenShotgun2).Then("SHT2", "E", 7).Then("SHT2", "F", 7, DeltaAction.LoadShotgun2).Then("SHT2", "G", 6).Then("SHT2", "H", 6, DeltaAction.CloseShotgun2).Then("SHT2", "A", 5, DeltaAction.ReFire),
            Flash(Add("SHT2", "I", 4, DeltaAction.Light1, true).Then("SHT2", "J", 3, DeltaAction.Light2, true)), 2);

        Weapon(DeltaWeapon.Chaingun, DeltaAmmo.Clip, "CHGG", "A",
            Add("CHGG", "A", 4, DeltaAction.FireCGun).Then("CHGG", "B", 4, DeltaAction.FireCGun).Then("CHGG", "B", 0, DeltaAction.ReFire),
            Flash(Add("CHGF", "A", 5, DeltaAction.Light1, true)));

        Weapon(DeltaWeapon.Missile, DeltaAmmo.Missile, "MISG", "A",
            Add("MISG", "B", 8, DeltaAction.GunFlash).Then("MISG", "B", 12, DeltaAction.FireMissile).Then("MISG", "B", 0, DeltaAction.ReFire),
            Flash(Add("MISF", "A", 3, DeltaAction.Light1, true).Then("MISF", "B", 4, DeltaAction.None, true).Then("MISF", "CD", 4, DeltaAction.Light2, true)));

        Weapon(DeltaWeapon.Plasma, DeltaAmmo.Cell, "PLSG", "A",
            Add("PLSG", "A", 3, DeltaAction.FirePlasma).Then("PLSG", "B", 20, DeltaAction.ReFire),
            Flash(Add("PLSF", "A", 4, DeltaAction.Light1, true)));

        Weapon(DeltaWeapon.Bfg, DeltaAmmo.Cell, "BFGG", "A",
            Add("BFGG", "A", 20, DeltaAction.BfgSound).Then("BFGG", "B", 10, DeltaAction.GunFlash).Then("BFGG", "B", 10, DeltaAction.FireBfg).Then("BFGG", "B", 20, DeltaAction.ReFire),
            Flash(Add("BFGF", "A", 11, DeltaAction.Light1, true).Then("BFGF", "B", 6, DeltaAction.Light2, true)), 40);

        Weapon(DeltaWeapon.Chainsaw, DeltaAmmo.None, "SAWG", "CD",
            Add("SAWG", "A", 4, DeltaAction.Saw).Then("SAWG", "B", 4, DeltaAction.Saw).Then("SAWG", "B", 0, DeltaAction.ReFire), -1, 1, 4);
    }
}
