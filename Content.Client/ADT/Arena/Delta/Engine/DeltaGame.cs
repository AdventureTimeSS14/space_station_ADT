namespace Content.Client.ADT.Arena.Delta.Engine;

public enum DeltaPhase : byte
{
    Playing,
    Intermission,
    Finished,
}

public readonly record struct DeltaTeleportDest(int X, int Y, uint Angle, DeltaSector Sector);

public sealed partial class DeltaGame
{
    public const int OnFloor = int.MinValue;
    public const int OnCeiling = int.MaxValue;
    public const int TicRate = 35;

    public readonly DeltaAssets Assets;
    public readonly string[] Maps;
    public readonly int Skill;

    public DeltaLevel Level = default!;
    public DeltaPlayer Player = new();
    public DeltaPhase Phase;
    public int MapIndex;
    public int Tic;
    public int LevelTime;
    public int IntermissionTics;
    public int TotalKills;
    public int TotalItems;
    public int TotalSecrets;

    public readonly List<DeltaMobj> Mobjs = new();
    public readonly List<DeltaThinker> Thinkers = new();
    public readonly List<DeltaSound> Sounds = new();
    public readonly List<DeltaTeleportDest> TeleportDests = new();
    public readonly List<DeltaLine> Scrollers = new();

    private readonly DeltaRandom _random;
    private readonly uint _seed;

    private DeltaCommand _cmd;
    private int _validCount;
    private int _nextId;
    private bool _exitPending;
    private bool _restartPending;
    private bool _wasPressed;

    public DeltaGame(DeltaAssets assets, string[] maps, int skill, uint seed)
    {
        DeltaInfo.Build();

        Assets = assets;
        Maps = maps;
        Skill = Math.Clamp(skill, 0, 4);
        _seed = seed;
        _random = new DeltaRandom(seed);

        Player.Reset();
        LoadLevel(0);
    }

    public int Random()
    {
        return _random.Next();
    }

    public void Tick(DeltaCommand cmd)
    {
        Sounds.Clear();
        Tic++;
        _cmd = cmd;

        switch (Phase)
        {
            case DeltaPhase.Playing:
                TickLevel(cmd);
                break;
            case DeltaPhase.Intermission:
                TickIntermission(cmd);
                break;
        }
    }

    private void TickLevel(DeltaCommand cmd)
    {
        LevelTime++;

        PlayerThink(cmd);

        var count = Mobjs.Count;

        for (var i = 0; i < count; i++)
        {
            var mo = Mobjs[i];

            if (mo.Removed || mo.Player != null)
                continue;

            MobjThink(mo);
        }

        if (!Player.Mo.Removed)
            MobjThink(Player.Mo);

        for (var i = 0; i < Thinkers.Count; i++)
        {
            var thinker = Thinkers[i];

            if (!thinker.Removed)
                thinker.Think(this);
        }

        Thinkers.RemoveAll(t => t.Removed);
        Mobjs.RemoveAll(m => m.Removed);

        foreach (var line in Scrollers)
        {
            line.Front.TextureOffset += DeltaMath.FracUnit;
        }

        UpdateButtons();

        if (_restartPending)
        {
            _restartPending = false;
            Player.Reset();
            LoadLevel(MapIndex);
            return;
        }

        if (!_exitPending)
            return;

        _exitPending = false;
        Phase = DeltaPhase.Intermission;
        IntermissionTics = 0;
        _wasPressed = true;
        StartSound(null, "swtchx");
    }

    private void TickIntermission(DeltaCommand cmd)
    {
        IntermissionTics++;

        var pressed = (cmd.Buttons & (DeltaCommand.Attack | DeltaCommand.Use)) != 0;
        var advance = IntermissionTics > TicRate * 10 || IntermissionTics > TicRate && pressed && !_wasPressed;
        _wasPressed = pressed;

        if (!advance)
            return;

        if (MapIndex + 1 >= Maps.Length)
        {
            Phase = DeltaPhase.Finished;
            return;
        }

        LoadLevel(MapIndex + 1);
    }

