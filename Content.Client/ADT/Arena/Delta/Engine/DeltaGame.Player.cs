namespace Content.Client.ADT.Arena.Delta.Engine;

public sealed partial class DeltaGame
{
    public const int WeaponTop = 32 * DeltaMath.FracUnit;
    public const int WeaponBottom = 128 * DeltaMath.FracUnit;
    private const int RaiseSpeed = 6 * DeltaMath.FracUnit;
    private const int MaxBob = 16 * DeltaMath.FracUnit;

    private int _bulletSlope;

    private static readonly DeltaWeapon[][] Slots =
    {
        new[] { DeltaWeapon.Chainsaw, DeltaWeapon.Fist },
        new[] { DeltaWeapon.Pistol },
        new[] { DeltaWeapon.SuperShotgun, DeltaWeapon.Shotgun },
        new[] { DeltaWeapon.Chaingun },
        new[] { DeltaWeapon.Missile },
        new[] { DeltaWeapon.Plasma },
        new[] { DeltaWeapon.Bfg },
    };

    private void PlayerThink(DeltaCommand cmd)
    {
        var p = Player;
        var mo = p.Mo;

        cmd.Forward = (sbyte) Math.Clamp((int) cmd.Forward, -50, 50);
        cmd.Side = (sbyte) Math.Clamp((int) cmd.Side, -40, 40);

        if (mo.ReactionTime > 0)
        {
            mo.ReactionTime--;
            cmd.Forward = 0;
            cmd.Side = 0;
        }

        if (p.Dead)
        {
            DeathThink(p, cmd);
            return;
        }

        mo.Angle += (uint) (cmd.Turn << 16);

        var onGround = mo.Z <= mo.FloorZ;

        if (cmd.Forward != 0 && onGround)
            Thrust(mo, mo.Angle, cmd.Forward * 2048);

        if (cmd.Side != 0 && onGround)
            Thrust(mo, mo.Angle - DeltaMath.Ang90, cmd.Side * 2048);

        CalcHeight(p);

        if (mo.Sector.Special != 0)
            PlayerInSpecialSector(p);

        if ((cmd.Buttons & DeltaCommand.Change) != 0)
            ChangeWeapon(p, cmd.WeaponSlot);

        if ((cmd.Buttons & DeltaCommand.Use) != 0)
        {
            if (!p.UseDown)
            {
                p.UseDown = true;
                UseLines(p);
            }
        }
        else
        {
            p.UseDown = false;
        }

        MovePsprites(p, cmd);

        if (p.Strength > 0)
            p.Strength++;

        if (p.Invulnerability > 0)
            p.Invulnerability--;

        if (p.Invisibility > 0 && --p.Invisibility == 0)
            mo.Flags &= ~DeltaFlags.Shadow;

        if (p.IronFeet > 0)
            p.IronFeet--;

        if (p.LightAmp > 0)
            p.LightAmp--;

        if (p.DamageCount > 0)
            p.DamageCount--;

        if (p.BonusCount > 0)
            p.BonusCount--;

        if (p.MessageTics > 0)
            p.MessageTics--;
    }

    private void ChangeWeapon(DeltaPlayer p, int slot)
    {
        if (slot < 1 || slot > Slots.Length)
            return;

        var options = Slots[slot - 1];
        DeltaWeapon? chosen = null;

        for (var i = 0; i < options.Length; i++)
        {
            var weapon = options[i];

            if (!p.Weapons[(int) weapon])
                continue;

            if (weapon == p.ReadyWeapon && options.Length > 1)
                continue;

            if (weapon == DeltaWeapon.Fist && p.Weapons[(int) DeltaWeapon.Chainsaw] && p.ReadyWeapon != DeltaWeapon.Chainsaw && p.Strength == 0)
                continue;

            chosen = weapon;
            break;
        }

        if (chosen == null && options.Length > 1)
        {
            foreach (var weapon in options)
            {
                if (p.Weapons[(int) weapon])
                {
                    chosen = weapon;
                    break;
                }
            }
        }

        if (chosen is { } next && next != p.ReadyWeapon)
            p.PendingWeapon = next;
    }

    private static void Thrust(DeltaMobj mo, uint angle, int move)
    {
        mo.MomX += DeltaMath.Mul(move, DeltaMath.Cos(angle));
        mo.MomY += DeltaMath.Mul(move, DeltaMath.Sin(angle));
    }

