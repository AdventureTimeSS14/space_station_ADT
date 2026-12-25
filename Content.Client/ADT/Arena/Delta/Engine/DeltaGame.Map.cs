namespace Content.Client.ADT.Arena.Delta.Engine;

public sealed partial class DeltaGame
{
    public const int MaxRadius = 32 * DeltaMath.FracUnit;
    public const int MaxStep = 24 * DeltaMath.FracUnit;
    public const int MaxMove = 30 * DeltaMath.FracUnit;
    public const int Gravity = DeltaMath.FracUnit;
    public const int StopSpeed = 0x1000;
    public const int Friction = 0xE800;
    public const int FloatSpeed = 4 * DeltaMath.FracUnit;
    public const int MeleeRange = 64 * DeltaMath.FracUnit;
    public const int MissileRange = 2048 * DeltaMath.FracUnit;
    public const int UseRange = 64 * DeltaMath.FracUnit;

    private DeltaMobj _tmThing = default!;
    private DeltaFlags _tmFlags;
    private int _tmX;
    private int _tmY;
    private int _tmLeft;
    private int _tmRight;
    private int _tmBottom;
    private int _tmTop;
    private int _tmFloorZ;
    private int _tmCeilingZ;
    private int _tmDropoffZ;
    private bool _floatOk;
    private bool _heightClip;
    private DeltaLine? _blockLine;
    private DeltaLine? _floorLine;
    private DeltaLine? _ceilingLine;
    private readonly List<DeltaLine> _specHit = new();

    private int _openTop;
    private int _openBottom;
    private int _openRange;
    private int _lowFloor;

    private DeltaMobj? _lineTarget;

    private struct Intercept
    {
        public int Frac;
        public DeltaLine? Line;
        public DeltaMobj? Thing;
    }

    private readonly List<Intercept> _intercepts = new();

    private static int CompareIntercepts(Intercept a, Intercept b)
    {
        if (a.Frac != b.Frac)
            return a.Frac < b.Frac ? -1 : 1;

        var ak = a.Line != null ? a.Line.Index : 1000000 + a.Thing!.Id;
        var bk = b.Line != null ? b.Line.Index : 1000000 + b.Thing!.Id;
        return ak.CompareTo(bk);
    }

    private void LineOpening(DeltaLine line)
    {
        if (line.Back == null || line.BackSector == null)
        {
            _openRange = 0;
            return;
        }

        var front = line.FrontSector;
        var back = line.BackSector;

        _openTop = Math.Min(front.CeilingHeight, back.CeilingHeight);

        if (front.FloorHeight > back.FloorHeight)
        {
            _openBottom = front.FloorHeight;
            _lowFloor = back.FloorHeight;
        }
        else
        {
            _openBottom = back.FloorHeight;
            _lowFloor = front.FloorHeight;
        }

        _openRange = _openTop - _openBottom;
    }

    private bool CheckPosition(DeltaMobj thing, int x, int y)
    {
        _tmThing = thing;
        _tmFlags = thing.Flags;
        _tmX = x;
        _tmY = y;
        _tmTop = y + thing.Radius;
        _tmBottom = y - thing.Radius;
        _tmRight = x + thing.Radius;
        _tmLeft = x - thing.Radius;

        var sector = Level.PointInSubsector(x, y).Sector;
        _tmFloorZ = sector.FloorHeight;
        _tmDropoffZ = sector.FloorHeight;
        _tmCeilingZ = sector.CeilingHeight;

        _validCount++;
        _specHit.Clear();
        _blockLine = null;
        _floorLine = null;
        _ceilingLine = null;

        if ((_tmFlags & DeltaFlags.NoClip) != 0)
            return true;

        if (!_heightClip)
        {
            var xl = Level.BlockX(_tmLeft - MaxRadius);
            var xh = Level.BlockX(_tmRight + MaxRadius);
            var yl = Level.BlockY(_tmBottom - MaxRadius);
            var yh = Level.BlockY(_tmTop + MaxRadius);

            for (var bx = xl; bx <= xh; bx++)
            {
                for (var by = yl; by <= yh; by++)
                {
                    if (!Level.ValidBlock(bx, by))
                        continue;

                    var list = Level.BlockThings[by * Level.BlockWidth + bx];

                    for (var i = list.Count - 1; i >= 0; i--)
                    {
                        if (i >= list.Count)
                            continue;

                        if (!CheckThing(list[i]))
                            return false;
                    }
                }
            }
        }

        {
            var xl = Level.BlockX(_tmLeft);
            var xh = Level.BlockX(_tmRight);
            var yl = Level.BlockY(_tmBottom);
            var yh = Level.BlockY(_tmTop);

            for (var bx = xl; bx <= xh; bx++)
            {
                for (var by = yl; by <= yh; by++)
                {
                    if (!Level.ValidBlock(bx, by))
                        continue;

                    foreach (var index in Level.BlockLines[by * Level.BlockWidth + bx])
                    {
                        var line = Level.Lines[index];

                        if (line.ValidCount == _validCount)
                            continue;

                        line.ValidCount = _validCount;

                        if (!CheckLine(line))
                            return false;
                    }
                }
            }
        }

        return true;
    }

