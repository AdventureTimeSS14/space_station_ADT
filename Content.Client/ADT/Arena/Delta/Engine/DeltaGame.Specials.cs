namespace Content.Client.ADT.Arena.Delta.Engine;

public enum DeltaMoveResult : byte
{
    Ok,
    Crushed,
    PastDest,
}

public enum DeltaDoorType : byte
{
    Normal,
    Close30Open,
    Close,
    Open,
    BlazeRaise,
    BlazeOpen,
    BlazeClose,
}

public enum DeltaFloorType : byte
{
    LowerToHighest,
    LowerToLowest,
    TurboLower,
    RaiseToLowestCeiling,
    RaiseToNextHigher,
    TurboRaiseToNextHigher,
    RaiseCrush,
    Raise24,
    Raise24Change,
    Raise512,
    RaiseToTexture,
    LowerToLowestChange,
    StairStep,
}

public enum DeltaPlatType : byte
{
    DownWaitUpStay,
    BlazeDownWaitUpStay,
    RaiseToNearestChange,
    RaiseChange,
    Perpetual,
}

public enum DeltaCeilingType : byte
{
    LowerToFloor,
    LowerAndCrush,
    CrushAndRaise,
    FastCrushAndRaise,
    SilentCrushAndRaise,
    RaiseToHighest,
}

public sealed class DeltaDoor : DeltaThinker
{
    public DeltaDoorType Type;
    public DeltaSector Sector = default!;
    public int TopHeight;
    public int Speed;
    public int Direction;
    public int TopWait;
    public int TopCountdown;

    public override void Think(DeltaGame game)
    {
        game.DoorThink(this);
    }
}

public sealed class DeltaFloor : DeltaThinker
{
    public DeltaFloorType Type;
    public bool Crush;
    public DeltaSector Sector = default!;
    public int Direction;
    public int NewSpecial = -1;
    public int Texture = -1;
    public int Destination;
    public int Speed;

    public override void Think(DeltaGame game)
    {
        game.FloorThink(this);
    }
}

public sealed class DeltaPlat : DeltaThinker
{
    public DeltaPlatType Type;
    public DeltaSector Sector = default!;
    public int Speed;
    public int Low;
    public int High;
    public int Wait;
    public int Count;
    public int Status;
    public int OldStatus;
    public bool Crush;
    public int Tag;

    public override void Think(DeltaGame game)
    {
        game.PlatThink(this);
    }
}

public sealed class DeltaCeiling : DeltaThinker
{
    public DeltaCeilingType Type;
    public DeltaSector Sector = default!;
    public int Bottom;
    public int Top;
    public int Speed;
    public bool Crush;
    public int Direction;
    public int OldDirection;
    public int Tag;

    public override void Think(DeltaGame game)
    {
        game.CeilingThink(this);
    }
}

public sealed class DeltaLight : DeltaThinker
{
    public DeltaSector Sector = default!;
    public int Kind;
    public int Count;
    public int MinLight;
    public int MaxLight;
    public int DarkTime;
    public int BrightTime;
    public int Direction;

    public override void Think(DeltaGame game)
    {
        game.LightThink(this);
    }
}

public sealed partial class DeltaGame
{
    private const int PlatUp = 0;
    private const int PlatDown = 1;
    private const int PlatWaiting = 2;
    private const int PlatStasis = 3;

    private const int DoorSpeed = 2 * DeltaMath.FracUnit;
    private const int DoorWait = 150;
    private const int FloorSpeed = DeltaMath.FracUnit;
    private const int CeilingSpeed = DeltaMath.FracUnit;
    private const int PlatSpeed = DeltaMath.FracUnit;
    private const int PlatWait = 3;

    private sealed class Button
    {
        public DeltaLine Line = default!;
        public int Where;
        public int Texture;
        public int Timer;
    }

    private readonly List<Button> _buttons = new();

    private void SpawnSpecials()
    {
        foreach (var sector in Level.Sectors)
        {
            switch (sector.Special)
            {
                case 1:
                    AddLight(sector, 1, 0, 0);
                    break;
                case 2:
                    AddStrobe(sector, 15, false);
                    break;
                case 3:
                    AddStrobe(sector, 35, false);
                    break;
                case 4:
                    AddStrobe(sector, 15, false);
                    sector.Special = 4;
                    break;
                case 8:
                    AddLight(sector, 3, 0, 0);
                    break;
                case 9:
                    TotalSecrets++;
                    break;
                case 12:
                    AddStrobe(sector, 35, true);
                    break;
                case 13:
                    AddStrobe(sector, 15, true);
                    break;
                case 17:
                    AddLight(sector, 4, 0, 0);
                    break;
            }
        }

        foreach (var line in Level.Lines)
        {
            if (line.Special == 48)
                Scrollers.Add(line);
        }
    }

    private void AddLight(DeltaSector sector, int kind, int dark, int bright)
    {
        var light = new DeltaLight
        {
            Sector = sector,
            Kind = kind,
            MaxLight = sector.LightLevel,
            MinLight = FindMinSurroundingLight(sector, sector.LightLevel),
            DarkTime = dark,
            BrightTime = bright,
            Direction = -1,
        };

        if (light.MinLight == light.MaxLight)
            light.MinLight = kind == 4 ? light.MaxLight : 0;

        if (kind == 4)
            light.MinLight += 16;

        light.Count = kind == 1 ? (Random() & 64) + 1 : 4;
        Thinkers.Add(light);
    }

    private void AddStrobe(DeltaSector sector, int darkTime, bool synced)
    {
        var light = new DeltaLight
        {
            Sector = sector,
            Kind = 2,
            MaxLight = sector.LightLevel,
            MinLight = FindMinSurroundingLight(sector, sector.LightLevel),
            DarkTime = darkTime,
            BrightTime = 5,
        };

        if (light.MinLight == light.MaxLight)
            light.MinLight = 0;

        light.Count = synced ? 1 : (Random() & 7) + 1;
        sector.Special = 0;
        Thinkers.Add(light);
    }