    private void CalcHeight(DeltaPlayer p)
    {
        var mo = p.Mo;

        p.Bob = DeltaMath.Mul(mo.MomX, mo.MomX) + DeltaMath.Mul(mo.MomY, mo.MomY);
        p.Bob >>= 2;

        if (p.Bob > MaxBob || p.Bob < 0)
            p.Bob = MaxBob;

        var angle = (DeltaMath.FineAngles / 20 * LevelTime) & DeltaMath.FineMask;
        var bob = DeltaMath.Mul(p.Bob / 2, DeltaMath.FineSin(angle));

        p.ViewHeightCurrent += p.DeltaViewHeight;

        if (p.ViewHeightCurrent > DeltaPlayer.ViewHeight)
        {
            p.ViewHeightCurrent = DeltaPlayer.ViewHeight;
            p.DeltaViewHeight = 0;
        }

        if (p.ViewHeightCurrent < DeltaPlayer.ViewHeight / 2)
        {
            p.ViewHeightCurrent = DeltaPlayer.ViewHeight / 2;

            if (p.DeltaViewHeight <= 0)
                p.DeltaViewHeight = 1;
        }

        if (p.DeltaViewHeight != 0)
        {
            p.DeltaViewHeight += DeltaMath.FracUnit / 4;

            if (p.DeltaViewHeight == 0)
                p.DeltaViewHeight = 1;
        }

        p.ViewZ = mo.Z + p.ViewHeightCurrent + bob;

        if (p.ViewZ > mo.CeilingZ - 4 * DeltaMath.FracUnit)
            p.ViewZ = mo.CeilingZ - 4 * DeltaMath.FracUnit;
    }

    private void DeathThink(DeltaPlayer p, DeltaCommand cmd)
    {
        var mo = p.Mo;

        MovePsprites(p, cmd);

        if (p.ViewHeightCurrent > 6 * DeltaMath.FracUnit)
            p.ViewHeightCurrent -= DeltaMath.FracUnit;

        if (p.ViewHeightCurrent < 6 * DeltaMath.FracUnit)
            p.ViewHeightCurrent = 6 * DeltaMath.FracUnit;

        p.DeltaViewHeight = 0;
        p.ViewZ = mo.Z + p.ViewHeightCurrent;

        if (p.Attacker is { Removed: false } attacker && attacker != mo)
        {
            var angle = DeltaMath.PointToAngle(attacker.X - mo.X, attacker.Y - mo.Y);
            var delta = angle - mo.Angle;
            const uint step = DeltaMath.Ang45 / 9;

            if (delta < step || delta > uint.MaxValue - step)
            {
                mo.Angle = angle;

                if (p.DamageCount > 0)
                    p.DamageCount--;
            }
            else if (delta < DeltaMath.Ang180)
            {
                mo.Angle += step;
            }
            else
            {
                mo.Angle -= step;
            }
        }
        else if (p.DamageCount > 0)
        {
            p.DamageCount--;
        }

        p.DeadTics++;

        if ((cmd.Buttons & DeltaCommand.Use) != 0 && p.DeadTics > TicRate)
            _restartPending = true;
    }

    private void SetPsprite(DeltaPlayer p, DeltaPsprite psp, int state)
    {
        for (var guard = 0; guard < 64; guard++)
        {
            if (state < 0)
            {
                psp.State = -1;
                return;
            }

            var st = DeltaInfo.States[state];
            psp.State = state;
            psp.Tics = st.Tics;

            if (st.Action != DeltaAction.None)
            {
                WeaponAction(p, psp, st.Action);

                if (psp.State != state)
                    return;
            }

            if (psp.Tics != 0)
                return;

            state = st.Next;
        }
    }

    private void MovePsprites(DeltaPlayer p, DeltaCommand cmd)
    {
        foreach (var psp in new[] { p.Weapon, p.Flash })
        {
            if (psp.State < 0 || psp.Tics == -1)
                continue;

            psp.Tics--;

            if (psp.Tics <= 0)
                SetPsprite(p, psp, DeltaInfo.States[psp.State].Next);
        }

        p.Flash.Sx = p.Weapon.Sx;
        p.Flash.Sy = p.Weapon.Sy;
    }