    private bool CheckThing(DeltaMobj mo)
    {
        if (mo == _tmThing || mo.Removed)
            return true;

        if ((mo.Flags & (DeltaFlags.Solid | DeltaFlags.Special | DeltaFlags.Shootable)) == 0)
            return true;

        var blockDist = mo.Radius + _tmThing.Radius;

        if (Math.Abs(mo.X - _tmX) >= blockDist || Math.Abs(mo.Y - _tmY) >= blockDist)
            return true;

        if ((_tmThing.Flags & DeltaFlags.SkullFly) != 0)
        {
            var damage = (Random() % 8 + 1) * _tmThing.Def.Damage;
            Damage(mo, _tmThing, _tmThing, damage);

            _tmThing.Flags &= ~DeltaFlags.SkullFly;
            _tmThing.MomX = 0;
            _tmThing.MomY = 0;
            _tmThing.MomZ = 0;
            SetState(_tmThing, _tmThing.Def.SpawnState);
            return false;
        }

        if ((_tmThing.Flags & DeltaFlags.Missile) != 0)
        {
            if (_tmThing.Z > mo.Z + mo.Height || _tmThing.Z + _tmThing.Height < mo.Z)
                return true;

            if (_tmThing.Target is { } shooter && (shooter.Def == mo.Def || SameSpecies(shooter.Def, mo.Def)))
            {
                if (mo == shooter)
                    return true;

                if (mo.Player == null)
                    return false;
            }

            if ((mo.Flags & DeltaFlags.Shootable) == 0)
                return (mo.Flags & DeltaFlags.Solid) == 0;

            var damage = (Random() % 8 + 1) * _tmThing.Def.Damage;
            Damage(mo, _tmThing, _tmThing.Target, damage);
            return false;
        }

        if ((mo.Flags & DeltaFlags.Special) != 0)
        {
            var solid = (mo.Flags & DeltaFlags.Solid) != 0;

            if ((_tmFlags & DeltaFlags.Pickup) != 0)
                TouchSpecial(mo, _tmThing);

            return !solid;
        }

        return (mo.Flags & DeltaFlags.Solid) == 0;
    }

    private static bool SameSpecies(DeltaThingDef a, DeltaThingDef b)
    {
        return (a == DeltaInfo.Knight && b == DeltaInfo.Baron) || (a == DeltaInfo.Baron && b == DeltaInfo.Knight);
    }

    private bool CheckLine(DeltaLine line)
    {
        if (_tmRight <= line.MinX || _tmLeft >= line.MaxX || _tmTop <= line.MinY || _tmBottom >= line.MaxY)
            return true;

        if (DeltaLevel.BoxOnLineSide(_tmLeft, _tmRight, _tmBottom, _tmTop, line) != -1)
            return true;

        if (line.Back == null)
        {
            _blockLine = line;
            return false;
        }

        if ((_tmFlags & DeltaFlags.Missile) == 0)
        {
            if ((line.Flags & DeltaLine.Blocking) != 0)
            {
                _blockLine = line;
                return false;
            }

            if (_tmThing.Player == null && (line.Flags & DeltaLine.BlockMonsters) != 0)
            {
                _blockLine = line;
                return false;
            }
        }

        LineOpening(line);

        if (_openTop < _tmCeilingZ)
        {
            _tmCeilingZ = _openTop;
            _ceilingLine = line;
        }

        if (_openBottom > _tmFloorZ)
        {
            _tmFloorZ = _openBottom;
            _floorLine = line;
        }

        if (_lowFloor < _tmDropoffZ)
            _tmDropoffZ = _lowFloor;

        if (line.Special != 0)
            _specHit.Add(line);

        return true;
    }