    public void LightThink(DeltaLight light)
    {
        var sector = light.Sector;

        switch (light.Kind)
        {
            case 1:
                if (--light.Count > 0)
                    return;

                if (sector.LightLevel == light.MaxLight)
                {
                    sector.LightLevel = light.MinLight;
                    light.Count = (Random() & 7) + 1;
                }
                else
                {
                    sector.LightLevel = light.MaxLight;
                    light.Count = (Random() & 64) + 1;
                }

                break;
            case 2:
                if (--light.Count > 0)
                    return;

                if (sector.LightLevel == light.MinLight)
                {
                    sector.LightLevel = light.MaxLight;
                    light.Count = light.BrightTime;
                }
                else
                {
                    sector.LightLevel = light.MinLight;
                    light.Count = light.DarkTime;
                }

                break;
            case 3:
                if (light.Direction < 0)
                {
                    sector.LightLevel -= 8;

                    if (sector.LightLevel <= light.MinLight)
                    {
                        sector.LightLevel += 8;
                        light.Direction = 1;
                    }
                }
                else
                {
                    sector.LightLevel += 8;

                    if (sector.LightLevel >= light.MaxLight)
                    {
                        sector.LightLevel -= 8;
                        light.Direction = -1;
                    }
                }

                break;
            case 4:
                if (--light.Count > 0)
                    return;

                var amount = (Random() & 3) * 16;
                sector.LightLevel = sector.LightLevel - amount < light.MinLight ? light.MinLight : light.MaxLight - amount;
                light.Count = 4;
                break;
        }
    }

    private static DeltaSector? Neighbor(DeltaLine line, DeltaSector sector)
    {
        if (line.BackSector == null)
            return null;

        return line.FrontSector == sector ? line.BackSector : line.FrontSector;
    }

    private static int FindMinSurroundingLight(DeltaSector sector, int max)
    {
        var min = max;

        foreach (var line in sector.Lines)
        {
            if (Neighbor(line, sector) is { } other && other.LightLevel < min)
                min = other.LightLevel;
        }

        return min;
    }

    private static int FindMaxSurroundingLight(DeltaSector sector)
    {
        var max = 0;

        foreach (var line in sector.Lines)
        {
            if (Neighbor(line, sector) is { } other && other.LightLevel > max)
                max = other.LightLevel;
        }

        return max;
    }

    private static int FindLowestFloorSurrounding(DeltaSector sector)
    {
        var floor = sector.FloorHeight;

        foreach (var line in sector.Lines)
        {
            if (Neighbor(line, sector) is { } other && other.FloorHeight < floor)
                floor = other.FloorHeight;
        }

        return floor;
    }

    private static int FindHighestFloorSurrounding(DeltaSector sector)
    {
        var floor = -500 * DeltaMath.FracUnit;

        foreach (var line in sector.Lines)
        {
            if (Neighbor(line, sector) is { } other && other.FloorHeight > floor)
                floor = other.FloorHeight;
        }

        return floor;
    }

    private static int FindNextHighestFloor(DeltaSector sector, int current)
    {
        var best = int.MaxValue;

        foreach (var line in sector.Lines)
        {
            if (Neighbor(line, sector) is { } other && other.FloorHeight > current && other.FloorHeight < best)
                best = other.FloorHeight;
        }

        return best == int.MaxValue ? current : best;
    }

    private static int FindLowestCeilingSurrounding(DeltaSector sector)
    {
        var height = int.MaxValue;

        foreach (var line in sector.Lines)
        {
            if (Neighbor(line, sector) is { } other && other.CeilingHeight < height)
                height = other.CeilingHeight;
        }

        return height;
    }

    private static int FindHighestCeilingSurrounding(DeltaSector sector)
    {
        var height = 0;

        foreach (var line in sector.Lines)
        {
            if (Neighbor(line, sector) is { } other && other.CeilingHeight > height)
                height = other.CeilingHeight;
        }

        return height;
    }

    private IEnumerable<DeltaSector> TaggedSectors(int tag)
    {
        foreach (var sector in Level.Sectors)
        {
            if (sector.Tag == tag)
                yield return sector;
        }
    }

    private DeltaMoveResult MovePlane(DeltaSector sector, int speed, int dest, bool crush, bool ceiling, int direction)
    {
        if (!ceiling)
        {
            if (direction < 0)
            {
                if (sector.FloorHeight - speed < dest)
                {
                    var last = sector.FloorHeight;
                    sector.FloorHeight = dest;

                    if (ChangeSector(sector, crush))
                    {
                        sector.FloorHeight = last;
                        ChangeSector(sector, crush);
                    }

                    return DeltaMoveResult.PastDest;
                }

                var previous = sector.FloorHeight;
                sector.FloorHeight -= speed;

                if (ChangeSector(sector, crush))
                {
                    sector.FloorHeight = previous;
                    ChangeSector(sector, crush);
                    return DeltaMoveResult.Crushed;
                }

                return DeltaMoveResult.Ok;
            }

            if (sector.FloorHeight + speed > dest)
            {
                var last = sector.FloorHeight;
                sector.FloorHeight = dest;

                if (ChangeSector(sector, crush))
                {
                    sector.FloorHeight = last;
                    ChangeSector(sector, crush);
                }

                return DeltaMoveResult.PastDest;
            }

            var before = sector.FloorHeight;
            sector.FloorHeight += speed;

            if (ChangeSector(sector, crush))
            {
                if (crush)
                    return DeltaMoveResult.Crushed;

                sector.FloorHeight = before;
                ChangeSector(sector, crush);
                return DeltaMoveResult.Crushed;
            }

            return DeltaMoveResult.Ok;
        }

        if (direction < 0)
        {
            if (sector.CeilingHeight - speed < dest)
            {
                var last = sector.CeilingHeight;
                sector.CeilingHeight = dest;

                if (ChangeSector(sector, crush))
                {
                    sector.CeilingHeight = last;
                    ChangeSector(sector, crush);
                }

                return DeltaMoveResult.PastDest;
            }

            var before = sector.CeilingHeight;
            sector.CeilingHeight -= speed;

            if (ChangeSector(sector, crush))
            {
                if (crush)
                    return DeltaMoveResult.Crushed;

                sector.CeilingHeight = before;
                ChangeSector(sector, crush);
                return DeltaMoveResult.Crushed;
            }

            return DeltaMoveResult.Ok;
        }

        if (sector.CeilingHeight + speed > dest)
        {
            sector.CeilingHeight = dest;
            ChangeSector(sector, crush);
            return DeltaMoveResult.PastDest;
        }

        sector.CeilingHeight += speed;
        ChangeSector(sector, crush);
        return DeltaMoveResult.Ok;
    }