    private void BringUpWeapon(DeltaPlayer p)
    {
        if (p.PendingWeapon is { } pending)
            p.ReadyWeapon = pending;

        p.PendingWeapon = null;

        if (p.ReadyWeapon == DeltaWeapon.Chainsaw)
            StartSound(p.Mo, "sawup");

        p.Weapon.Sy = WeaponBottom;
        SetPsprite(p, p.Weapon, DeltaInfo.Weapons[(int) p.ReadyWeapon].Up);
    }

    private bool CheckAmmo(DeltaPlayer p)
    {
        var def = DeltaInfo.Weapons[(int) p.ReadyWeapon];

        if (def.Ammo == DeltaAmmo.None || p.Ammo[(int) def.Ammo] >= def.Cost)
            return true;

        DeltaWeapon next;

        if (p.Weapons[(int) DeltaWeapon.Plasma] && p.Ammo[(int) DeltaAmmo.Cell] > 0)
            next = DeltaWeapon.Plasma;
        else if (p.Weapons[(int) DeltaWeapon.SuperShotgun] && p.Ammo[(int) DeltaAmmo.Shell] > 2)
            next = DeltaWeapon.SuperShotgun;
        else if (p.Weapons[(int) DeltaWeapon.Chaingun] && p.Ammo[(int) DeltaAmmo.Clip] > 0)
            next = DeltaWeapon.Chaingun;
        else if (p.Weapons[(int) DeltaWeapon.Shotgun] && p.Ammo[(int) DeltaAmmo.Shell] > 0)
            next = DeltaWeapon.Shotgun;
        else if (p.Ammo[(int) DeltaAmmo.Clip] > 0)
            next = DeltaWeapon.Pistol;
        else if (p.Weapons[(int) DeltaWeapon.Chainsaw])
            next = DeltaWeapon.Chainsaw;
        else if (p.Weapons[(int) DeltaWeapon.Missile] && p.Ammo[(int) DeltaAmmo.Missile] > 0)
            next = DeltaWeapon.Missile;
        else if (p.Weapons[(int) DeltaWeapon.Bfg] && p.Ammo[(int) DeltaAmmo.Cell] >= 40)
            next = DeltaWeapon.Bfg;
        else
            next = DeltaWeapon.Fist;

        p.PendingWeapon = next;
        SetPsprite(p, p.Weapon, DeltaInfo.Weapons[(int) p.ReadyWeapon].Down);
        return false;
    }

    private void FireWeapon(DeltaPlayer p)
    {
        if (!CheckAmmo(p))
            return;

        SetPsprite(p, p.Weapon, DeltaInfo.Weapons[(int) p.ReadyWeapon].Attack);
        NoiseAlert(p.Mo, p.Mo);
    }

    private void UseAmmo(DeltaPlayer p, int amount)
    {
        var ammo = DeltaInfo.Weapons[(int) p.ReadyWeapon].Ammo;

        if (ammo != DeltaAmmo.None)
            p.Ammo[(int) ammo] = Math.Max(0, p.Ammo[(int) ammo] - amount);
    }

    private void StartFlash(DeltaPlayer p)
    {
        SetPsprite(p, p.Flash, DeltaInfo.Weapons[(int) p.ReadyWeapon].Flash);
    }

    private void BulletSlope(DeltaMobj mo)
    {
        var angle = mo.Angle;
        _bulletSlope = AimLineAttack(mo, angle, 1024 * DeltaMath.FracUnit);

        if (_lineTarget != null)
            return;

        _bulletSlope = AimLineAttack(mo, angle + (1u << 26), 1024 * DeltaMath.FracUnit);

        if (_lineTarget != null)
            return;

        _bulletSlope = AimLineAttack(mo, angle - (1u << 26), 1024 * DeltaMath.FracUnit);
    }

    private void GunShot(DeltaMobj mo, bool accurate)
    {
        var damage = 5 * (Random() % 3 + 1);
        var angle = mo.Angle;

        if (!accurate)
            angle += (uint) ((Random() - Random()) << 18);

        LineAttack(mo, angle, MissileRange, _bulletSlope, damage);
    }