    private bool TryMove(DeltaMobj thing, int x, int y)
    {
        _floatOk = false;

        if (!CheckPosition(thing, x, y))
            return false;

        if ((thing.Flags & DeltaFlags.NoClip) == 0)
        {
            if (_tmCeilingZ - _tmFloorZ < thing.Height)
            {
                _blockLine ??= _ceilingLine ?? _floorLine;
                return false;
            }

            _floatOk = true;

            if (_tmCeilingZ - thing.Z < thing.Height)
            {
                _blockLine ??= _ceilingLine;
                return false;
            }

            if (_tmFloorZ - thing.Z > MaxStep)
            {
                _blockLine ??= _floorLine;
                return false;
            }

            if ((thing.Flags & (DeltaFlags.Dropoff | DeltaFlags.Float)) == 0 && _tmFloorZ - _tmDropoffZ > MaxStep)
                return false;
        }

        var oldX = thing.X;
        var oldY = thing.Y;

        Unlink(thing);
        thing.FloorZ = _tmFloorZ;
        thing.CeilingZ = _tmCeilingZ;
        thing.X = x;
        thing.Y = y;
        Link(thing);

        if ((thing.Flags & DeltaFlags.NoClip) != 0 || _specHit.Count == 0)
            return true;

        var crossed = _specHit.ToArray();

        for (var i = crossed.Length - 1; i >= 0; i--)
        {
            var line = crossed[i];
            var side = DeltaLevel.PointOnLineSide(thing.X, thing.Y, line);
            var oldSide = DeltaLevel.PointOnLineSide(oldX, oldY, line);

            if (side != oldSide && line.Special != 0)
                CrossSpecialLine(line, oldSide, thing);
        }

        return true;
    }

    private bool TeleportMove(DeltaMobj thing, int x, int y)
    {
        var top = y + thing.Radius;
        var bottom = y - thing.Radius;
        var right = x + thing.Radius;
        var left = x - thing.Radius;

        var xl = Level.BlockX(left - MaxRadius);
        var xh = Level.BlockX(right + MaxRadius);
        var yl = Level.BlockY(bottom - MaxRadius);
        var yh = Level.BlockY(top + MaxRadius);

        var victims = new List<DeltaMobj>();

        for (var bx = xl; bx <= xh; bx++)
        {
            for (var by = yl; by <= yh; by++)
            {
                if (!Level.ValidBlock(bx, by))
                    continue;

                foreach (var mo in Level.BlockThings[by * Level.BlockWidth + bx])
                {
                    if (mo == thing || (mo.Flags & DeltaFlags.Shootable) == 0)
                        continue;

                    var dist = mo.Radius + thing.Radius;

                    if (Math.Abs(mo.X - x) >= dist || Math.Abs(mo.Y - y) >= dist)
                        continue;

                    if (thing.Player == null)
                        return false;

                    victims.Add(mo);
                }
            }
        }

        foreach (var victim in victims)
        {
            Damage(victim, thing, thing, 10000);
        }

        var sector = Level.PointInSubsector(x, y).Sector;

        Unlink(thing);
        thing.X = x;
        thing.Y = y;
        thing.FloorZ = sector.FloorHeight;
        thing.CeilingZ = sector.CeilingHeight;
        Link(thing);
        return true;
    }

    private void SlideMove(DeltaMobj mo)
    {
        if (_blockLine is { } line)
        {
            long lx = line.Dx >> 8;
            long ly = line.Dy >> 8;
            var length = lx * lx + ly * ly;

            if (length > 0)
            {
                var dot = ((long) mo.MomX * lx + (long) mo.MomY * ly) / 256;
                var nx = (int) (dot * lx / length * 256);
                var ny = (int) (dot * ly / length * 256);

                if ((nx != 0 || ny != 0) && TryMove(mo, mo.X + nx, mo.Y + ny))
                {
                    mo.MomX = nx;
                    mo.MomY = ny;
                    return;
                }
            }
        }

        if (TryMove(mo, mo.X, mo.Y + mo.MomY))
        {
            mo.MomX = 0;
            return;
        }

        if (TryMove(mo, mo.X + mo.MomX, mo.Y))
        {
            mo.MomY = 0;
            return;
        }

        mo.MomX = 0;
        mo.MomY = 0;
    }