    public void DoorThink(DeltaDoor door)
    {
        switch (door.Direction)
        {
            case 0:
                if (--door.TopCountdown > 0)
                    return;

                if (door.Type is DeltaDoorType.Normal or DeltaDoorType.BlazeRaise)
                {
                    door.Direction = -1;
                    SectorSound(door.Sector, door.Type == DeltaDoorType.BlazeRaise ? "bdcls" : "dorcls");
                }
                else if (door.Type == DeltaDoorType.Close30Open)
                {
                    door.Direction = 1;
                    SectorSound(door.Sector, "doropn");
                }

                break;
            case -1:
            {
                var result = MovePlane(door.Sector, door.Speed, door.Sector.FloorHeight, false, true, -1);

                if (result == DeltaMoveResult.PastDest)
                {
                    if (door.Type == DeltaDoorType.Close30Open)
                    {
                        door.Direction = 0;
                        door.TopCountdown = TicRate * 30;
                        return;
                    }

                    if (door.Type is DeltaDoorType.BlazeRaise or DeltaDoorType.BlazeClose)
                        SectorSound(door.Sector, "bdcls");

                    door.Sector.SpecialData = null;
                    door.Removed = true;
                }
                else if (result == DeltaMoveResult.Crushed && door.Type is not (DeltaDoorType.Close or DeltaDoorType.BlazeClose))
                {
                    door.Direction = 1;
                    SectorSound(door.Sector, "doropn");
                }

                break;
            }
            case 1:
            {
                var result = MovePlane(door.Sector, door.Speed, door.TopHeight, false, true, 1);

                if (result != DeltaMoveResult.PastDest)
                    return;

                if (door.Type is DeltaDoorType.Normal or DeltaDoorType.BlazeRaise)
                {
                    door.Direction = 0;
                    door.TopCountdown = door.TopWait;
                    return;
                }

                door.Sector.SpecialData = null;
                door.Removed = true;
                break;
            }
        }
    }

    private void SectorSound(DeltaSector sector, string sound)
    {
        Sounds.Add(new DeltaSound(sound, sector.CenterX, sector.CenterY, false));
    }

    private bool DoDoor(DeltaLine line, DeltaDoorType type)
    {
        var result = false;

        foreach (var sector in TaggedSectors(line.Tag))
        {
            if (sector.SpecialData != null)
                continue;

            result = true;
            StartDoor(sector, type);
        }

        return result;
    }

    private DeltaDoor StartDoor(DeltaSector sector, DeltaDoorType type)
    {
        var door = new DeltaDoor
        {
            Sector = sector,
            Type = type,
            TopWait = DoorWait,
            Speed = DoorSpeed,
        };

        sector.SpecialData = door;
        Thinkers.Add(door);

        switch (type)
        {
            case DeltaDoorType.BlazeClose:
                door.TopHeight = FindLowestCeilingSurrounding(sector) - 4 * DeltaMath.FracUnit;
                door.Direction = -1;
                door.Speed = DoorSpeed * 4;
                SectorSound(sector, "bdcls");
                break;
            case DeltaDoorType.Close:
                door.TopHeight = FindLowestCeilingSurrounding(sector) - 4 * DeltaMath.FracUnit;
                door.Direction = -1;
                SectorSound(sector, "dorcls");
                break;
            case DeltaDoorType.Close30Open:
                door.TopHeight = sector.CeilingHeight;
                door.Direction = -1;
                SectorSound(sector, "dorcls");
                break;
            case DeltaDoorType.BlazeRaise:
            case DeltaDoorType.BlazeOpen:
                door.Direction = 1;
                door.TopHeight = FindLowestCeilingSurrounding(sector) - 4 * DeltaMath.FracUnit;
                door.Speed = DoorSpeed * 4;

                if (door.TopHeight != sector.CeilingHeight)
                    SectorSound(sector, "bdopn");

                break;
            default:
                door.Direction = 1;
                door.TopHeight = FindLowestCeilingSurrounding(sector) - 4 * DeltaMath.FracUnit;

                if (door.TopHeight != sector.CeilingHeight)
                    SectorSound(sector, "doropn");

                break;
        }

        return door;
    }

    private bool HasKey(DeltaMobj thing, int key)
    {
        if (key < 0)
            return true;

        if (thing.Player is not { } p)
            return false;

        if (p.Cards[key] || p.Cards[key + 3])
            return true;

        Message(key switch
        {
            0 => "adt-arena-delta-need-blue",
            1 => "adt-arena-delta-need-red",
            _ => "adt-arena-delta-need-yellow",
        });

        StartSound(thing, "oof");
        return false;
    }

    private void VerticalDoor(DeltaLine line, DeltaMobj thing, int key, DeltaDoorType type, bool once)
    {
        if (!HasKey(thing, key))
            return;

        if (line.BackSector is not { } sector)
            return;

        if (sector.SpecialData is DeltaDoor active)
        {
            if (once)
                return;

            if (active.Direction == -1)
            {
                active.Direction = 1;
            }
            else
            {
                if (thing.Player == null)
                    return;

                active.Direction = -1;
            }

            return;
        }

        if (sector.SpecialData != null)
            return;

        StartDoor(sector, type);

        if (once)
            line.Special = 0;
    }

    private bool DoLockedDoor(DeltaLine line, DeltaMobj thing, int key, DeltaDoorType type)
    {
        return HasKey(thing, key) && DoDoor(line, type);
    }

    public void FloorThink(DeltaFloor floor)
    {
        var result = MovePlane(floor.Sector, floor.Speed, floor.Destination, floor.Crush, false, floor.Direction);

        if ((LevelTime & 7) == 0)
            SectorSound(floor.Sector, "stnmov");

        if (result != DeltaMoveResult.PastDest)
            return;

        floor.Sector.SpecialData = null;

        if (floor.Texture >= 0)
            floor.Sector.FloorPic = floor.Texture;

        if (floor.NewSpecial >= 0)
            floor.Sector.Special = floor.NewSpecial;

        floor.Removed = true;
        SectorSound(floor.Sector, "pstop");
    }

