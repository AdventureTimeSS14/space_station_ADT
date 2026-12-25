namespace Content.Client.ADT.Arena.Delta.Engine;

public sealed partial class DeltaGame
{
    private const int NoDir = 8;
    private const int SkullSpeed = 20 * DeltaMath.FracUnit;

    private static readonly int[] XSpeed = { DeltaMath.FracUnit, 47000, 0, -47000, -DeltaMath.FracUnit, -47000, 0, 47000 };
    private static readonly int[] YSpeed = { 0, 47000, DeltaMath.FracUnit, 47000, 0, -47000, -DeltaMath.FracUnit, -47000 };
    private static readonly int[] Opposite = { 4, 5, 6, 7, 0, 1, 2, 3, NoDir };
    private static readonly int[] Diagonals = { 3, 1, 5, 7 };

    private readonly int[] _chaseDirs = new int[3];

    private void MobjAction(DeltaMobj mo, DeltaAction action)
    {
        switch (action)
        {
            case DeltaAction.Look:
                Look(mo);
                break;
            case DeltaAction.Chase:
                Chase(mo);
                break;
            case DeltaAction.FaceTarget:
                FaceTarget(mo);
                break;
            case DeltaAction.PosAttack:
                PosAttack(mo, 1);
                break;
            case DeltaAction.SPosAttack:
                PosAttack(mo, 3);
                break;
            case DeltaAction.CPosAttack:
                PosAttack(mo, 1);
                break;
            case DeltaAction.CPosRefire:
                FaceTarget(mo);

                if (Random() < 40)
                    break;

                if (mo.Target is not { } target || target.Health <= 0 || !CheckSight(mo, target))
                    SetState(mo, mo.Def.SeeState);

                break;
            case DeltaAction.TroopAttack:
                MeleeOrMissile(mo, "claw", 8, 3, DeltaInfo.ImpBall);
                break;
            case DeltaAction.SargAttack:
                if (mo.Target == null)
                    break;

                FaceTarget(mo);

                if (CheckMeleeRange(mo))
                    Damage(mo.Target, mo, mo, (Random() % 10 + 1) * 4);

                break;
            case DeltaAction.HeadAttack:
                MeleeOrMissile(mo, null, 6, 10, DeltaInfo.CacoBall);
                break;
            case DeltaAction.BruisAttack:
                MeleeOrMissile(mo, "claw", 8, 10, DeltaInfo.BaronBall);
                break;
            case DeltaAction.SkullAttack:
                SkullAttack(mo);
                break;
            case DeltaAction.Pain:
                StartSound(mo, mo.Def.PainSound);
                break;
            case DeltaAction.Scream:
                Scream(mo);
                break;
            case DeltaAction.XScream:
                StartSound(mo, "slop");
                break;
            case DeltaAction.Fall:
                mo.Flags &= ~DeltaFlags.Solid;
                break;
            case DeltaAction.Explode:
                RadiusAttack(mo, mo.Target, mo.Def == DeltaInfo.BfgBall ? 160 : 128);
                break;
            case DeltaAction.PlayerScream:
                StartSound(mo, mo.Health < -50 ? "pdiehi" : "pldeth");
                break;
        }
    }

    private void Scream(DeltaMobj mo)
    {
        var sound = mo.Def.DeathSound;

        if (sound == "podth1" || sound == "podth2")
            sound = "podth" + (1 + Random() % 3);
        else if (sound == "bgdth1")
            sound = "bgdth" + (1 + Random() % 2);

        StartSound(mo, sound);
    }

    private void MeleeOrMissile(DeltaMobj mo, string? meleeSound, int dice, int scale, DeltaThingDef missile)
    {
        if (mo.Target is not { } target)
            return;

        FaceTarget(mo);

        if (CheckMeleeRange(mo))
        {
            StartSound(mo, meleeSound);
            Damage(target, mo, mo, (Random() % dice + 1) * scale);
            return;
        }

        SpawnMissile(mo, target, missile);
    }

    private void PosAttack(DeltaMobj mo, int pellets)
    {
        if (mo.Target == null)
            return;

        FaceTarget(mo);
        StartSound(mo, mo.Def.AttackSound);

        var angle = mo.Angle;
        var slope = AimLineAttack(mo, angle, MissileRange);

        for (var i = 0; i < pellets; i++)
        {
            var spread = angle + (uint) ((Random() - Random()) << 20);
            var damage = (Random() % 5 + 1) * 3;
            LineAttack(mo, spread, MissileRange, slope, damage);
        }
    }

    private void SkullAttack(DeltaMobj mo)
    {
        if (mo.Target is not { } target)
            return;

        mo.Flags |= DeltaFlags.SkullFly;
        StartSound(mo, mo.Def.AttackSound);
        FaceTarget(mo);

        mo.MomX = DeltaMath.Mul(SkullSpeed, DeltaMath.Cos(mo.Angle));
        mo.MomY = DeltaMath.Mul(SkullSpeed, DeltaMath.Sin(mo.Angle));

        var dist = DeltaMath.ApproxDistance(target.X - mo.X, target.Y - mo.Y) / SkullSpeed;

        if (dist < 1)
            dist = 1;

        mo.MomZ = (target.Z + (target.Height >> 1) - mo.Z) / dist;
    }