    private void WeaponAction(DeltaPlayer p, DeltaPsprite psp, DeltaAction action)
    {
        var mo = p.Mo;

        switch (action)
        {
            case DeltaAction.WeaponReady:
            {
                if (p.ReadyWeapon == DeltaWeapon.Chainsaw && psp.State == DeltaInfo.Weapons[(int) DeltaWeapon.Chainsaw].Ready)
                    StartSound(mo, "sawidl");

                if (p.PendingWeapon != null || p.Health <= 0)
                {
                    SetPsprite(p, p.Weapon, DeltaInfo.Weapons[(int) p.ReadyWeapon].Down);
                    return;
                }

                if ((_cmd.Buttons & DeltaCommand.Attack) != 0)
                {
                    if (!p.AttackDown || (p.ReadyWeapon != DeltaWeapon.Missile && p.ReadyWeapon != DeltaWeapon.Bfg))
                    {
                        p.AttackDown = true;
                        FireWeapon(p);
                        return;
                    }
                }
                else
                {
                    p.AttackDown = false;
                }

                var angle = (128 * LevelTime) & DeltaMath.FineMask;
                psp.Sx = DeltaMath.FracUnit + DeltaMath.Mul(p.Bob, DeltaMath.FineCos(angle));
                angle &= DeltaMath.FineAngles / 2 - 1;
                psp.Sy = WeaponTop + DeltaMath.Mul(p.Bob, DeltaMath.FineSin(angle));
                break;
            }
            case DeltaAction.Lower:
            {
                psp.Sy += RaiseSpeed;

                if (psp.Sy < WeaponBottom)
                    return;

                if (p.Dead)
                {
                    psp.Sy = WeaponBottom;
                    return;
                }

                if (p.Health <= 0)
                {
                    SetPsprite(p, p.Weapon, -1);
                    return;
                }

                BringUpWeapon(p);
                break;
            }
            case DeltaAction.Raise:
            {
                psp.Sy -= RaiseSpeed;

                if (psp.Sy > WeaponTop)
                    return;

                psp.Sy = WeaponTop;
                SetPsprite(p, p.Weapon, DeltaInfo.Weapons[(int) p.ReadyWeapon].Ready);
                break;
            }
            case DeltaAction.ReFire:
            {
                if ((_cmd.Buttons & DeltaCommand.Attack) != 0 && p.PendingWeapon == null && p.Health > 0)
                {
                    p.Refire++;
                    FireWeapon(p);
                }
                else
                {
                    p.Refire = 0;
                    CheckAmmo(p);
                }

                break;
            }
            case DeltaAction.GunFlash:
                StartFlash(p);
                break;
            case DeltaAction.Punch:
            {
                var damage = (Random() % 10 + 1) << 1;

                if (p.Strength > 0)
                    damage *= 10;

                var angle = mo.Angle + (uint) ((Random() - Random()) << 18);
                var slope = AimLineAttack(mo, angle, MeleeRange);
                LineAttack(mo, angle, MeleeRange, slope, damage);

                if (_lineTarget is { } target)
                {
                    StartSound(mo, "punch");
                    mo.Angle = DeltaMath.PointToAngle(target.X - mo.X, target.Y - mo.Y);
                }

                break;
            }
            case DeltaAction.Saw:
            {
                var damage = 2 * (Random() % 10 + 1);
                var angle = mo.Angle + (uint) ((Random() - Random()) << 18);
                var slope = AimLineAttack(mo, angle, MeleeRange + 1);
                LineAttack(mo, angle, MeleeRange + 1, slope, damage);

                if (_lineTarget is not { } target)
                {
                    StartSound(mo, "sawful");
                    return;
                }

                StartSound(mo, "sawhit");
                mo.Angle = DeltaMath.PointToAngle(target.X - mo.X, target.Y - mo.Y);
                break;
            }
            case DeltaAction.FirePistol:
                StartSound(mo, "pistol");
                UseAmmo(p, 1);
                StartFlash(p);
                BulletSlope(mo);
                GunShot(mo, p.Refire == 0);
                break;
            case DeltaAction.FireShotgun:
                StartSound(mo, "shotgn");
                UseAmmo(p, 1);
                StartFlash(p);
                BulletSlope(mo);

                for (var i = 0; i < 7; i++)
                {
                    GunShot(mo, false);
                }

                break;
            case DeltaAction.FireShotgun2:
                StartSound(mo, "dshtgn");
                UseAmmo(p, 2);
                StartFlash(p);
                BulletSlope(mo);

                for (var i = 0; i < 20; i++)
                {
                    var damage = 5 * (Random() % 3 + 1);
                    var angle = mo.Angle + (uint) ((Random() - Random()) << 19);
                    LineAttack(mo, angle, MissileRange, _bulletSlope + ((Random() - Random()) << 5), damage);
                }

                break;
            case DeltaAction.CheckReload:
                CheckAmmo(p);
                break;
            case DeltaAction.OpenShotgun2:
                StartSound(mo, "dbopn");
                break;
            case DeltaAction.LoadShotgun2:
                StartSound(mo, "dbload");
                break;
            case DeltaAction.CloseShotgun2:
                StartSound(mo, "dbcls");
                break;
            case DeltaAction.FireCGun:
            {
                var ammo = DeltaInfo.Weapons[(int) p.ReadyWeapon].Ammo;

                if (p.Ammo[(int) ammo] <= 0)
                    return;

                StartSound(mo, "pistol");
                UseAmmo(p, 1);
                StartFlash(p);
                BulletSlope(mo);
                GunShot(mo, p.Refire == 0);
                break;
            }
            case DeltaAction.FireMissile:
                UseAmmo(p, 1);
                SpawnPlayerMissile(mo, DeltaInfo.Rocket);
                break;
            case DeltaAction.FirePlasma:
                UseAmmo(p, 1);
                StartFlash(p);
                SpawnPlayerMissile(mo, DeltaInfo.PlasmaBall);
                StartSound(mo, "plasma");
                break;
            case DeltaAction.BfgSound:
                StartSound(mo, "bfg");
                break;
            case DeltaAction.FireBfg:
                UseAmmo(p, 40);
                SpawnPlayerMissile(mo, DeltaInfo.BfgBall);
                break;
            case DeltaAction.Light0:
                p.ExtraLight = 0;
                break;
            case DeltaAction.Light1:
                p.ExtraLight = 1;
                break;
            case DeltaAction.Light2:
                p.ExtraLight = 2;
                break;
        }
    }