    private bool DoFloor(DeltaLine line, DeltaFloorType type)
    {
        var result = false;

        foreach (var sector in TaggedSectors(line.Tag))
        {
            if (sector.SpecialData != null)
                continue;

            result = true;

            var floor = new DeltaFloor
            {
                Type = type,
                Sector = sector,
                Speed = FloorSpeed,
            };

            sector.SpecialData = floor;
            Thinkers.Add(floor);

            switch (type)
            {
                case DeltaFloorType.LowerToHighest:
                    floor.Direction = -1;
                    floor.Destination = FindHighestFloorSurrounding(sector);
                    break;
                case DeltaFloorType.LowerToLowest:
                    floor.Direction = -1;
                    floor.Destination = FindLowestFloorSurrounding(sector);
                    break;
                case DeltaFloorType.TurboLower:
                    floor.Direction = -1;
                    floor.Speed = FloorSpeed * 4;
                    floor.Destination = FindHighestFloorSurrounding(sector);

                    if (floor.Destination != sector.FloorHeight)
                        floor.Destination += 8 * DeltaMath.FracUnit;

                    break;
                case DeltaFloorType.RaiseCrush:
                case DeltaFloorType.RaiseToLowestCeiling:
                    floor.Crush = type == DeltaFloorType.RaiseCrush;
                    floor.Direction = 1;
                    floor.Destination = Math.Min(FindLowestCeilingSurrounding(sector), sector.CeilingHeight);

                    if (type == DeltaFloorType.RaiseCrush)
                        floor.Destination -= 8 * DeltaMath.FracUnit;

                    break;
                case DeltaFloorType.TurboRaiseToNextHigher:
                case DeltaFloorType.RaiseToNextHigher:
                    floor.Direction = 1;
                    floor.Destination = FindNextHighestFloor(sector, sector.FloorHeight);

                    if (type == DeltaFloorType.TurboRaiseToNextHigher)
                        floor.Speed = FloorSpeed * 4;

                    break;
                case DeltaFloorType.Raise24:
                case DeltaFloorType.Raise24Change:
                    floor.Direction = 1;
                    floor.Destination = sector.FloorHeight + 24 * DeltaMath.FracUnit;

                    if (type == DeltaFloorType.Raise24Change)
                    {
                        sector.FloorPic = line.FrontSector.FloorPic;
                        sector.Special = line.FrontSector.Special;
                    }

                    break;
                case DeltaFloorType.Raise512:
                    floor.Direction = 1;
                    floor.Destination = sector.FloorHeight + 512 * DeltaMath.FracUnit;
                    break;
                case DeltaFloorType.RaiseToTexture:
                {
                    var minSize = int.MaxValue;

                    foreach (var other in sector.Lines)
                    {
                        if (other.Back == null)
                            continue;

                        foreach (var side in new[] { other.Front, other.Back })
                        {
                            if (side.BottomTexture >= 0)
                                minSize = Math.Min(minSize, Assets.Textures[side.BottomTexture].Height << DeltaMath.FracBits);
                        }
                    }

                    floor.Direction = 1;
                    floor.Destination = sector.FloorHeight + (minSize == int.MaxValue ? 0 : minSize);
                    break;
                }
                case DeltaFloorType.LowerToLowestChange:
                {
                    floor.Direction = -1;
                    floor.Destination = FindLowestFloorSurrounding(sector);
                    floor.Texture = sector.FloorPic;

                    foreach (var other in sector.Lines)
                    {
                        if (Neighbor(other, sector) is not { } model || model.FloorHeight != floor.Destination)
                            continue;

                        floor.Texture = model.FloorPic;
                        floor.NewSpecial = model.Special;
                        break;
                    }

                    break;
                }
            }
        }

        return result;
    }

    private bool BuildStairs(DeltaLine line, bool turbo)
    {
        var result = false;
        var speed = turbo ? FloorSpeed * 4 : FloorSpeed / 4;
        var stairSize = (turbo ? 16 : 8) * DeltaMath.FracUnit;

        foreach (var start in TaggedSectors(line.Tag))
        {
            if (start.SpecialData != null)
                continue;

            result = true;

            var sector = start;
            var height = sector.FloorHeight + stairSize;
            AddStep(sector, height, speed);

            var texture = sector.FloorPic;

            while (true)
            {
                DeltaSector? next = null;

                foreach (var other in sector.Lines)
                {
                    if ((other.Flags & DeltaLine.TwoSided) == 0 || other.FrontSector != sector || other.BackSector is not { } back)
                        continue;

                    if (back.FloorPic != texture)
                        continue;

                    height += stairSize;

                    if (back.SpecialData != null)
                        continue;

                    next = back;
                    break;
                }

                if (next == null)
                    break;

                sector = next;
                AddStep(sector, height, speed);
            }
        }

        return result;
    }

    private void AddStep(DeltaSector sector, int height, int speed)
    {
        var floor = new DeltaFloor
        {
            Type = DeltaFloorType.StairStep,
            Sector = sector,
            Direction = 1,
            Speed = speed,
            Destination = height,
        };

        sector.SpecialData = floor;
        Thinkers.Add(floor);
    }

    public void PlatThink(DeltaPlat plat)
    {
        switch (plat.Status)
        {
            case PlatUp:
            {
                var result = MovePlane(plat.Sector, plat.Speed, plat.High, plat.Crush, false, 1);

                if (plat.Type is DeltaPlatType.RaiseChange or DeltaPlatType.RaiseToNearestChange && (LevelTime & 7) == 0)
                    SectorSound(plat.Sector, "stnmov");

                if (result == DeltaMoveResult.Crushed && !plat.Crush)
                {
                    plat.Count = plat.Wait;
                    plat.Status = PlatDown;
                    SectorSound(plat.Sector, "pstart");
                }
                else if (result == DeltaMoveResult.PastDest)
                {
                    plat.Count = plat.Wait;
                    plat.Status = PlatWaiting;
                    SectorSound(plat.Sector, "pstop");

                    if (plat.Type is DeltaPlatType.DownWaitUpStay or DeltaPlatType.BlazeDownWaitUpStay or DeltaPlatType.RaiseChange or DeltaPlatType.RaiseToNearestChange)
                    {
                        plat.Sector.SpecialData = null;
                        plat.Removed = true;
                    }
                }

                break;
            }
            case PlatDown:
            {
                var result = MovePlane(plat.Sector, plat.Speed, plat.Low, false, false, -1);

                if (result != DeltaMoveResult.PastDest)
                    return;

                plat.Count = plat.Wait;
                plat.Status = PlatWaiting;
                SectorSound(plat.Sector, "pstop");
                break;
            }
            case PlatWaiting:
                if (--plat.Count > 0)
                    return;

                plat.Status = plat.Sector.FloorHeight == plat.Low ? PlatUp : PlatDown;
                SectorSound(plat.Sector, "pstart");
                break;
        }
    }