    private void XYMovement(DeltaMobj mo)
    {
        if (mo.MomX == 0 && mo.MomY == 0)
        {
            if ((mo.Flags & DeltaFlags.SkullFly) != 0)
            {
                mo.Flags &= ~DeltaFlags.SkullFly;
                mo.MomZ = 0;
                SetState(mo, mo.Def.SpawnState);
            }

            return;
        }

        mo.MomX = Math.Clamp(mo.MomX, -MaxMove, MaxMove);
        mo.MomY = Math.Clamp(mo.MomY, -MaxMove, MaxMove);

        var xMove = mo.MomX;
        var yMove = mo.MomY;

        do
        {
            int tryX;
            int tryY;

            if (xMove > MaxMove / 2 || yMove > MaxMove / 2 || xMove < -MaxMove / 2 || yMove < -MaxMove / 2)
            {
                tryX = mo.X + xMove / 2;
                tryY = mo.Y + yMove / 2;
                xMove >>= 1;
                yMove >>= 1;
            }
            else
            {
                tryX = mo.X + xMove;
                tryY = mo.Y + yMove;
                xMove = 0;
                yMove = 0;
            }

            if (TryMove(mo, tryX, tryY))
                continue;

            if (mo.Removed)
                return;

            if (mo.Player != null)
            {
                SlideMove(mo);
                break;
            }

            if ((mo.Flags & DeltaFlags.Missile) != 0)
            {
                if (_blockLine is { BackSector: { } back } && back.CeilingPic == Assets.SkyFlat && mo.Z > back.CeilingHeight)
                {
                    Remove(mo);
                    return;
                }

                ExplodeMissile(mo);
                return;
            }

            mo.MomX = 0;
            mo.MomY = 0;
            break;
        }
        while (xMove != 0 || yMove != 0);

        if ((mo.Flags & (DeltaFlags.Missile | DeltaFlags.SkullFly)) != 0 || mo.Removed)
            return;

        if (mo.Z > mo.FloorZ)
            return;

        if ((mo.Flags & DeltaFlags.Corpse) != 0 && mo.FloorZ != mo.Sector.FloorHeight)
        {
            if (mo.MomX > DeltaMath.FracUnit / 4 || mo.MomX < -DeltaMath.FracUnit / 4 || mo.MomY > DeltaMath.FracUnit / 4 || mo.MomY < -DeltaMath.FracUnit / 4)
                return;
        }

        var idle = mo.Player == null || (_cmd.Forward == 0 && _cmd.Side == 0);

        if (mo.MomX > -StopSpeed && mo.MomX < StopSpeed && mo.MomY > -StopSpeed && mo.MomY < StopSpeed && idle)
        {
            mo.MomX = 0;
            mo.MomY = 0;
            return;
        }

        mo.MomX = DeltaMath.Mul(mo.MomX, Friction);
        mo.MomY = DeltaMath.Mul(mo.MomY, Friction);
    }