    private void SpawnPlayerMissile(DeltaMobj source, DeltaThingDef def)
    {
        var angle = source.Angle;
        var slope = AimLineAttack(source, angle, 1024 * DeltaMath.FracUnit);

        if (_lineTarget == null)
        {
            angle += 1u << 26;
            slope = AimLineAttack(source, angle, 1024 * DeltaMath.FracUnit);

            if (_lineTarget == null)
            {
                angle -= 2u << 26;
                slope = AimLineAttack(source, angle, 1024 * DeltaMath.FracUnit);
            }

            if (_lineTarget == null)
            {
                angle = source.Angle;
                slope = 0;
            }
        }

        var mo = SpawnMobj(source.X, source.Y, source.Z + 32 * DeltaMath.FracUnit, def);
        StartSound(mo, def.SeeSound);
        mo.Target = source;
        mo.Angle = angle;
        mo.MomX = DeltaMath.Mul(def.Speed, DeltaMath.Cos(angle));
        mo.MomY = DeltaMath.Mul(def.Speed, DeltaMath.Sin(angle));
        mo.MomZ = DeltaMath.Mul(def.Speed, slope);
        CheckMissileSpawn(mo);
    }

    private void CheckMissileSpawn(DeltaMobj mo)
    {
        mo.Tics -= Random() & 3;

        if (mo.Tics < 1)
            mo.Tics = 1;

        mo.X += mo.MomX >> 1;
        mo.Y += mo.MomY >> 1;
        mo.Z += mo.MomZ >> 1;

        if (!TryMove(mo, mo.X, mo.Y))
            ExplodeMissile(mo);
    }

    private void NoiseAlert(DeltaMobj target, DeltaMobj emitter)
    {
        _validCount++;
        RecursiveSound(emitter.Sector, 0, target, 0);
    }

    private void RecursiveSound(DeltaSector sector, int soundBlocks, DeltaMobj target, int depth)
    {
        if (depth > 512)
            return;

        if (sector.ValidCount == _validCount && sector.SoundTraversed <= soundBlocks + 1)
            return;

        sector.ValidCount = _validCount;
        sector.SoundTraversed = soundBlocks + 1;
        sector.SoundTarget = target;

        foreach (var line in sector.Lines)
        {
            if ((line.Flags & DeltaLine.TwoSided) == 0 || line.BackSector == null)
                continue;

            LineOpening(line);

            if (_openRange <= 0)
                continue;

            var other = line.FrontSector == sector ? line.BackSector : line.FrontSector;

            if ((line.Flags & DeltaLine.SoundBlock) != 0)
            {
                if (soundBlocks == 0)
                    RecursiveSound(other, 1, target, depth + 1);
            }
            else
            {
                RecursiveSound(other, soundBlocks, target, depth + 1);
            }
        }
    }