    private bool DoPlat(DeltaLine line, DeltaPlatType type, int amount)
    {
        var result = false;

        if (type == DeltaPlatType.Perpetual)
        {
            foreach (var thinker in Thinkers)
            {
                if (thinker is DeltaPlat { Status: PlatStasis } stopped && stopped.Tag == line.Tag)
                {
                    stopped.Status = stopped.OldStatus;
                    result = true;
                }
            }
        }

        foreach (var sector in TaggedSectors(line.Tag))
        {
            if (sector.SpecialData != null)
                continue;

            result = true;

            var plat = new DeltaPlat
            {
                Type = type,
                Sector = sector,
                Tag = line.Tag,
            };

            sector.SpecialData = plat;
            Thinkers.Add(plat);

            switch (type)
            {
                case DeltaPlatType.RaiseToNearestChange:
                    plat.Speed = PlatSpeed / 2;
                    sector.FloorPic = line.FrontSector.FloorPic;
                    plat.High = FindNextHighestFloor(sector, sector.FloorHeight);
                    plat.Status = PlatUp;
                    sector.Special = 0;
                    SectorSound(sector, "stnmov");
                    break;
                case DeltaPlatType.RaiseChange:
                    plat.Speed = PlatSpeed / 2;
                    sector.FloorPic = line.FrontSector.FloorPic;
                    plat.High = sector.FloorHeight + amount * DeltaMath.FracUnit;
                    plat.Status = PlatUp;
                    SectorSound(sector, "stnmov");
                    break;
                case DeltaPlatType.DownWaitUpStay:
                case DeltaPlatType.BlazeDownWaitUpStay:
                    plat.Speed = PlatSpeed * (type == DeltaPlatType.BlazeDownWaitUpStay ? 8 : 4);
                    plat.Low = Math.Min(FindLowestFloorSurrounding(sector), sector.FloorHeight);
                    plat.High = sector.FloorHeight;
                    plat.Wait = TicRate * PlatWait;
                    plat.Status = PlatDown;
                    SectorSound(sector, "pstart");
                    break;
                case DeltaPlatType.Perpetual:
                    plat.Speed = PlatSpeed;
                    plat.Low = Math.Min(FindLowestFloorSurrounding(sector), sector.FloorHeight);
                    plat.High = Math.Max(FindHighestFloorSurrounding(sector), sector.FloorHeight);
                    plat.Wait = TicRate * PlatWait;
                    plat.Status = Random() & 1;
                    SectorSound(sector, "pstart");
                    break;
            }
        }

        return result;
    }

    private void StopPlat(DeltaLine line)
    {
        foreach (var thinker in Thinkers)
        {
            if (thinker is DeltaPlat plat && plat.Tag == line.Tag && plat.Status != PlatStasis)
            {
                plat.OldStatus = plat.Status;
                plat.Status = PlatStasis;
            }
        }
    }

    public void CeilingThink(DeltaCeiling ceiling)
    {
        switch (ceiling.Direction)
        {
            case 1:
            {
                var result = MovePlane(ceiling.Sector, ceiling.Speed, ceiling.Top, false, true, 1);

                if ((LevelTime & 7) == 0 && ceiling.Type != DeltaCeilingType.SilentCrushAndRaise)
                    SectorSound(ceiling.Sector, "stnmov");

                if (result != DeltaMoveResult.PastDest)
                    return;

                if (ceiling.Type == DeltaCeilingType.RaiseToHighest)
                {
                    ceiling.Sector.SpecialData = null;
                    ceiling.Removed = true;
                    return;
                }

                ceiling.Direction = -1;
                break;
            }
            case -1:
            {
                var result = MovePlane(ceiling.Sector, ceiling.Speed, ceiling.Bottom, ceiling.Crush, true, -1);

                if ((LevelTime & 7) == 0 && ceiling.Type != DeltaCeilingType.SilentCrushAndRaise)
                    SectorSound(ceiling.Sector, "stnmov");

                if (result == DeltaMoveResult.PastDest)
                {
                    switch (ceiling.Type)
                    {
                        case DeltaCeilingType.CrushAndRaise:
                        case DeltaCeilingType.SilentCrushAndRaise:
                            ceiling.Speed = CeilingSpeed;
                            ceiling.Direction = 1;
                            break;
                        case DeltaCeilingType.FastCrushAndRaise:
                            ceiling.Direction = 1;
                            break;
                        default:
                            ceiling.Sector.SpecialData = null;
                            ceiling.Removed = true;
                            break;
                    }
                }
                else if (result == DeltaMoveResult.Crushed && ceiling.Type is DeltaCeilingType.CrushAndRaise or DeltaCeilingType.SilentCrushAndRaise or DeltaCeilingType.LowerAndCrush)
                {
                    ceiling.Speed = CeilingSpeed / 8;
                }

                break;
            }
        }
    }

    private bool DoCeiling(DeltaLine line, DeltaCeilingType type)
    {
        var result = false;

        if (type is DeltaCeilingType.CrushAndRaise or DeltaCeilingType.FastCrushAndRaise or DeltaCeilingType.SilentCrushAndRaise)
        {
            foreach (var thinker in Thinkers)
            {
                if (thinker is DeltaCeiling { Direction: 0 } stopped && stopped.Tag == line.Tag)
                {
                    stopped.Direction = stopped.OldDirection;
                    result = true;
                }
            }
        }

        foreach (var sector in TaggedSectors(line.Tag))
        {
            if (sector.SpecialData != null)
                continue;

            result = true;

            var ceiling = new DeltaCeiling
            {
                Type = type,
                Sector = sector,
                Speed = CeilingSpeed,
                Tag = line.Tag,
            };

            sector.SpecialData = ceiling;
            Thinkers.Add(ceiling);

            switch (type)
            {
                case DeltaCeilingType.FastCrushAndRaise:
                    ceiling.Crush = true;
                    ceiling.Top = sector.CeilingHeight;
                    ceiling.Bottom = sector.FloorHeight + 8 * DeltaMath.FracUnit;
                    ceiling.Direction = -1;
                    ceiling.Speed = CeilingSpeed * 2;
                    break;
                case DeltaCeilingType.CrushAndRaise:
                case DeltaCeilingType.SilentCrushAndRaise:
                    ceiling.Crush = true;
                    ceiling.Top = sector.CeilingHeight;
                    ceiling.Bottom = sector.FloorHeight + 8 * DeltaMath.FracUnit;
                    ceiling.Direction = -1;
                    break;
                case DeltaCeilingType.LowerAndCrush:
                    ceiling.Crush = true;
                    ceiling.Bottom = sector.FloorHeight + 8 * DeltaMath.FracUnit;
                    ceiling.Direction = -1;
                    break;
                case DeltaCeilingType.LowerToFloor:
                    ceiling.Bottom = sector.FloorHeight;
                    ceiling.Direction = -1;
                    break;
                case DeltaCeilingType.RaiseToHighest:
                    ceiling.Top = FindHighestCeilingSurrounding(sector);
                    ceiling.Direction = 1;
                    break;
            }
        }

        return result;
    }