    private void ZMovement(DeltaMobj mo)
    {
        if (mo.Player is { } player && mo.Z < mo.FloorZ)
        {
            player.ViewHeightCurrent -= mo.FloorZ - mo.Z;
            player.DeltaViewHeight = (DeltaPlayer.ViewHeight - player.ViewHeightCurrent) >> 3;
        }

        mo.Z += mo.MomZ;

        if ((mo.Flags & DeltaFlags.Float) != 0 && mo.Target is { } target && (mo.Flags & DeltaFlags.SkullFly) == 0)
        {
            var dist = DeltaMath.ApproxDistance(mo.X - target.X, mo.Y - target.Y);
            var delta = target.Z + (mo.Height >> 1) - mo.Z;

            if (delta < 0 && dist < -(delta * 3))
                mo.Z -= FloatSpeed;
            else if (delta > 0 && dist < delta * 3)
                mo.Z += FloatSpeed;
        }

        if (mo.Z <= mo.FloorZ)
        {
            if ((mo.Flags & DeltaFlags.SkullFly) != 0)
                mo.MomZ = -mo.MomZ;

            if (mo.MomZ < 0)
            {
                if (mo.Player is { } landing && mo.MomZ < -Gravity * 8)
                {
                    landing.DeltaViewHeight = mo.MomZ >> 3;
                    StartSound(mo, "oof");
                }

                mo.MomZ = 0;
            }

            mo.Z = mo.FloorZ;

            if ((mo.Flags & DeltaFlags.Missile) != 0 && (mo.Flags & DeltaFlags.NoClip) == 0)
            {
                ExplodeMissile(mo);
                return;
            }
        }
        else if ((mo.Flags & DeltaFlags.NoGravity) == 0)
        {
            mo.MomZ = mo.MomZ == 0 ? -Gravity * 2 : mo.MomZ - Gravity;
        }

        if (mo.Z + mo.Height <= mo.CeilingZ)
            return;

        if (mo.MomZ > 0)
            mo.MomZ = 0;

        mo.Z = mo.CeilingZ - mo.Height;

        if ((mo.Flags & DeltaFlags.SkullFly) != 0)
            mo.MomZ = -mo.MomZ;

        if ((mo.Flags & DeltaFlags.Missile) == 0 || (mo.Flags & DeltaFlags.NoClip) != 0)
            return;

        if (mo.Sector.CeilingPic == Assets.SkyFlat)
        {
            Remove(mo);
            return;
        }

        ExplodeMissile(mo);
    }

    private void ExplodeMissile(DeltaMobj mo)
    {
        mo.MomX = 0;
        mo.MomY = 0;
        mo.MomZ = 0;
        mo.Flags &= ~DeltaFlags.Missile;

        if (!SetState(mo, mo.Def.DeathState))
            return;

        mo.Tics -= Random() & 3;

        if (mo.Tics < 1)
            mo.Tics = 1;

        StartSound(mo, mo.Def.DeathSound);
    }

    private bool ThingHeightClip(DeltaMobj thing)
    {
        var onFloor = thing.Z == thing.FloorZ;

        _heightClip = true;
        CheckPosition(thing, thing.X, thing.Y);
        _heightClip = false;

        thing.FloorZ = _tmFloorZ;
        thing.CeilingZ = _tmCeilingZ;

        if (onFloor)
            thing.Z = thing.FloorZ;
        else if (thing.Z + thing.Height > thing.CeilingZ)
            thing.Z = thing.CeilingZ - thing.Height;

        return thing.CeilingZ - thing.FloorZ >= thing.Height;
    }

    private bool ChangeSector(DeltaSector sector, bool crush)
    {
        var noFit = false;
        var count = Mobjs.Count;

        for (var i = 0; i < count; i++)
        {
            var mo = Mobjs[i];

            if (mo.Removed)
                continue;

            if (mo.X + mo.Radius < sector.MinX || mo.X - mo.Radius > sector.MaxX || mo.Y + mo.Radius < sector.MinY || mo.Y - mo.Radius > sector.MaxY)
                continue;

            if (ThingHeightClip(mo))
                continue;

            if ((mo.Flags & DeltaFlags.Corpse) != 0 || (mo.Flags & DeltaFlags.Dropped) != 0)
            {
                if ((mo.Flags & DeltaFlags.Dropped) != 0)
                {
                    Remove(mo);
                    continue;
                }

                mo.Height = 0;
                mo.Radius = 0;
                mo.Flags &= ~DeltaFlags.Solid;
                continue;
            }

            if ((mo.Flags & DeltaFlags.Shootable) == 0)
                continue;

            noFit = true;

            if (!crush || (LevelTime & 3) != 0)
                continue;

            Damage(mo, null, null, 10);

            var blood = SpawnMobj(mo.X, mo.Y, mo.Z + mo.Height / 2, DeltaInfo.Blood);
            blood.MomX = (Random() - Random()) << 12;
            blood.MomY = (Random() - Random()) << 12;
        }

        return noFit;
    }