    private void SpawnMissile(DeltaMobj source, DeltaMobj dest, DeltaThingDef def)
    {
        var mo = SpawnMobj(source.X, source.Y, source.Z + 32 * DeltaMath.FracUnit, def);
        StartSound(mo, def.SeeSound);
        mo.Target = source;

        var angle = DeltaMath.PointToAngle(dest.X - source.X, dest.Y - source.Y);

        if ((dest.Flags & DeltaFlags.Shadow) != 0)
            angle += (uint) ((Random() - Random()) << 20);

        mo.Angle = angle;
        mo.MomX = DeltaMath.Mul(def.Speed, DeltaMath.Cos(angle));
        mo.MomY = DeltaMath.Mul(def.Speed, DeltaMath.Sin(angle));

        var dist = DeltaMath.ApproxDistance(dest.X - source.X, dest.Y - source.Y) / def.Speed;

        if (dist < 1)
            dist = 1;

        mo.MomZ = (dest.Z - source.Z) / dist;
        CheckMissileSpawn(mo);
    }

    private void FaceTarget(DeltaMobj mo)
    {
        if (mo.Target is not { } target)
            return;

        mo.Flags &= ~DeltaFlags.Ambush;
        mo.Angle = DeltaMath.PointToAngle(target.X - mo.X, target.Y - mo.Y);

        if ((target.Flags & DeltaFlags.Shadow) != 0)
            mo.Angle += (uint) ((Random() - Random()) << 21);
    }

    private bool LookForPlayer(DeltaMobj actor, bool allAround)
    {
        var player = Player.Mo;

        if (player.Removed || player.Health <= 0 || Player.Dead)
            return false;

        if (!CheckSight(actor, player))
            return false;

        if (!allAround)
        {
            var angle = DeltaMath.PointToAngle(player.X - actor.X, player.Y - actor.Y) - actor.Angle;

            if (angle > DeltaMath.Ang90 && angle < DeltaMath.Ang270)
            {
                var dist = DeltaMath.ApproxDistance(player.X - actor.X, player.Y - actor.Y);

                if (dist > MeleeRange)
                    return false;
            }
        }

        actor.Target = player;
        return true;
    }

    private void Look(DeltaMobj actor)
    {
        actor.Threshold = 0;

        var seen = false;

        if (actor.Sector.SoundTarget is { } heard && (heard.Flags & DeltaFlags.Shootable) != 0 && !heard.Removed)
        {
            actor.Target = heard;
            seen = (actor.Flags & DeltaFlags.Ambush) == 0 || CheckSight(actor, heard);
        }

        if (!seen && !LookForPlayer(actor, false))
            return;

        StartSound(actor, actor.Def.SeeSound);
        SetState(actor, actor.Def.SeeState);
    }

    private void Chase(DeltaMobj actor)
    {
        if (actor.ReactionTime > 0)
            actor.ReactionTime--;

        if (actor.Threshold > 0)
        {
            if (actor.Target == null || actor.Target.Health <= 0 || actor.Target.Removed)
                actor.Threshold = 0;
            else
                actor.Threshold--;
        }

        if (actor.MoveDir < 8)
        {
            actor.Angle &= 7u << 29;
            var delta = (int) (actor.Angle - ((uint) actor.MoveDir << 29));

            if (delta > 0)
                actor.Angle -= DeltaMath.Ang45;
            else if (delta < 0)
                actor.Angle += DeltaMath.Ang45;
        }

        if (actor.Target is not { } target || target.Removed || (target.Flags & DeltaFlags.Shootable) == 0)
        {
            if (LookForPlayer(actor, true))
                return;

            SetState(actor, actor.Def.SpawnState);
            return;
        }

        if ((actor.Flags & DeltaFlags.JustAttacked) != 0)
        {
            actor.Flags &= ~DeltaFlags.JustAttacked;

            if (Skill != 4)
                NewChaseDir(actor);

            return;
        }

        if (actor.Def.MeleeState >= 0 && CheckMeleeRange(actor))
        {
            StartSound(actor, actor.Def.AttackSound);
            SetState(actor, actor.Def.MeleeState);
            return;
        }

        if (actor.Def.MissileState >= 0 && (Skill >= 4 || actor.MoveCount == 0) && CheckMissileRange(actor))
        {
            SetState(actor, actor.Def.MissileState);
            actor.Flags |= DeltaFlags.JustAttacked;
            return;
        }

        if (--actor.MoveCount < 0 || !Move(actor))
            NewChaseDir(actor);

        if (actor.Def.ActiveSound != null && Random() < 3)
            StartSound(actor, actor.Def.ActiveSound);
    }