    private void StopCeiling(DeltaLine line)
    {
        foreach (var thinker in Thinkers)
        {
            if (thinker is DeltaCeiling ceiling && ceiling.Tag == line.Tag && ceiling.Direction != 0)
            {
                ceiling.OldDirection = ceiling.Direction;
                ceiling.Direction = 0;
            }
        }
    }

    private void LightTurnOn(DeltaLine line, int level)
    {
        foreach (var sector in TaggedSectors(line.Tag))
        {
            var bright = level;

            if (level == 0)
                bright = Math.Max(sector.LightLevel, FindMaxSurroundingLight(sector));

            sector.LightLevel = bright;
        }
    }

    private void LightToLowest(DeltaLine line)
    {
        foreach (var sector in TaggedSectors(line.Tag))
        {
            sector.LightLevel = FindMinSurroundingLight(sector, sector.LightLevel);
        }
    }

    private void StartStrobing(DeltaLine line)
    {
        foreach (var sector in TaggedSectors(line.Tag))
        {
            if (sector.SpecialData != null)
                continue;

            AddStrobe(sector, 35, false);
        }
    }

    private bool Teleport(DeltaLine line, int side, DeltaMobj thing)
    {
        if ((thing.Flags & DeltaFlags.Missile) != 0 || side == 1)
            return false;

        foreach (var dest in TeleportDests)
        {
            if (dest.Sector.Tag != line.Tag)
                continue;

            var oldX = thing.X;
            var oldY = thing.Y;
            var oldZ = thing.Z;

            if (!TeleportMove(thing, dest.X, dest.Y))
                return false;

            thing.Z = thing.FloorZ;

            if (thing.Player is { } player)
                player.ViewZ = thing.Z + player.ViewHeightCurrent;

            SpawnMobj(oldX, oldY, oldZ, DeltaInfo.TeleportFog);

            var fog = SpawnMobj(dest.X + 20 * DeltaMath.Cos(dest.Angle), dest.Y + 20 * DeltaMath.Sin(dest.Angle), thing.Z, DeltaInfo.TeleportFog);
            StartSound(fog, "telept");

            if (thing.Player != null)
                thing.ReactionTime = 18;

            thing.Angle = dest.Angle;
            thing.MomX = 0;
            thing.MomY = 0;
            thing.MomZ = 0;
            return true;
        }

        return false;
    }

    private static readonly HashSet<int> MonsterCrossable = new() { 39, 97, 125, 126, 4, 10, 88 };

    private void CrossSpecialLine(DeltaLine line, int side, DeltaMobj thing)
    {
        if (thing.Player == null)
        {
            if ((thing.Flags & DeltaFlags.Missile) != 0)
                return;

            if (!MonsterCrossable.Contains(line.Special))
                return;
        }
        else if (line.Special is 125 or 126)
        {
            return;
        }

        var once = true;

        switch (line.Special)
        {
            case 2:
                DoDoor(line, DeltaDoorType.Open);
                break;
            case 3:
                DoDoor(line, DeltaDoorType.Close);
                break;
            case 4:
                DoDoor(line, DeltaDoorType.Normal);
                break;
            case 5:
                DoFloor(line, DeltaFloorType.RaiseToLowestCeiling);
                break;
            case 6:
                DoCeiling(line, DeltaCeilingType.FastCrushAndRaise);
                break;
            case 8:
                BuildStairs(line, false);
                break;
            case 10:
                DoPlat(line, DeltaPlatType.DownWaitUpStay, 0);
                break;
            case 12:
                LightTurnOn(line, 0);
                break;
            case 13:
                LightTurnOn(line, 255);
                break;
            case 16:
                DoDoor(line, DeltaDoorType.Close30Open);
                break;
            case 17:
                StartStrobing(line);
                break;
            case 19:
                DoFloor(line, DeltaFloorType.LowerToHighest);
                break;
            case 22:
                DoPlat(line, DeltaPlatType.RaiseToNearestChange, 0);
                break;
            case 25:
                DoCeiling(line, DeltaCeilingType.CrushAndRaise);
                break;
            case 30:
                DoFloor(line, DeltaFloorType.RaiseToTexture);
                break;
            case 35:
                LightTurnOn(line, 35);
                break;
            case 36:
                DoFloor(line, DeltaFloorType.TurboLower);
                break;
            case 37:
                DoFloor(line, DeltaFloorType.LowerToLowestChange);
                break;
            case 38:
                DoFloor(line, DeltaFloorType.LowerToLowest);
                break;
            case 39:
                Teleport(line, side, thing);
                break;
            case 40:
                DoCeiling(line, DeltaCeilingType.RaiseToHighest);
                DoFloor(line, DeltaFloorType.LowerToLowest);
                break;
            case 44:
                DoCeiling(line, DeltaCeilingType.LowerAndCrush);
                break;
            case 52:
                ExitLevel();
                break;
            case 53:
                DoPlat(line, DeltaPlatType.Perpetual, 0);
                break;
            case 54:
                StopPlat(line);
                break;
            case 56:
                DoFloor(line, DeltaFloorType.RaiseCrush);
                break;
            case 57:
                StopCeiling(line);
                break;
            case 58:
                DoFloor(line, DeltaFloorType.Raise24);
                break;
            case 59:
                DoFloor(line, DeltaFloorType.Raise24Change);
                break;
            case 100:
                BuildStairs(line, true);
                break;
            case 104:
                LightToLowest(line);
                break;
            case 108:
                DoDoor(line, DeltaDoorType.BlazeRaise);
                break;
            case 109:
                DoDoor(line, DeltaDoorType.BlazeOpen);
                break;
            case 110:
                DoDoor(line, DeltaDoorType.BlazeClose);
                break;
            case 119:
                DoFloor(line, DeltaFloorType.RaiseToNextHigher);
                break;
            case 121:
                DoPlat(line, DeltaPlatType.BlazeDownWaitUpStay, 0);
                break;
            case 124:
                ExitLevel();
                break;
            case 125:
                Teleport(line, side, thing);
                break;
            case 130:
                DoFloor(line, DeltaFloorType.TurboRaiseToNextHigher);
                break;
            case 141:
                DoCeiling(line, DeltaCeilingType.SilentCrushAndRaise);
                break;
            default:
                once = false;
                break;
        }

        if (once)
        {
            line.Special = 0;
            return;
        }

        switch (line.Special)
        {
            case 72:
                DoCeiling(line, DeltaCeilingType.LowerAndCrush);
                break;
            case 73:
                DoCeiling(line, DeltaCeilingType.CrushAndRaise);
                break;
            case 74:
                StopCeiling(line);
                break;
            case 75:
                DoDoor(line, DeltaDoorType.Close);
                break;
            case 76:
                DoDoor(line, DeltaDoorType.Close30Open);
                break;
            case 77:
                DoCeiling(line, DeltaCeilingType.FastCrushAndRaise);
                break;
            case 79:
                LightTurnOn(line, 35);
                break;
            case 80:
                LightTurnOn(line, 0);
                break;
            case 81:
                LightTurnOn(line, 255);
                break;
            case 82:
                DoFloor(line, DeltaFloorType.LowerToLowest);
                break;
            case 83:
                DoFloor(line, DeltaFloorType.LowerToHighest);
                break;
            case 84:
                DoFloor(line, DeltaFloorType.LowerToLowestChange);
                break;
            case 86:
                DoDoor(line, DeltaDoorType.Open);
                break;
            case 87:
                DoPlat(line, DeltaPlatType.Perpetual, 0);
                break;
            case 88:
                DoPlat(line, DeltaPlatType.DownWaitUpStay, 0);
                break;
            case 89:
                StopPlat(line);
                break;
            case 90:
                DoDoor(line, DeltaDoorType.Normal);
                break;
            case 91:
                DoFloor(line, DeltaFloorType.RaiseToLowestCeiling);
                break;
            case 92:
                DoFloor(line, DeltaFloorType.Raise24);
                break;
            case 93:
                DoFloor(line, DeltaFloorType.Raise24Change);
                break;
            case 94:
                DoFloor(line, DeltaFloorType.RaiseCrush);
                break;
            case 95:
                DoPlat(line, DeltaPlatType.RaiseToNearestChange, 0);
                break;
            case 96:
                DoFloor(line, DeltaFloorType.RaiseToTexture);
                break;
            case 97:
                Teleport(line, side, thing);
                break;
            case 98:
                DoFloor(line, DeltaFloorType.TurboLower);
                break;
            case 105:
                DoDoor(line, DeltaDoorType.BlazeRaise);
                break;
            case 106:
                DoDoor(line, DeltaDoorType.BlazeOpen);
                break;
            case 107:
                DoDoor(line, DeltaDoorType.BlazeClose);
                break;
            case 120:
                DoPlat(line, DeltaPlatType.BlazeDownWaitUpStay, 0);
                break;
            case 126:
                Teleport(line, side, thing);
                break;
            case 128:
                DoFloor(line, DeltaFloorType.RaiseToNextHigher);
                break;
            case 129:
                DoFloor(line, DeltaFloorType.TurboRaiseToNextHigher);
                break;
        }
    }