    private void CollectIntercepts(int x1, int y1, int x2, int y2, bool lines, bool things)
    {
        _intercepts.Clear();
        _validCount++;

        long ax = x1 >> 12;
        long ay = y1 >> 12;
        var dx = (long) (x2 >> 12) - ax;
        var dy = (long) (y2 >> 12) - ay;

        var pad = things ? MaxRadius : 0;
        var xl = Level.BlockX(Math.Min(x1, x2) - pad);
        var xh = Level.BlockX(Math.Max(x1, x2) + pad);
        var yl = Level.BlockY(Math.Min(y1, y2) - pad);
        var yh = Level.BlockY(Math.Max(y1, y2) + pad);

        xl = Math.Max(xl, 0);
        yl = Math.Max(yl, 0);
        xh = Math.Min(xh, Level.BlockWidth - 1);
        yh = Math.Min(yh, Level.BlockHeight - 1);

        for (var bx = xl; bx <= xh; bx++)
        {
            for (var by = yl; by <= yh; by++)
            {
                var block = by * Level.BlockWidth + bx;

                if (lines)
                {
                    foreach (var index in Level.BlockLines[block])
                    {
                        var line = Level.Lines[index];

                        if (line.ValidCount == _validCount)
                            continue;

                        line.ValidCount = _validCount;

                        long lx = line.V1.X >> 12;
                        long ly = line.V1.Y >> 12;
                        var ex = (long) (line.V2.X >> 12) - lx;
                        var ey = (long) (line.V2.Y >> 12) - ly;

                        var den = dx * ey - dy * ex;

                        if (den == 0)
                            continue;

                        var t = (lx - ax) * ey - (ly - ay) * ex;
                        var u = (lx - ax) * dy - (ly - ay) * dx;

                        if (den < 0)
                        {
                            den = -den;
                            t = -t;
                            u = -u;
                        }

                        if (t < 0 || t > den || u < 0 || u > den)
                            continue;

                        _intercepts.Add(new Intercept
                        {
                            Frac = (int) ((t << DeltaMath.FracBits) / den),
                            Line = line,
                        });
                    }
                }

                if (!things)
                    continue;

                foreach (var mo in Level.BlockThings[block])
                {
                    if (mo.ValidCount == _validCount || mo.Removed)
                        continue;

                    mo.ValidCount = _validCount;

                    if (RayBox(ax, ay, dx, dy, mo) is { } frac)
                    {
                        _intercepts.Add(new Intercept
                        {
                            Frac = frac,
                            Thing = mo,
                        });
                    }
                }
            }
        }

        _intercepts.Sort(CompareIntercepts);
    }

    private static int? RayBox(long ax, long ay, long dx, long dy, DeltaMobj mo)
    {
        long r = mo.Radius >> 12;
        long minX = (mo.X >> 12) - r;
        long maxX = (mo.X >> 12) + r;
        long minY = (mo.Y >> 12) - r;
        long maxY = (mo.Y >> 12) + r;

        long tMin = 0;
        long tMax = DeltaMath.FracUnit;

        if (!Slab(ax, dx, minX, maxX, ref tMin, ref tMax) || !Slab(ay, dy, minY, maxY, ref tMin, ref tMax))
            return null;

        return (int) tMin;
    }

    private static bool Slab(long origin, long dir, long min, long max, ref long tMin, ref long tMax)
    {
        if (dir == 0)
            return origin >= min && origin <= max;

        var t1 = ((min - origin) << DeltaMath.FracBits) / dir;
        var t2 = ((max - origin) << DeltaMath.FracBits) / dir;

        if (t1 > t2)
            (t1, t2) = (t2, t1);

        tMin = Math.Max(tMin, t1);
        tMax = Math.Min(tMax, t2);
        return tMin <= tMax;
    }