    private void LoadLevel(int index)
    {
        MapIndex = index;
        Phase = DeltaPhase.Playing;
        LevelTime = 0;
        TotalKills = 0;
        TotalItems = 0;
        TotalSecrets = 0;

        Mobjs.Clear();
        Thinkers.Clear();
        TeleportDests.Clear();
        Scrollers.Clear();
        _buttons.Clear();

        _random.Seed(_seed + (uint) index * 7919u);

        Level = new DeltaLevel(Assets, Maps[index]);

        Player.Kills = 0;
        Player.Items = 0;
        Player.Secrets = 0;
        Player.Dead = false;
        Player.DeadTics = 0;
        Player.DamageCount = 0;
        Player.BonusCount = 0;
        Player.ExtraLight = 0;
        Player.Attacker = null;
        Player.Invulnerability = 0;
        Player.Invisibility = 0;
        Player.IronFeet = 0;
        Player.LightAmp = 0;
        Player.PendingWeapon = null;
        Player.Refire = 0;
        Array.Clear(Player.Cards);

        if (Player.Health <= 0)
            Player.Reset();

        SpawnSpecials();

        var playerStart = false;

        foreach (var thing in Level.Things)
        {
            if (thing.Type == 1)
            {
                if (!playerStart)
                    SpawnPlayer(thing);

                playerStart = true;
                continue;
            }

            if (thing.Type == 14)
            {
                var sector = Level.PointInSubsector(thing.X, thing.Y).Sector;
                TeleportDests.Add(new DeltaTeleportDest(thing.X, thing.Y, AngleOf(thing.Angle), sector));
                continue;
            }

            SpawnMapThing(thing);
        }

        if (!playerStart)
            SpawnPlayer(new DeltaMapThing(0, 0, 0, 1, 7));
    }

    private static uint AngleOf(int degrees)
    {
        return (uint) (DeltaMath.Ang45 * (uint) (((degrees % 360 + 360) % 360) / 45));
    }

    private void SpawnPlayer(DeltaMapThing thing)
    {
        var mo = SpawnMobj(thing.X, thing.Y, OnFloor, DeltaInfo.Player);
        mo.Angle = AngleOf(thing.Angle);
        mo.Player = Player;
        mo.Health = Player.Health;

        Player.Mo = mo;
        Player.ViewHeightCurrent = DeltaPlayer.ViewHeight;
        Player.DeltaViewHeight = 0;
        Player.ViewZ = mo.Z + DeltaPlayer.ViewHeight;
        Player.Flash.State = -1;
        Player.Weapon.State = -1;
        BringUpWeapon(Player);
    }

    private void SpawnMapThing(DeltaMapThing thing)
    {
        if ((thing.Flags & 16) != 0)
            return;

        var bit = Skill <= 1 ? 1 : Skill == 2 ? 2 : 4;

        if ((thing.Flags & bit) == 0)
            return;

        if (!DeltaInfo.ByDoomEd.TryGetValue(thing.Type, out var def))
            return;

        var z = (def.Flags & DeltaFlags.SpawnCeiling) != 0 ? OnCeiling : OnFloor;
        var mo = SpawnMobj(thing.X, thing.Y, z, def);
        mo.Angle = AngleOf(thing.Angle);
        mo.SpawnFlags = thing.Flags;

        if (mo.Tics > 0)
            mo.Tics = 1 + Random() % mo.Tics;

        if ((thing.Flags & 8) != 0)
            mo.Flags |= DeltaFlags.Ambush;

        if ((mo.Flags & DeltaFlags.CountKill) != 0)
            TotalKills++;

        if ((mo.Flags & DeltaFlags.CountItem) != 0)
            TotalItems++;
    }