    private bool UseSpecialLine(DeltaMobj thing, DeltaLine line, int side)
    {
        if (side != 0)
            return false;

        if (thing.Player == null)
        {
            if ((line.Flags & DeltaLine.Secret) != 0)
                return false;

            if (line.Special is not (1 or 32 or 33 or 34))
                return false;
        }

        switch (line.Special)
        {
            case 1:
                VerticalDoor(line, thing, -1, DeltaDoorType.Normal, false);
                return true;
            case 26:
                VerticalDoor(line, thing, 0, DeltaDoorType.Normal, false);
                return true;
            case 27:
                VerticalDoor(line, thing, 2, DeltaDoorType.Normal, false);
                return true;
            case 28:
                VerticalDoor(line, thing, 1, DeltaDoorType.Normal, false);
                return true;
            case 31:
                VerticalDoor(line, thing, -1, DeltaDoorType.Open, true);
                return true;
            case 32:
                VerticalDoor(line, thing, 0, DeltaDoorType.Open, true);
                return true;
            case 33:
                VerticalDoor(line, thing, 1, DeltaDoorType.Open, true);
                return true;
            case 34:
                VerticalDoor(line, thing, 2, DeltaDoorType.Open, true);
                return true;
            case 117:
                VerticalDoor(line, thing, -1, DeltaDoorType.BlazeRaise, false);
                return true;
            case 118:
                VerticalDoor(line, thing, -1, DeltaDoorType.BlazeOpen, true);
                return true;
        }

        var used = true;
        var repeat = false;

        switch (line.Special)
        {
            case 7:
                used = BuildStairs(line, false);
                break;
            case 9:
                used = DoFloor(line, DeltaFloorType.LowerToLowest);
                break;
            case 11:
                ChangeSwitchTexture(line, false, true);
                ExitLevel();
                return true;
            case 14:
                used = DoPlat(line, DeltaPlatType.RaiseChange, 32);
                break;
            case 15:
                used = DoPlat(line, DeltaPlatType.RaiseChange, 24);
                break;
            case 18:
                used = DoFloor(line, DeltaFloorType.RaiseToNextHigher);
                break;
            case 20:
                used = DoPlat(line, DeltaPlatType.RaiseToNearestChange, 0);
                break;
            case 21:
                used = DoPlat(line, DeltaPlatType.DownWaitUpStay, 0);
                break;
            case 23:
                used = DoFloor(line, DeltaFloorType.LowerToLowest);
                break;
            case 29:
                used = DoDoor(line, DeltaDoorType.Normal);
                break;
            case 41:
                used = DoCeiling(line, DeltaCeilingType.LowerToFloor);
                break;
            case 49:
                used = DoCeiling(line, DeltaCeilingType.CrushAndRaise);
                break;
            case 50:
                used = DoDoor(line, DeltaDoorType.Close);
                break;
            case 51:
                ChangeSwitchTexture(line, false, true);
                ExitLevel();
                return true;
            case 55:
                used = DoFloor(line, DeltaFloorType.RaiseCrush);
                break;
            case 71:
                used = DoFloor(line, DeltaFloorType.TurboLower);
                break;
            case 101:
                used = DoFloor(line, DeltaFloorType.RaiseToLowestCeiling);
                break;
            case 102:
                used = DoFloor(line, DeltaFloorType.LowerToHighest);
                break;
            case 103:
                used = DoDoor(line, DeltaDoorType.Open);
                break;
            case 111:
                used = DoDoor(line, DeltaDoorType.BlazeRaise);
                break;
            case 112:
                used = DoDoor(line, DeltaDoorType.BlazeOpen);
                break;
            case 113:
                used = DoDoor(line, DeltaDoorType.BlazeClose);
                break;
            case 122:
                used = DoPlat(line, DeltaPlatType.BlazeDownWaitUpStay, 0);
                break;
            case 127:
                used = BuildStairs(line, true);
                break;
            case 131:
                used = DoFloor(line, DeltaFloorType.TurboRaiseToNextHigher);
                break;
            case 133:
                used = DoLockedDoor(line, thing, 0, DeltaDoorType.BlazeOpen);
                break;
            case 135:
                used = DoLockedDoor(line, thing, 1, DeltaDoorType.BlazeOpen);
                break;
            case 137:
                used = DoLockedDoor(line, thing, 2, DeltaDoorType.BlazeOpen);
                break;
            case 140:
                used = DoFloor(line, DeltaFloorType.Raise512);
                break;
            default:
                repeat = true;
                used = false;
                break;
        }

        if (!repeat)
        {
            if (used)
                ChangeSwitchTexture(line, false, false);

            return true;
        }

        used = true;

        switch (line.Special)
        {
            case 42:
                used = DoDoor(line, DeltaDoorType.Close);
                break;
            case 43:
                used = DoCeiling(line, DeltaCeilingType.LowerToFloor);
                break;
            case 45:
                used = DoFloor(line, DeltaFloorType.LowerToHighest);
                break;
            case 60:
                used = DoFloor(line, DeltaFloorType.LowerToLowest);
                break;
            case 61:
                used = DoDoor(line, DeltaDoorType.Open);
                break;
            case 62:
                used = DoPlat(line, DeltaPlatType.DownWaitUpStay, 0);
                break;
            case 63:
                used = DoDoor(line, DeltaDoorType.Normal);
                break;
            case 64:
                used = DoFloor(line, DeltaFloorType.RaiseToLowestCeiling);
                break;
            case 65:
                used = DoFloor(line, DeltaFloorType.RaiseCrush);
                break;
            case 66:
                used = DoPlat(line, DeltaPlatType.RaiseChange, 24);
                break;
            case 67:
                used = DoPlat(line, DeltaPlatType.RaiseChange, 32);
                break;
            case 68:
                used = DoPlat(line, DeltaPlatType.RaiseToNearestChange, 0);
                break;
            case 69:
                used = DoFloor(line, DeltaFloorType.RaiseToNextHigher);
                break;
            case 70:
                used = DoFloor(line, DeltaFloorType.TurboLower);
                break;
            case 99:
                used = DoLockedDoor(line, thing, 0, DeltaDoorType.BlazeOpen);
                break;
            case 114:
                used = DoDoor(line, DeltaDoorType.BlazeRaise);
                break;
            case 115:
                used = DoDoor(line, DeltaDoorType.BlazeOpen);
                break;
            case 116:
                used = DoDoor(line, DeltaDoorType.BlazeClose);
                break;
            case 123:
                used = DoPlat(line, DeltaPlatType.BlazeDownWaitUpStay, 0);
                break;
            case 132:
                used = DoFloor(line, DeltaFloorType.TurboRaiseToNextHigher);
                break;
            case 134:
                used = DoLockedDoor(line, thing, 1, DeltaDoorType.BlazeOpen);
                break;
            case 136:
                used = DoLockedDoor(line, thing, 2, DeltaDoorType.BlazeOpen);
                break;
            case 138:
                LightTurnOn(line, 255);
                break;
            case 139:
                LightTurnOn(line, 35);
                break;
            default:
                return false;
        }

        if (used)
            ChangeSwitchTexture(line, true, false);

        return true;
    }