    private int AimLineAttack(DeltaMobj shooter, uint angle, int distance)
    {
        var x2 = shooter.X + DeltaMath.Mul(distance, DeltaMath.Cos(angle));
        var y2 = shooter.Y + DeltaMath.Mul(distance, DeltaMath.Sin(angle));
        var shootZ = shooter.Z + (shooter.Height >> 1) + 8 * DeltaMath.FracUnit;

        var topSlope = 100 * DeltaMath.FracUnit / 160;
        var bottomSlope = -100 * DeltaMath.FracUnit / 160;

        _lineTarget = null;
        CollectIntercepts(shooter.X, shooter.Y, x2, y2, true, true);

        foreach (var ic in _intercepts.ToArray())
        {
            var dist = DeltaMath.Mul(distance, ic.Frac);

            if (ic.Line is { } line)
            {
                if (line.Back == null)
                    break;

                LineOpening(line);

                if (_openBottom >= _openTop)
                    break;

                if (dist == 0)
                    continue;

                if (line.FrontSector.FloorHeight != line.BackSector!.FloorHeight)
                    bottomSlope = Math.Max(bottomSlope, DeltaMath.Div(_openBottom - shootZ, dist));

                if (line.FrontSector.CeilingHeight != line.BackSector.CeilingHeight)
                    topSlope = Math.Min(topSlope, DeltaMath.Div(_openTop - shootZ, dist));

                if (topSlope <= bottomSlope)
                    break;

                continue;
            }

            var thing = ic.Thing!;

            if (thing == shooter || (thing.Flags & DeltaFlags.Shootable) == 0 || dist == 0)
                continue;

            var thingTop = DeltaMath.Div(thing.Z + thing.Height - shootZ, dist);

            if (thingTop < bottomSlope)
                continue;

            var thingBottom = DeltaMath.Div(thing.Z - shootZ, dist);

            if (thingBottom > topSlope)
                continue;

            thingTop = Math.Min(thingTop, topSlope);
            thingBottom = Math.Max(thingBottom, bottomSlope);

            _lineTarget = thing;
            return (thingTop + thingBottom) / 2;
        }

        return 0;
    }

    private void LineAttack(DeltaMobj shooter, uint angle, int distance, int slope, int damage)
    {
        var x2 = shooter.X + DeltaMath.Mul(distance, DeltaMath.Cos(angle));
        var y2 = shooter.Y + DeltaMath.Mul(distance, DeltaMath.Sin(angle));
        var shootZ = shooter.Z + (shooter.Height >> 1) + 8 * DeltaMath.FracUnit;

        CollectIntercepts(shooter.X, shooter.Y, x2, y2, true, true);

        foreach (var ic in _intercepts.ToArray())
        {
            var dist = DeltaMath.Mul(distance, ic.Frac);

            if (ic.Line is { } line)
            {
                if (line.Special != 0)
                    ShootSpecialLine(shooter, line);

                if (line.Back != null)
                {
                    LineOpening(line);

                    var z = shootZ + DeltaMath.Mul(slope, dist);

                    if (z > _openBottom && z < _openTop)
                        continue;
                }

                var frac = ic.Frac - DeltaMath.Div(4 * DeltaMath.FracUnit, distance);
                var hitX = shooter.X + DeltaMath.Mul(x2 - shooter.X, frac);
                var hitY = shooter.Y + DeltaMath.Mul(y2 - shooter.Y, frac);
                var hitZ = shootZ + DeltaMath.Mul(slope, DeltaMath.Mul(frac, distance));

                if (line.FrontSector.CeilingPic == Assets.SkyFlat)
                {
                    if (hitZ > line.FrontSector.CeilingHeight)
                        return;

                    if (line.BackSector is { } back && back.CeilingPic == Assets.SkyFlat && hitZ > back.CeilingHeight)
                        return;
                }

                SpawnPuff(hitX, hitY, hitZ);
                return;
            }

            var thing = ic.Thing!;

            if (thing == shooter || (thing.Flags & DeltaFlags.Shootable) == 0)
                continue;

            var shotZ = shootZ + DeltaMath.Mul(slope, dist);

            if (shotZ > thing.Z + thing.Height || shotZ < thing.Z)
                continue;

            var thingFrac = ic.Frac - DeltaMath.Div(10 * DeltaMath.FracUnit, distance);
            var tx = shooter.X + DeltaMath.Mul(x2 - shooter.X, thingFrac);
            var ty = shooter.Y + DeltaMath.Mul(y2 - shooter.Y, thingFrac);

            if ((thing.Flags & DeltaFlags.NoBlood) != 0)
                SpawnPuff(tx, ty, shotZ);
            else
                SpawnBlood(tx, ty, shotZ, damage);

            if (damage > 0)
                Damage(thing, shooter, shooter, damage);

            return;
        }
    }