    private bool GiveAmmo(DeltaPlayer p, DeltaAmmo ammo, int clips)
    {
        if (ammo == DeltaAmmo.None)
            return false;

        var index = (int) ammo;

        if (p.Ammo[index] >= p.MaxAmmo[index])
            return false;

        var amount = clips == 0 ? DeltaInfo.ClipAmmo[index] / 2 : clips * DeltaInfo.ClipAmmo[index];

        if (Skill == 0 || Skill == 4)
            amount <<= 1;

        var old = p.Ammo[index];
        p.Ammo[index] = Math.Min(p.MaxAmmo[index], old + amount);

        if (old != 0)
            return true;

        switch (ammo)
        {
            case DeltaAmmo.Clip when p.ReadyWeapon == DeltaWeapon.Fist:
                p.PendingWeapon = p.Weapons[(int) DeltaWeapon.Chaingun] ? DeltaWeapon.Chaingun : DeltaWeapon.Pistol;
                break;
            case DeltaAmmo.Shell when p.ReadyWeapon is DeltaWeapon.Fist or DeltaWeapon.Pistol && p.Weapons[(int) DeltaWeapon.Shotgun]:
                p.PendingWeapon = DeltaWeapon.Shotgun;
                break;
            case DeltaAmmo.Cell when p.ReadyWeapon is DeltaWeapon.Fist or DeltaWeapon.Pistol && p.Weapons[(int) DeltaWeapon.Plasma]:
                p.PendingWeapon = DeltaWeapon.Plasma;
                break;
            case DeltaAmmo.Missile when p.ReadyWeapon == DeltaWeapon.Fist && p.Weapons[(int) DeltaWeapon.Missile]:
                p.PendingWeapon = DeltaWeapon.Missile;
                break;
        }

        return true;
    }

    private bool GiveWeapon(DeltaPlayer p, DeltaWeapon weapon, bool dropped)
    {
        var def = DeltaInfo.Weapons[(int) weapon];
        var gaveAmmo = def.Ammo != DeltaAmmo.None && GiveAmmo(p, def.Ammo, dropped ? 1 : 2);
        var gaveWeapon = false;

        if (!p.Weapons[(int) weapon])
        {
            gaveWeapon = true;
            p.Weapons[(int) weapon] = true;
            p.PendingWeapon = weapon;
        }

        return gaveWeapon || gaveAmmo;
    }

    private bool GiveHealth(DeltaPlayer p, int amount, int max)
    {
        if (p.Health >= max)
            return false;

        p.Health = Math.Min(max, p.Health + amount);
        p.Mo.Health = p.Health;
        return true;
    }

    private bool GiveArmor(DeltaPlayer p, int type)
    {
        var amount = type * 100;

        if (p.Armor >= amount)
            return false;

        p.ArmorType = type;
        p.Armor = amount;
        return true;
    }