    public DeltaMobj SpawnMobj(int x, int y, int z, DeltaThingDef def)
    {
        var mo = new DeltaMobj
        {
            Id = _nextId++,
            Def = def,
            X = x,
            Y = y,
            SpawnX = x,
            SpawnY = y,
            Radius = def.Radius,
            Height = def.Height,
            Flags = def.Flags,
            Health = def.SpawnHealth,
            ReactionTime = Skill == 4 ? 0 : def.ReactionTime,
            MoveDir = NoDir,
        };

        var state = DeltaInfo.States[def.SpawnState];
        mo.State = def.SpawnState;
        mo.Tics = state.Tics;
        mo.Sprite = state.Sprite;
        mo.Frame = state.Frame;
        mo.Bright = state.Bright;

        mo.Subsector = Level.PointInSubsector(x, y);
        mo.FloorZ = mo.Sector.FloorHeight;
        mo.CeilingZ = mo.Sector.CeilingHeight;

        if (z == OnFloor)
            mo.Z = mo.FloorZ;
        else if (z == OnCeiling)
            mo.Z = mo.CeilingZ - mo.Height;
        else
            mo.Z = z;

        Link(mo);
        Mobjs.Add(mo);
        return mo;
    }

    public void Remove(DeltaMobj mo)
    {
        if (mo.Removed)
            return;

        Unlink(mo);
        mo.Removed = true;
    }

    private void Link(DeltaMobj mo)
    {
        mo.Subsector = Level.PointInSubsector(mo.X, mo.Y);

        if ((mo.Flags & DeltaFlags.NoBlockmap) != 0)
            return;

        var bx = Level.BlockX(mo.X);
        var by = Level.BlockY(mo.Y);

        if (!Level.ValidBlock(bx, by))
        {
            mo.BlockIndex = -1;
            return;
        }

        mo.BlockIndex = by * Level.BlockWidth + bx;
        Level.BlockThings[mo.BlockIndex].Add(mo);
    }

    private void Unlink(DeltaMobj mo)
    {
        if (mo.BlockIndex < 0)
            return;

        Level.BlockThings[mo.BlockIndex].Remove(mo);
        mo.BlockIndex = -1;
    }

    private void MobjThink(DeltaMobj mo)
    {
        if (mo.MomX != 0 || mo.MomY != 0 || (mo.Flags & DeltaFlags.SkullFly) != 0)
        {
            XYMovement(mo);

            if (mo.Removed)
                return;
        }

        if (mo.Z != mo.FloorZ || mo.MomZ != 0)
        {
            ZMovement(mo);

            if (mo.Removed)
                return;
        }

        if (mo.Tics == -1)
            return;

        mo.Tics--;

        if (mo.Tics <= 0)
            SetState(mo, DeltaInfo.States[mo.State].Next);
    }

    public bool SetState(DeltaMobj mo, int state)
    {
        for (var guard = 0; guard < 64; guard++)
        {
            if (state < 0)
            {
                Remove(mo);
                return false;
            }

            var st = DeltaInfo.States[state];
            mo.State = state;
            mo.Tics = st.Tics;
            mo.Sprite = st.Sprite;
            mo.Frame = st.Frame;
            mo.Bright = st.Bright;

            if (st.Action != DeltaAction.None)
            {
                MobjAction(mo, st.Action);

                if (mo.Removed)
                    return false;

                if (mo.State != state)
                    return true;
            }

            if (mo.Tics != 0)
                return true;

            state = st.Next;
        }

        return true;
    }

    public void StartSound(DeltaMobj? origin, string? name)
    {
        if (name == null)
            return;

        if (origin == null)
        {
            Sounds.Add(new DeltaSound(name, 0, 0, true));
            return;
        }

        Sounds.Add(new DeltaSound(name, origin.X, origin.Y, origin == Player.Mo));
    }

    public void Message(string key)
    {
        Player.Message = key;
        Player.MessageTics = TicRate * 4;
        Player.MessageCount++;
    }

    private void ExitLevel()
    {
        _exitPending = true;
    }
}

public abstract class DeltaThinker
{
    public bool Removed;

    public abstract void Think(DeltaGame game);
}