    public bool CheckSight(DeltaMobj from, DeltaMobj to)
    {
        if (Level.Rejected(from.Sector, to.Sector))
            return false;

        var sightZ = from.Z + from.Height - (from.Height >> 2);
        var total = DeltaMath.ApproxDistance(to.X - from.X, to.Y - from.Y);

        if (total <= 0)
            return true;

        var topSlope = DeltaMath.Div(to.Z + to.Height - sightZ, total);
        var bottomSlope = DeltaMath.Div(to.Z - sightZ, total);

        CollectIntercepts(from.X, from.Y, to.X, to.Y, true, false);

        foreach (var ic in _intercepts)
        {
            var line = ic.Line!;

            if (line.Back == null || line.BackSector == null)
                return false;

            var front = line.FrontSector;
            var back = line.BackSector;

            if (front.FloorHeight == back.FloorHeight && front.CeilingHeight == back.CeilingHeight)
                continue;

            LineOpening(line);

            if (_openBottom >= _openTop)
                return false;

            var dist = DeltaMath.Mul(total, ic.Frac);

            if (dist <= 0)
                continue;

            if (front.FloorHeight != back.FloorHeight)
                bottomSlope = Math.Max(bottomSlope, DeltaMath.Div(_openBottom - sightZ, dist));

            if (front.CeilingHeight != back.CeilingHeight)
                topSlope = Math.Min(topSlope, DeltaMath.Div(_openTop - sightZ, dist));

            if (topSlope <= bottomSlope)
                return false;
        }

        return true;
    }

    private void UseLines(DeltaPlayer player)
    {
        var mo = player.Mo;
        var x2 = mo.X + DeltaMath.Mul(UseRange, DeltaMath.Cos(mo.Angle));
        var y2 = mo.Y + DeltaMath.Mul(UseRange, DeltaMath.Sin(mo.Angle));

        CollectIntercepts(mo.X, mo.Y, x2, y2, true, false);

        foreach (var ic in _intercepts.ToArray())
        {
            var line = ic.Line!;

            if (line.Special == 0)
            {
                LineOpening(line);

                if (_openRange <= 0)
                {
                    StartSound(mo, "noway");
                    return;
                }

                continue;
            }

            var side = DeltaLevel.PointOnLineSide(mo.X, mo.Y, line);
            UseSpecialLine(mo, line, side);
            return;
        }
    }

    private void RadiusAttack(DeltaMobj spot, DeltaMobj? source, int damage)
    {
        var dist = (damage + (MaxRadius >> DeltaMath.FracBits)) << DeltaMath.FracBits;
        var xl = Level.BlockX(spot.X - dist);
        var xh = Level.BlockX(spot.X + dist);
        var yl = Level.BlockY(spot.Y - dist);
        var yh = Level.BlockY(spot.Y + dist);

        var targets = new List<DeltaMobj>();

        for (var bx = xl; bx <= xh; bx++)
        {
            for (var by = yl; by <= yh; by++)
            {
                if (!Level.ValidBlock(bx, by))
                    continue;

                foreach (var mo in Level.BlockThings[by * Level.BlockWidth + bx])
                {
                    if ((mo.Flags & DeltaFlags.Shootable) != 0)
                        targets.Add(mo);
                }
            }
        }

        foreach (var mo in targets)
        {
            if (mo.Removed)
                continue;

            var dx = Math.Abs(mo.X - spot.X);
            var dy = Math.Abs(mo.Y - spot.Y);
            var d = Math.Max(dx, dy);
            d = (d - mo.Radius) >> DeltaMath.FracBits;

            if (d < 0)
                d = 0;

            if (d >= damage)
                continue;

            if (CheckSight(mo, spot))
                Damage(mo, spot, source, damage - d);
        }
    }

    private void SpawnPuff(int x, int y, int z)
    {
        z += (Random() - Random()) << 10;

        var puff = SpawnMobj(x, y, z, DeltaInfo.Puff);
        puff.MomZ = DeltaMath.FracUnit;
        puff.Tics -= Random() & 3;

        if (puff.Tics < 1)
            puff.Tics = 1;
    }

    private void SpawnBlood(int x, int y, int z, int damage)
    {
        z += (Random() - Random()) << 10;

        var blood = SpawnMobj(x, y, z, DeltaInfo.Blood);
        blood.MomZ = DeltaMath.FracUnit * 2;
        blood.Tics -= Random() & 3;

        if (blood.Tics < 1)
            blood.Tics = 1;

        if (damage <= 12 && damage >= 9)
            SetState(blood, blood.State + 1);
        else if (damage < 9)
            SetState(blood, blood.State + 2);
    }
}