    private void TouchSpecial(DeltaMobj special, DeltaMobj toucher)
    {
        var delta = special.Z - toucher.Z;

        if (delta > toucher.Height || delta < -8 * DeltaMath.FracUnit)
            return;

        if (toucher.Player is not { } p || toucher.Health <= 0)
            return;

        var dropped = (special.Flags & DeltaFlags.Dropped) != 0;
        var sound = "itemup";

        switch (special.Def.Item)
        {
            case DeltaItem.Clip:
                if (!GiveAmmo(p, DeltaAmmo.Clip, dropped ? 0 : 1))
                    return;
                break;
            case DeltaItem.ClipBox:
                if (!GiveAmmo(p, DeltaAmmo.Clip, 5))
                    return;
                break;
            case DeltaItem.Shells:
                if (!GiveAmmo(p, DeltaAmmo.Shell, 1))
                    return;
                break;
            case DeltaItem.ShellBox:
                if (!GiveAmmo(p, DeltaAmmo.Shell, 5))
                    return;
                break;
            case DeltaItem.Rocket:
                if (!GiveAmmo(p, DeltaAmmo.Missile, 1))
                    return;
                break;
            case DeltaItem.RocketBox:
                if (!GiveAmmo(p, DeltaAmmo.Missile, 5))
                    return;
                break;
            case DeltaItem.Cell:
                if (!GiveAmmo(p, DeltaAmmo.Cell, 1))
                    return;
                break;
            case DeltaItem.CellPack:
                if (!GiveAmmo(p, DeltaAmmo.Cell, 5))
                    return;
                break;
            case DeltaItem.Backpack:
                if (!p.Backpack)
                {
                    for (var i = 0; i < 4; i++)
                    {
                        p.MaxAmmo[i] *= 2;
                    }

                    p.Backpack = true;
                }

                for (var i = 0; i < 4; i++)
                {
                    GiveAmmo(p, (DeltaAmmo) i, 1);
                }

                break;
            case DeltaItem.Stimpack:
                if (!GiveHealth(p, 10, 100))
                    return;
                break;
            case DeltaItem.Medikit:
                if (!GiveHealth(p, 25, 100))
                    return;
                break;
            case DeltaItem.HealthBonus:
                p.Health = Math.Min(200, p.Health + 1);
                p.Mo.Health = p.Health;
                break;
            case DeltaItem.ArmorBonus:
                p.Armor = Math.Min(200, p.Armor + 1);

                if (p.ArmorType == 0)
                    p.ArmorType = 1;

                break;
            case DeltaItem.GreenArmor:
                if (!GiveArmor(p, 1))
                    return;
                break;
            case DeltaItem.BlueArmor:
                if (!GiveArmor(p, 2))
                    return;
                break;
            case DeltaItem.Soulsphere:
                p.Health = Math.Min(200, p.Health + 100);
                p.Mo.Health = p.Health;
                sound = "getpow";
                break;
            case DeltaItem.Megasphere:
                p.Health = 200;
                p.Mo.Health = 200;
                p.Armor = 200;
                p.ArmorType = 2;
                sound = "getpow";
                break;
            case DeltaItem.Invulnerability:
                p.Invulnerability = 30 * TicRate;
                sound = "getpow";
                break;
            case DeltaItem.Berserk:
                p.Strength = 1;
                GiveHealth(p, 100, 100);

                if (p.ReadyWeapon != DeltaWeapon.Fist)
                    p.PendingWeapon = DeltaWeapon.Fist;

                sound = "getpow";
                break;
            case DeltaItem.Invisibility:
                p.Invisibility = 60 * TicRate;
                p.Mo.Flags |= DeltaFlags.Shadow;
                sound = "getpow";
                break;
            case DeltaItem.RadSuit:
                p.IronFeet = 60 * TicRate;
                sound = "getpow";
                break;
            case DeltaItem.Computer:
                sound = "getpow";
                break;
            case DeltaItem.LightAmp:
                p.LightAmp = 120 * TicRate;
                sound = "getpow";
                break;
            case DeltaItem.BlueCard:
            case DeltaItem.RedCard:
            case DeltaItem.YellowCard:
            case DeltaItem.BlueSkull:
            case DeltaItem.RedSkull:
            case DeltaItem.YellowSkull:
                p.Cards[special.Def.Item - DeltaItem.BlueCard] = true;
                break;
            case DeltaItem.Shotgun:
                if (!GiveWeapon(p, DeltaWeapon.Shotgun, dropped))
                    return;
                sound = "wpnup";
                break;
            case DeltaItem.SuperShotgun:
                if (!GiveWeapon(p, DeltaWeapon.SuperShotgun, dropped))
                    return;
                sound = "wpnup";
                break;
            case DeltaItem.Chaingun:
                if (!GiveWeapon(p, DeltaWeapon.Chaingun, dropped))
                    return;
                sound = "wpnup";
                break;
            case DeltaItem.Launcher:
                if (!GiveWeapon(p, DeltaWeapon.Missile, dropped))
                    return;
                sound = "wpnup";
                break;
            case DeltaItem.PlasmaGun:
                if (!GiveWeapon(p, DeltaWeapon.Plasma, dropped))
                    return;
                sound = "wpnup";
                break;
            case DeltaItem.Chainsaw:
                if (!GiveWeapon(p, DeltaWeapon.Chainsaw, dropped))
                    return;
                sound = "wpnup";
                break;
            case DeltaItem.Bfg:
                if (!GiveWeapon(p, DeltaWeapon.Bfg, dropped))
                    return;
                sound = "wpnup";
                break;
            default:
                return;
        }

        if ((special.Flags & DeltaFlags.CountItem) != 0)
            p.Items++;

        Remove(special);
        p.BonusCount += 6;
        StartSound(toucher, sound);
        Message("adt-arena-delta-pickup-" + special.Def.Item.ToString().ToLowerInvariant());
    }