    private void ShootSpecialLine(DeltaMobj thing, DeltaLine line)
    {
        if (thing.Player == null && line.Special != 46)
            return;

        switch (line.Special)
        {
            case 24:
                DoFloor(line, DeltaFloorType.RaiseToLowestCeiling);
                ChangeSwitchTexture(line, false, false);
                break;
            case 46:
                DoDoor(line, DeltaDoorType.Open);
                ChangeSwitchTexture(line, true, false);
                break;
            case 47:
                DoPlat(line, DeltaPlatType.RaiseToNearestChange, 0);
                ChangeSwitchTexture(line, false, false);
                break;
        }
    }

    private void ChangeSwitchTexture(DeltaLine line, bool repeat, bool exit)
    {
        if (!repeat)
            line.Special = 0;

        var side = line.Front;
        var textures = new[] { side.TopTexture, side.MidTexture, side.BottomTexture };

        for (var where = 0; where < 3; where++)
        {
            if (textures[where] < 0 || !Assets.Switches.TryGetValue(textures[where], out var other))
                continue;

            SectorSound(line.FrontSector, exit ? "swtchx" : "swtchn");
            SetSideTexture(side, where, other);

            if (repeat)
            {
                _buttons.Add(new Button
                {
                    Line = line,
                    Where = where,
                    Texture = textures[where],
                    Timer = TicRate,
                });
            }

            return;
        }
    }

    private static void SetSideTexture(DeltaSide side, int where, int texture)
    {
        switch (where)
        {
            case 0:
                side.TopTexture = texture;
                break;
            case 1:
                side.MidTexture = texture;
                break;
            default:
                side.BottomTexture = texture;
                break;
        }
    }

    private void UpdateButtons()
    {
        for (var i = _buttons.Count - 1; i >= 0; i--)
        {
            var button = _buttons[i];

            if (--button.Timer > 0)
                continue;

            SetSideTexture(button.Line.Front, button.Where, button.Texture);
            SectorSound(button.Line.FrontSector, "swtchn");
            _buttons.RemoveAt(i);
        }
    }

    private void PlayerInSpecialSector(DeltaPlayer p)
    {
        var mo = p.Mo;
        var sector = mo.Sector;

        if (mo.Z != sector.FloorHeight)
            return;

        switch (sector.Special)
        {
            case 5:
                if (p.IronFeet == 0 && (LevelTime & 31) == 0)
                    Damage(mo, null, null, 10);
                break;
            case 7:
                if (p.IronFeet == 0 && (LevelTime & 31) == 0)
                    Damage(mo, null, null, 5);
                break;
            case 16:
            case 4:
                if ((p.IronFeet == 0 || Random() < 5) && (LevelTime & 31) == 0)
                    Damage(mo, null, null, 20);
                break;
            case 9:
                p.Secrets++;
                sector.Special = 0;
                Message("adt-arena-delta-secret");
                StartSound(null, "getpow");
                break;
            case 11:
                if ((LevelTime & 31) == 0)
                    Damage(mo, null, null, 20);

                if (p.Health <= 10)
                    ExitLevel();

                break;
        }
    }
}