    private bool CheckMeleeRange(DeltaMobj actor)
    {
        if (actor.Target is not { } target)
            return false;

        var dist = DeltaMath.ApproxDistance(target.X - actor.X, target.Y - actor.Y);

        if (dist >= MeleeRange - 20 * DeltaMath.FracUnit + target.Radius)
            return false;

        return CheckSight(actor, target);
    }

    private bool CheckMissileRange(DeltaMobj actor)
    {
        if (actor.Target is not { } target || !CheckSight(actor, target))
            return false;

        if ((actor.Flags & DeltaFlags.JustHit) != 0)
        {
            actor.Flags &= ~DeltaFlags.JustHit;
            return true;
        }

        if (actor.ReactionTime > 0)
            return false;

        var dist = DeltaMath.ApproxDistance(actor.X - target.X, actor.Y - target.Y) - 64 * DeltaMath.FracUnit;

        if (actor.Def.MeleeState < 0)
            dist -= 128 * DeltaMath.FracUnit;

        dist >>= DeltaMath.FracBits;

        if (actor.Def == DeltaInfo.LostSoul)
            dist >>= 1;

        if (dist > 200)
            dist = 200;

        return Random() >= dist;
    }

    private bool Move(DeltaMobj actor)
    {
        if (actor.MoveDir == NoDir)
            return false;

        var tryX = actor.X + actor.Def.Speed * XSpeed[actor.MoveDir];
        var tryY = actor.Y + actor.Def.Speed * YSpeed[actor.MoveDir];

        if (!TryMove(actor, tryX, tryY))
        {
            if (actor.Removed)
                return false;

            if ((actor.Flags & DeltaFlags.Float) != 0 && _floatOk)
            {
                actor.Z += actor.Z < _tmFloorZ ? FloatSpeed : -FloatSpeed;
                return true;
            }

            if (_specHit.Count == 0)
                return false;

            actor.MoveDir = NoDir;

            var good = false;

            foreach (var line in _specHit.ToArray())
            {
                if (UseSpecialLine(actor, line, 0))
                    good = true;
            }

            return good;
        }

        if ((actor.Flags & DeltaFlags.Float) == 0)
            actor.Z = actor.FloorZ;

        return true;
    }

    private bool TryWalk(DeltaMobj actor)
    {
        if (!Move(actor))
            return false;

        actor.MoveCount = Random() & 15;
        return true;
    }

    private void NewChaseDir(DeltaMobj actor)
    {
        if (actor.Target is not { } target)
            return;

        var oldDir = actor.MoveDir;
        var turnAround = Opposite[oldDir];

        var dx = target.X - actor.X;
        var dy = target.Y - actor.Y;

        _chaseDirs[1] = dx > 10 * DeltaMath.FracUnit ? 0 : dx < -10 * DeltaMath.FracUnit ? 4 : NoDir;
        _chaseDirs[2] = dy < -10 * DeltaMath.FracUnit ? 6 : dy > 10 * DeltaMath.FracUnit ? 2 : NoDir;

        if (_chaseDirs[1] != NoDir && _chaseDirs[2] != NoDir)
        {
            actor.MoveDir = Diagonals[((dy < 0 ? 1 : 0) << 1) + (dx > 0 ? 1 : 0)];

            if (actor.MoveDir != turnAround && TryWalk(actor))
                return;
        }

        if (Random() > 200 || Math.Abs(dy) > Math.Abs(dx))
            (_chaseDirs[1], _chaseDirs[2]) = (_chaseDirs[2], _chaseDirs[1]);

        if (_chaseDirs[1] == turnAround)
            _chaseDirs[1] = NoDir;

        if (_chaseDirs[2] == turnAround)
            _chaseDirs[2] = NoDir;

        if (_chaseDirs[1] != NoDir)
        {
            actor.MoveDir = _chaseDirs[1];

            if (TryWalk(actor))
                return;
        }

        if (_chaseDirs[2] != NoDir)
        {
            actor.MoveDir = _chaseDirs[2];

            if (TryWalk(actor))
                return;
        }

        if (oldDir != NoDir)
        {
            actor.MoveDir = oldDir;

            if (TryWalk(actor))
                return;
        }

        if ((Random() & 1) != 0)
        {
            for (var dir = 0; dir <= 7; dir++)
            {
                if (dir == turnAround)
                    continue;

                actor.MoveDir = dir;

                if (TryWalk(actor))
                    return;
            }
        }
        else
        {
            for (var dir = 7; dir >= 0; dir--)
            {
                if (dir == turnAround)
                    continue;

                actor.MoveDir = dir;

                if (TryWalk(actor))
                    return;
            }
        }

        if (turnAround != NoDir)
        {
            actor.MoveDir = turnAround;

            if (TryWalk(actor))
                return;
        }

        actor.MoveDir = NoDir;
    }
}