    public void Damage(DeltaMobj target, DeltaMobj? inflictor, DeltaMobj? source, int damage)
    {
        if ((target.Flags & DeltaFlags.Shootable) == 0 || target.Health <= 0)
            return;

        if ((target.Flags & DeltaFlags.SkullFly) != 0)
        {
            target.MomX = 0;
            target.MomY = 0;
            target.MomZ = 0;
        }

        var player = target.Player;

        if (player != null && Skill == 0)
            damage >>= 1;

        if (inflictor != null && (target.Flags & DeltaFlags.NoClip) == 0 && (source?.Player == null || source.Player.ReadyWeapon != DeltaWeapon.Chainsaw))
        {
            var angle = DeltaMath.PointToAngle(target.X - inflictor.X, target.Y - inflictor.Y);
            var thrust = (int) ((long) damage * (DeltaMath.FracUnit >> 3) * 100 / Math.Max(1, target.Def.Mass));

            if (damage < 40 && damage > target.Health && target.Z - inflictor.Z > 64 * DeltaMath.FracUnit && (Random() & 1) != 0)
            {
                angle += DeltaMath.Ang180;
                thrust *= 4;
            }

            target.MomX += DeltaMath.Mul(thrust, DeltaMath.Cos(angle));
            target.MomY += DeltaMath.Mul(thrust, DeltaMath.Sin(angle));
        }

        if (player != null)
        {
            if (player.Invulnerability > 0 && damage < 10000)
                return;

            if (player.ArmorType > 0)
            {
                var saved = player.ArmorType == 1 ? damage / 3 : damage / 2;

                if (player.Armor <= saved)
                {
                    saved = player.Armor;
                    player.ArmorType = 0;
                }

                player.Armor -= saved;
                damage -= saved;
            }

            player.Health = Math.Max(0, player.Health - damage);
            player.Attacker = source;
            player.DamageCount = Math.Min(100, player.DamageCount + damage);
        }

        target.Health -= damage;

        if (target.Health <= 0)
        {
            Kill(source, target);
            return;
        }

        if (Random() < target.Def.PainChance && (target.Flags & DeltaFlags.SkullFly) == 0 && target.Def.PainState >= 0)
        {
            target.Flags |= DeltaFlags.JustHit;
            SetState(target, target.Def.PainState);
        }

        target.ReactionTime = 0;

        if (target.Player != null || target.Threshold != 0 || source == null || source == target)
            return;

        target.Target = source;
        target.Threshold = 100;

        if (target.State == target.Def.SpawnState && target.Def.SeeState >= 0)
            SetState(target, target.Def.SeeState);
    }

    private void Kill(DeltaMobj? source, DeltaMobj target)
    {
        target.Flags &= ~(DeltaFlags.Shootable | DeltaFlags.Float | DeltaFlags.SkullFly);

        if (target.Def != DeltaInfo.LostSoul)
            target.Flags &= ~DeltaFlags.NoGravity;

        target.Flags |= DeltaFlags.Corpse | DeltaFlags.Dropoff;
        target.Height >>= 2;

        if ((target.Flags & DeltaFlags.CountKill) != 0)
            Player.Kills++;

        if (target.Player is { } player)
        {
            target.Flags &= ~DeltaFlags.Solid;
            player.Dead = true;
            player.Health = 0;
            SetPsprite(player, player.Weapon, DeltaInfo.Weapons[(int) player.ReadyWeapon].Down);
            SetPsprite(player, player.Flash, -1);
        }

        var dead = target.Health < -target.Def.SpawnHealth && target.Def.XDeathState >= 0
            ? target.Def.XDeathState
            : target.Def.DeathState;

        if (dead < 0)
        {
            Remove(target);
            return;
        }

        if (!SetState(target, dead))
            return;

        target.Tics -= Random() & 3;

        if (target.Tics < 1)
            target.Tics = 1;

        if (target.Def.Drop is not { } drop)
            return;

        var item = SpawnMobj(target.X, target.Y, OnFloor, drop);
        item.Flags |= DeltaFlags.Dropped;
    }
}
