using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Numerics;
using Content.Shared.ActionBlocker;
using Content.Shared.Actions;
using Content.Shared.Administration.Logs;
using Content.Shared.Audio;
using Content.Shared.CombatMode;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Examine;
using Content.Shared.Hands;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Hands.Components;
using Content.Shared.Mech.Components;
using Content.Shared.Popups;
using Content.Shared.Projectiles;
using Content.Shared.Tag;
using Content.Shared.Throwing;
using Content.Shared.Timing;
using Content.Shared.Verbs;
using Content.Shared.Weapons.Hitscan.Components;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Whitelist;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Serialization;
using Robust.Shared.Timing;
using Robust.Shared.Utility;
using Content.Shared.ADT.Utility;
using Content.Shared.ADT.Weapons.Hitscan.Events;
using Content.Shared.ADT.Mech.Components;
using Content.Shared.ADT.Weapons.Ranged.WearableGun;
using Content.Shared.ADT.Crawling.Components;
using Content.Shared.ADT.Camera; // ADT screenshake
using Content.Shared.Inventory.VirtualItem;
using Content.Shared.Movement.Components;
using Content.Goobstation.Common.Weapons.Multishot; // ADT-Tweak 

namespace Content.Shared.Weapons.Ranged.Systems;

public abstract partial class SharedGunSystem : EntitySystem
{
    // ADT-Tweak-Start
    private static readonly TimeSpan MinFireRateInterval = TimeSpan.FromSeconds(0.1);
    private static readonly TimeSpan MaxFireRateInterval = TimeSpan.FromHours(1);
    private const int MaxCatchUpShots = 100;
    // ADT-Tweak-End

    [Dependency] private ActionBlockerSystem _actionBlockerSystem = default!;
    [Dependency] private EntityWhitelistSystem _whitelistSystem = default!;
    [Dependency] private INetManager _netManager = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private ItemSlotsSystem _slots = default!;
    [Dependency] private RechargeBasicEntityAmmoSystem _recharge = default!;
    [Dependency] private SharedCombatModeSystem _combatMode = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private UseDelaySystem _useDelay = default!;
    [Dependency] protected DamageableSystem Damageable = default!;
    [Dependency] protected ExamineSystemShared Examine = default!;
    [Dependency] protected IGameTiming Timing = default!;
    [Dependency] protected IRobustRandom Random = default!;
    [Dependency] protected ISharedAdminLogManager Logs = default!;
    [Dependency] protected SharedActionsSystem Actions = default!;
    [Dependency] protected SharedAppearanceSystem Appearance = default!;
    [Dependency] protected SharedAudioSystem Audio = default!;
    [Dependency] protected SharedContainerSystem Containers = default!;
    [Dependency] protected SharedMapSystem Maps = default!;
    [Dependency] protected SharedPhysicsSystem Physics = default!;
    [Dependency] protected SharedPointLightSystem Lights = default!;
    [Dependency] protected SharedPopupSystem PopupSystem = default!;
    [Dependency] protected SharedProjectileSystem Projectiles = default!;
    [Dependency] protected SharedTransformSystem TransformSystem = default!;
    [Dependency] protected TagSystem TagSystem = default!;
    [Dependency] protected ThrowingSystem ThrowingSystem = default!;
    [Dependency] private ScreenshakeSystem _screenshake = default!; // ADT screenshake

    /// <summary>
    /// Default projectile speed
    /// </summary>
    public const float ProjectileSpeed = 40f;

    /// <summary>
    ///     Name of the container slot used as the gun's chamber
    /// </summary>
    public const string ChamberSlot = "gun_chamber";

    /// <summary>
    ///     Name of the container slot used as the gun's magazine
    /// </summary>
    public const string MagazineSlot = "gun_magazine";

    private static readonly ProtoId<TagPrototype> TrashTag = "Trash";

    private const float InteractNextFire = 0.3f;
    private const double SafetyNextFire = 0.5;
    private const float EjectOffset = 0.4f;
    protected const string AmmoExamineColor = "yellow";
    protected const string FireRateExamineColor = "yellow";
    public const string ModeExamineColor = "cyan";

    public override void Initialize()
    {
        SubscribeAllEvent<RequestShootEvent>(OnShootRequest);
        SubscribeAllEvent<RequestStopShootEvent>(OnStopShootRequest);
        SubscribeLocalEvent<GunComponent, MeleeHitEvent>(OnGunMelee);

        // Ammo providers
        InitializeBallistic();
        InitializeBattery();
        InitializeCartridge();
        InitializeChamberMagazine();
        InitializeCustomAmmoCounter();
        InitializeMagazine();
        InitializeRevolver();
        InitializeBasicEntity();
        InitializeClothing();
        InitializeContainer();
        InitializeSolution();
        InitializeMechGun();    // ADT Mech Gun
        // Interactions
        SubscribeLocalEvent<GunComponent, GetVerbsEvent<AlternativeVerb>>(OnAltVerb);
        SubscribeLocalEvent<GunComponent, ExaminedEvent>(OnExamine);
        SubscribeLocalEvent<GunComponent, CycleModeEvent>(OnCycleMode);
        SubscribeLocalEvent<GunComponent, HandSelectedEvent>(OnGunSelected);
        SubscribeLocalEvent<GunComponent, MapInitEvent>(OnMapInit);
    }

    private void OnMapInit(Entity<GunComponent> gun, ref MapInitEvent args)
    {
#if DEBUG
        if (gun.Comp.NextFire > Timing.CurTime)
            Log.Warning($"Initializing a map that contains an entity that is on cooldown. Entity: {ToPrettyString(gun)}");

        DebugTools.Assert((gun.Comp.AvailableModes & gun.Comp.SelectedMode) != 0x0);
#endif

        RefreshModifiers((gun, gun));
    }

    private void OnGunMelee(Entity<GunComponent> ent, ref MeleeHitEvent args)
    {
        if (!TryComp<MeleeWeaponComponent>(ent, out var melee))
            return;

        if (melee.NextAttack > ent.Comp.NextFire)
        {
            ent.Comp.NextFire = melee.NextAttack;
            DirtyField(ent.AsNullable(), nameof(GunComponent.NextFire));
        }
    }

    private void OnShootRequest(RequestShootEvent msg, EntitySessionEventArgs args)
    {
        var gunUid = GetEntity(msg.Gun);
        var user = args.SenderSession.AttachedEntity;

        if (user == null ||
            !_combatMode.IsInCombatMode(user) ||
            !TryGetGun(user.Value, out var gun))
        {
            return;
        }

        if (gun.Owner != GetEntity(msg.Gun))
            return;

        // ADT TWEAK START
        if (HasComp<MultishotComponent>(gunUid))
            return;
        // ADT TWEAK END

        // ADT Content start
        if (TryComp<MechPilotComponent>(user.Value, out var mechPilot))
        {
            user = mechPilot.Mech;
        }
        // ADT Content end

// ADT-Tweak Start
//         gun.Comp.ShootCoordinates = GetCoordinates(msg.Coordinates);
//         gun.Comp.Target = GetEntity(msg.Target);
//         AttemptShoot(user.Value, gun);
// ADT-Tweak End
        if (!gun.Comp.BurstActivated)
        {
            gun.Comp.ShootCoordinates = GetCoordinates(msg.Coordinates);
            gun.Comp.Target = GetEntity(msg.Target);
        }

        _shotTick = GetBurstShotTick(gun.Comp) ?? GetRequestTick(msg.Tick);
        try
        {
            AttemptShoot(user.Value, gun);
        }
        finally
        {
            _shotTick = null;
        }

        if (msg.Continuous)
            gun.Comp.ShotCounter = 0;
    }

    private void OnStopShootRequest(RequestStopShootEvent ev, EntitySessionEventArgs args)
    {
        var gunUid = GetEntity(ev.Gun);

        if (args.SenderSession.AttachedEntity == null ||
            !TryComp<GunComponent>(gunUid, out var gun) ||
            !TryGetGun(args.SenderSession.AttachedEntity.Value, out var userGun))
        {
            return;
        }

        if (userGun != (gunUid, gun))
            return;

        StopShooting(userGun);
    }

    public bool CanShoot(GunComponent component)
    {
        if (component.NextFire > Timing.CurTime)
            return false;

        return true;
    }

    /// <summary>
    ///     Tries to get an entity with <see cref="GunComponent"/> from the specified entity's hands, or from the entity itself.
    /// </summary>
    /// <param name="entity">Entity that is holding the gun, or is the gun</param>
    /// <param name="gun">Gun entity to return</param>
    /// <returns>True if gun was found</returns>
    public bool TryGetGun(EntityUid entity, out Entity<GunComponent> gun)
    {
        gun = default;

        // ADT-Tweak-Start
        if (TryComp<MechPilotComponent>(entity, out var mechPilot))
        {
            if (HasComp<MechControlLockedComponent>(entity))
                return false;

            if (TryComp<MechComponent>(mechPilot.Mech, out var mech) &&
                mech.CurrentSelectedEquipment.HasValue &&
                TryComp<GunComponent>(mech.CurrentSelectedEquipment.Value, out var mechGun))
            {
                gun = (mech.CurrentSelectedEquipment.Value, mechGun);
                return true;
            }
        }

        if (_hands.GetActiveItem(entity) is { } held &&
            TryComp(held, out GunComponent? gunComp) &&
            !HasComp<ADTWearableGunComponent>(held))
        {
            gun = (held, gunComp);
            return true;
        }

        if (TryComp<ADTWearableGunUserComponent>(entity, out var wearableUser) &&
            TryComp(wearableUser.Gun, out GunComponent? wearableGun) &&
            (_hands.GetActiveItem(entity) is not { } inHand ||
             TryComp<VirtualItemComponent>(inHand, out var virtualItem) && !_hands.IsHolding(entity, virtualItem.BlockingEntity)))
        {
            gun = (wearableUser.Gun.Value, wearableGun);
            return true;
        }
        // ADT-Tweak-End

        // Last resort is check if the entity itself is a gun.
        if (TryComp(entity, out gunComp))
        {
            gun = (entity, gunComp);
            return true;
        }

        return false;
    }

    private void StopShooting(Entity<GunComponent> ent)
    {
        if (ent.Comp.ShotCounter == 0)
            return;

        ent.Comp.ShotCounter = 0;
// ADT-Tweak Start
//         ent.Comp.ShootCoordinates = null;
//         ent.Comp.Target = null;
// ADT-Tweak End
        // Starlight-start
        if (!ent.Comp.BurstActivated)
        {
            ent.Comp.ShootCoordinates = null;
            ent.Comp.Target = null;
        }
        // Starlight-end
        DirtyField(ent.AsNullable(), nameof(GunComponent.ShotCounter));
    }

    /// <summary>
    /// Attempts to shoot at the target coordinates. Resets the shot counter after every shot.
    /// </summary>
    public bool AttemptShoot(EntityUid user, Entity<GunComponent> gun, EntityCoordinates toCoordinates, EntityUid? target = null)
    {
        gun.Comp.ShootCoordinates = toCoordinates;
        gun.Comp.Target = target;
        var result = AttemptShoot(user, gun);
        gun.Comp.ShotCounter = 0;
        DirtyField(gun.AsNullable(), nameof(GunComponent.ShotCounter));
        return result;
    }

    /// <summary>
    /// Shoots by assuming the gun is the user at default coordinates.
    /// </summary>
    public bool AttemptShoot(Entity<GunComponent> gun)
    {
        var coordinates = new EntityCoordinates(gun, gun.Comp.DefaultDirection);
        gun.Comp.ShootCoordinates = coordinates;
        var result = AttemptShoot(gun, gun);
        gun.Comp.ShotCounter = 0;
        return result;
    }

    private bool AttemptShoot(EntityUid user, Entity<GunComponent> gun)
    {
        if (gun.Comp.FireRateModified <= 0f ||
            !_actionBlockerSystem.CanAttack(user))
        {
            return false;
        }

        var toCoordinates = gun.Comp.ShootCoordinates;

        if (toCoordinates == null)
            return false;

        var curTime = Timing.CurTime;

        // check if anything wants to prevent shooting
        var prevention = new ShotAttemptedEvent
        {
            User = user,
            Used = gun
        };
        RaiseLocalEvent(gun, ref prevention);
        if (prevention.Cancelled)
            return false;

        RaiseLocalEvent(user, ref prevention);
        if (prevention.Cancelled)
            return false;

        // Need to do this to play the clicking sound for empty automatic weapons
        // but not play anything for burst fire.
        if (gun.Comp.NextFire > curTime)
            return false;

        // ADT-Tweak-Start
        var fireRateSeconds = 1d / gun.Comp.FireRateModified;

        if (gun.Comp.SelectedMode == SelectiveFire.Burst || gun.Comp.BurstActivated)
            fireRateSeconds = 1d / gun.Comp.BurstFireRate;

        if (double.IsNaN(fireRateSeconds) || fireRateSeconds < MinFireRateInterval.TotalSeconds)
        {
            fireRateSeconds = MinFireRateInterval.TotalSeconds;
        }
        else if (double.IsInfinity(fireRateSeconds) || fireRateSeconds > MaxFireRateInterval.TotalSeconds)
        {
            fireRateSeconds = MaxFireRateInterval.TotalSeconds;
        }

        var fireRate = TimeSpan.FromSeconds(fireRateSeconds);
        // ADT-Tweak-End

        // First shot
        // Previously we checked shotcounter but in some cases all the bullets got dumped at once
        // curTime - fireRate is insufficient because if you time it just right you can get a 3rd shot out slightly quicker.
// ADT-Tweak Start
//         if (gun.Comp.NextFire < curTime - fireRate || gun.Comp.ShotCounter == 0 && gun.Comp.NextFire < curTime)
// ADT-Tweak End
        if (gun.Comp.NextFire < curTime - fireRate || (gun.Comp.ShotCounter == 0 && gun.Comp.NextFire < curTime))
            gun.Comp.NextFire = curTime;

        var shots = 0;
        var lastFire = gun.Comp.NextFire;

        // ADT-Tweak-Start
        while (gun.Comp.NextFire <= curTime && shots < MaxCatchUpShots)
        {
            gun.Comp.NextFire += fireRate;
            shots++;
        }
        // ADT-Tweak-End

        // NextFire has been touched regardless so need to dirty the gun.
        DirtyField(gun.AsNullable(), nameof(GunComponent.NextFire));

        // Get how many shots we're actually allowed to make, due to clip size or otherwise.
        // Don't do this in the loop so we still reset NextFire.
        if (!gun.Comp.BurstActivated)
        {
            switch (gun.Comp.SelectedMode)
            {
                case SelectiveFire.SemiAuto:
                    shots = Math.Min(shots, 1 - gun.Comp.ShotCounter);
                    break;
                case SelectiveFire.Burst:
                    shots = Math.Min(shots, gun.Comp.ShotsPerBurstModified - gun.Comp.ShotCounter);
                    break;
                case SelectiveFire.FullAuto:
                    break;
                default:
                    throw new ArgumentOutOfRangeException($"No implemented shooting behavior for {gun.Comp.SelectedMode}!");
            }
        }
        else
        {
            shots = Math.Min(shots, gun.Comp.ShotsPerBurstModified - gun.Comp.ShotCounter);
        }

        var attemptEv = new AttemptShootEvent(user, null);
        RaiseLocalEvent(gun, ref attemptEv);

        if (attemptEv.Cancelled)
        {
            if (attemptEv.Message != null)
            {
                PopupSystem.PopupEntity(attemptEv.Message, gun, user);
            }
// ADT-Tweak Start
//             gun.Comp.BurstActivated = false;
//             gun.Comp.BurstShotsCount = 0;
// ADT-Tweak End
            gun.Comp.NextFire = TimeSpan.FromSeconds(Math.Max(lastFire.TotalSeconds + SafetyNextFire, gun.Comp.NextFire.TotalSeconds));
            SetBurst(gun, false, 0);
            return false;
        }

        var fromCoordinates = Transform(user).Coordinates;
        // Remove ammo
        var ev = new TakeAmmoEvent(shots, [], fromCoordinates, user);

        // Listen it just makes the other code around it easier if shots == 0 to do this.
        if (shots > 0)
            RaiseLocalEvent(gun, ev);

        DebugTools.Assert(ev.Ammo.Count <= shots);
        DebugTools.Assert(shots >= 0);
        UpdateAmmoCount(gun);

        // Even if we don't actually shoot update the ShotCounter. This is to avoid spamming empty sounds
        // where the gun may be SemiAuto or Burst.
        gun.Comp.ShotCounter += shots;
        DirtyField(gun.AsNullable(), nameof(GunComponent.ShotCounter));

        if (ev.Ammo.Count <= 0)
        {
            // triggers effects on the gun if it's empty
            var emptyGunShotEvent = new OnEmptyGunShotEvent(user);
            RaiseLocalEvent(gun, ref emptyGunShotEvent);

// ADT-Tweak Start
//             gun.Comp.BurstActivated = false;
//             gun.Comp.BurstShotsCount = 0;
// ADT-Tweak End
            SetBurst(gun, false, 0); // Starlight-edit
            gun.Comp.NextFire += TimeSpan.FromSeconds(gun.Comp.BurstCooldown);

            // Play empty gun sounds if relevant
            // If they're firing an existing clip then don't play anything.
            if (shots > 0)
            {
                PopupSystem.PopupCursor(ev.Reason ?? Loc.GetString("gun-magazine-fired-empty"), user);

                // Don't spam safety sounds at gun fire rate, play it at a reduced rate.
                // May cause prediction issues? Needs more tweaking
                gun.Comp.NextFire = TimeSpan.FromSeconds(Math.Max(lastFire.TotalSeconds + SafetyNextFire, gun.Comp.NextFire.TotalSeconds));
                Audio.PlayPredicted(gun.Comp.SoundEmpty, gun, user);
                return false;
            }

            return false;
        }

        // Handle burstfire
// ADT-Tweak Start
//         if (gun.Comp.SelectedMode == SelectiveFire.Burst)
//         {
//             gun.Comp.BurstActivated = true;
//         }
//         if (gun.Comp.BurstActivated)
// ADT-Tweak End
        if (gun.Comp.SelectedMode == SelectiveFire.Burst || gun.Comp.BurstActivated)
        {
// ADT-Tweak Start
//             gun.Comp.BurstShotsCount += shots;
//             if (gun.Comp.BurstShotsCount >= gun.Comp.ShotsPerBurstModified)
// ADT-Tweak End
            var burstShots = gun.Comp.BurstShotsCount + shots;

            if (!gun.Comp.BurstActivated)
            {
                gun.Comp.BurstTick = ShotTick;
                DirtyField(gun.AsNullable(), nameof(GunComponent.BurstTick));
            }

            if (burstShots >= gun.Comp.ShotsPerBurstModified)
            {
                gun.Comp.NextFire += TimeSpan.FromSeconds(gun.Comp.BurstCooldown);
// ADT-Tweak Start
//                 gun.Comp.BurstActivated = false;
//                 gun.Comp.BurstShotsCount = 0;
// ADT-Tweak End
                SetBurst(gun, false, 0);
            }
            else
            {
                SetBurst(gun, true, burstShots);
            }
        }
        var shotEv = new GunShotEvent(user, ev.Ammo, fromCoordinates, toCoordinates.Value); // ADT TWEAK
        RaiseLocalEvent(gun, ref shotEv); //ADT tweak
        // Shoot confirmed - sounds also played here in case it's invalid (e.g. cartridge already spent).
        // ADT screenshake: preserve the existing hitscan Shoot signature.
        var fired = ev.Ammo.Any(ammo => ammo.Shootable is not CartridgeAmmoComponent { Spent: true });
        Shoot(gun, ev.Ammo, fromCoordinates, shotEv.ToCoordinates, out var userImpulse, user, throwItems: attemptEv.ThrowItems); //ADTR tweaked
        if (fired)
        {
            var rotation = new ScreenshakeParameters
            {
                Trauma = 0.035f * gun.Comp.CameraRecoilScalarModified,
                DecayRate = 1.2f,
                Frequency = 0.008f,
            };
            _screenshake.Screenshake(user, null, rotation);
        }

        if (!userImpulse || !TryComp<PhysicsComponent>(user, out var userPhysics))
            return true;

        var shooterEv = new ShooterImpulseEvent();
        RaiseLocalEvent(user, ref shooterEv);

        if (shooterEv.Push)
            CauseImpulse(fromCoordinates, toCoordinates.Value, (user, userPhysics));
        
        UpdateAmmoCount(gun); // ADT Tweak
        return true;
    }

    public void Shoot(
        Entity<GunComponent> gun,
        EntityUid ammo,
        EntityCoordinates fromCoordinates,
        EntityCoordinates toCoordinates,
        out bool userImpulse,
        EntityUid? user = null,
        bool throwItems = false)
    {
        var shootable = EnsureShootable(ammo);
        Shoot(gun, new List<(EntityUid? Entity, IShootable Shootable)>(1) { (ammo, shootable) }, fromCoordinates, toCoordinates, out userImpulse, user, throwItems);
    }

    public abstract void Shoot(
        Entity<GunComponent> gun,
        List<(EntityUid? Entity, IShootable Shootable)> ammo,
        EntityCoordinates fromCoordinates,
        EntityCoordinates toCoordinates,
        out bool userImpulse,
        EntityUid? user = null,
        bool throwItems = false);

    public void ShootProjectile(EntityUid uid, Vector2 direction, Vector2 gunVelocity, EntityUid? gunUid, EntityUid? user = null, float speed = ProjectileSpeed)
    {
        var physics = EnsureComp<PhysicsComponent>(uid);
        Physics.SetBodyStatus(uid, physics, BodyStatus.InAir);

// ADT-Tweak Start
//         var targetMapVelocity = gunVelocity + direction.Normalized() * speed;
// ADT-Tweak End
        var targetMapVelocity = gunVelocity + (direction.Normalized() * speed);
        var currentMapVelocity = Physics.GetMapLinearVelocity(uid, physics);
        var finalLinear = physics.LinearVelocity + targetMapVelocity - currentMapVelocity;
        Physics.SetLinearVelocity(uid, finalLinear, body: physics);

        var projectile = EnsureComp<ProjectileComponent>(uid);
        projectile.Weapon = gunUid;
        var shooter = user ?? gunUid;
        if (shooter != null)
            Projectiles.SetShooter(uid, projectile, shooter.Value);

        TransformSystem.SetWorldRotation(uid, direction.ToWorldAngle() + projectile.Angle);

        // ADT-Tweak start
        if (user != null && HasComp<ProjectileIgnoreCrawlingComponent>(user.Value))
        {
            EnsureComp<ProjectileIgnoreCrawlingComponent>(uid);
        }

        if (user != null && HasComp<ADTPreciseProjectileTargetComponent>(user.Value))
        {
            EnsureComp<ADTPreciseProjectileTargetComponent>(uid);
        }
        // ADT-Tweak end

        var ev = new ProjectileShotEvent();
        RaiseLocalEvent(uid, ref ev);
    }

    /// <summary>
    /// Call this whenever the ammo count for a gun changes.
    /// </summary>
    protected virtual void UpdateAmmoCount(EntityUid uid, bool prediction = true) { }

    protected void SetCartridgeSpent(EntityUid uid, CartridgeAmmoComponent cartridge, bool spent)
    {
        if (cartridge.Spent != spent)
            DirtyField(uid, cartridge, nameof(CartridgeAmmoComponent.Spent));

        cartridge.Spent = spent;
        Appearance.SetData(uid, AmmoVisuals.Spent, spent);

        if (!cartridge.MarkSpentAsTrash)
            return;

        if (spent)
            TagSystem.AddTag(uid, TrashTag);
        else
            TagSystem.RemoveTag(uid, TrashTag);
    }

    /// <summary>
    /// Drops a single cartridge / shell
    /// </summary>
    protected void EjectCartridge(
        EntityUid entity,
        Angle? angle = null,
// ADT-Tweak Start
//         bool playSound = true)
// ADT-Tweak End
        bool playSound = true,
        EntityUid? user = null) // Starlight-edit: predicted the sound
    {
        // TODO: Sound limit version.
        var offsetPos = Random.NextVector2(EjectOffset);
        var xform = Transform(entity);

        var coordinates = xform.Coordinates;
        coordinates = coordinates.Offset(offsetPos);

        TransformSystem.SetCoordinates(entity, xform, coordinates, rotation: Random.NextAngle());
        TransformSystem.AttachToGridOrMap(entity, xform);

        // decides direction the casing ejects and only when not cycling
        if (angle != null)
        {
            var ejectAngle = angle.Value;
            ejectAngle += 3.7f; // 212 degrees; casings should eject slightly to the right and behind of a gun
            ThrowingSystem.TryThrow(entity, ejectAngle.ToVec().Normalized() / 100, 5f);
        }
        if (playSound && TryComp<CartridgeAmmoComponent>(entity, out var cartridge))
        {
            var audioParams = cartridge.EjectSound?.Params ?? AudioParams.Default;
            audioParams = audioParams.AddVolume(-1f).WithVariation(SharedContentAudioSystem.DefaultVariation);
// ADT-Tweak Start
//             Audio.PlayPvs(cartridge.EjectSound, entity, audioParams);
// ADT-Tweak End
            if (user != null)
                Audio.PlayPredicted(cartridge.EjectSound, entity, user, audioParams);
            else
                Audio.PlayPvs(cartridge.EjectSound, entity, audioParams);
        }
    }

    protected IShootable EnsureShootable(EntityUid uid)
    {
        if (TryComp<CartridgeAmmoComponent>(uid, out var cartridge))
            return cartridge;

        if (TryComp<HitscanAmmoComponent>(uid, out var hitscanAmmo))
            return hitscanAmmo;

        return EnsureComp<AmmoComponent>(uid);
    }

    protected void RemoveShootable(EntityUid uid)
    {
        RemCompDeferred<CartridgeAmmoComponent>(uid);
        RemCompDeferred<AmmoComponent>(uid);
    }

    protected void MuzzleFlash(EntityUid gun, AmmoComponent component, Angle worldAngle, EntityUid? user = null)
    {
        var attemptEv = new GunMuzzleFlashAttemptEvent();
        RaiseLocalEvent(gun, ref attemptEv);
        if (attemptEv.Cancelled)
            return;

        var sprite = component.MuzzleFlash;

        if (sprite == null)
            return;

        var ev = new MuzzleFlashEvent(GetNetEntity(gun), sprite, worldAngle);
        CreateEffect(gun, ev, user);
    }

    public void CauseImpulse(EntityCoordinates fromCoordinates, EntityCoordinates toCoordinates, Entity<PhysicsComponent> user)
    {
        var fromMap = TransformSystem.ToMapCoordinates(fromCoordinates).Position;
        var toMap = TransformSystem.ToMapCoordinates(toCoordinates).Position;
        var shotDirection = (toMap - fromMap).Normalized();

        const float impulseStrength = 25.0f;
        var impulseVector = shotDirection * impulseStrength;
        Physics.ApplyLinearImpulse(user, -impulseVector, body: user.Comp);
    }

    protected static readonly AudioParams EjectSoundParams =
        AudioParams.Default.WithVariation(SharedContentAudioSystem.DefaultVariation).WithVolume(-1f);

    public Angle PeekSpread(Entity<GunComponent?> gun, TimeSpan? curTime = null)
    {
        if (!Resolve(gun, ref gun.Comp, false))
            return Angle.Zero;

        var resolved = (gun.Owner, gun.Comp);
        EnsureSpreadModifiers(resolved);
        return new Angle(GetNextShotTheta(gun.Comp, curTime ?? Timing.CurTime) + GetAmmoSpread(resolved).Theta);
    }

    /// <summary>
    /// Rebuilds the cone from the gun's own angles plus whatever is modifying them right now,
    /// including a two-handed grip. The stored angles stay at zero until something asks.
    /// </summary>
    private void EnsureSpreadModifiers(Entity<GunComponent> gun)
    {
        RefreshModifiers((gun.Owner, gun.Comp));
    }

    /// <summary>
    /// Full fan of the next cartridge, after this gun's own spread modifier.
    /// A slug or a rifle round is zero, so only the recoil cone remains.
    /// </summary>
    private Angle GetAmmoSpread(Entity<GunComponent> gun)
    {
        if (!TryGetNextAmmoProto(gun, out var proto))
            return Angle.Zero;

        var spread = SpreadOf(proto);
        if (spread == Angle.Zero)
            return Angle.Zero;

        var ev = new GunGetAmmoSpreadEvent(spread);
        RaiseLocalEvent(gun, ref ev);
        return ev.Spread;
    }

    private bool TryGetNextAmmoProto(Entity<GunComponent> gun, out EntProtoId proto)
    {
        proto = default;

        var chamber = GetChamberEntity(gun);
        if (chamber != null && TryComp<CartridgeAmmoComponent>(chamber.Value, out var cartridge) && !cartridge.Spent)
        {
            proto = cartridge.Prototype;
            return true;
        }

        if (!TryComp<BallisticAmmoProviderComponent>(gun, out var ballistic))
            return false;

        if (ballistic.Entities.Count > 0
            && TryComp<CartridgeAmmoComponent>(ballistic.Entities[^1], out var shell)
            && !shell.Spent)
        {
            proto = shell.Prototype;
            return true;
        }

        if (ballistic.UnspawnedCount <= 0 || ballistic.Proto is not { } unspawned)
            return false;

        proto = unspawned;
        return true;
    }

    private Angle SpreadOf(EntProtoId id)
    {
        if (!_proto.TryIndex(id, out EntityPrototype? proto))
            return Angle.Zero;

        if (proto.TryGetComponent(out ProjectileSpreadComponent? spread))
            return spread.Spread;

        // The chamber holds a cartridge. The fan lives on the projectile it spawns.
        if (proto.TryGetComponent(out CartridgeAmmoComponent? cartridge))
            return SpreadOf(cartridge.Prototype);

        return Angle.Zero;
    }

    /// <summary>
    /// Applies recoil to the current shot and stores that angle, matching vanilla ADT.
    /// </summary>
    public Angle UpdateCurrentAngle(Entity<GunComponent> gun, TimeSpan? curTime = null)
    {
        EnsureSpreadModifiers(gun);
        var theta = GetNextShotTheta(gun.Comp, curTime ?? Timing.CurTime);
        gun.Comp.CurrentAngle = new Angle(theta);
        DirtyField(gun.AsNullable(), nameof(GunComponent.CurrentAngle));
        return gun.Comp.CurrentAngle;
    }

    private static double GetNextShotTheta(GunComponent comp, TimeSpan curTime)
    {
        // LastFire is the next allowed shot, so it sits in the future while the gun cycles.
        // Decay must not run backwards during that wait, or the cone opens on its own.
        var timeSinceLastFire = Math.Max(0, (curTime - comp.LastFire).TotalSeconds);
        return MathHelper.Clamp(
            comp.CurrentAngle.Theta + comp.AngleIncreaseModified.Theta - comp.AngleDecayModified.Theta * timeSinceLastFire,
            comp.MinAngleModified.Theta,
            comp.MaxAngleModified.Theta);
    }

    public Angle GetRecoilAngle(Entity<GunComponent> gun, Angle direction, TimeSpan? curTime = null)
    {
        var spread = UpdateCurrentAngle(gun, curTime).Theta;

#pragma warning disable CS0618
        var random = GetShotRandom(gun, RecoilSalt).NextFloat(-0.5f, 0.5f);
#pragma warning restore CS0618
        return new Angle(direction.Theta + spread * random);
    }

    private void SetBurst(Entity<GunComponent> gun, bool activated, int shotsCount)
    {
        if (gun.Comp.BurstActivated != activated)
        {
            gun.Comp.BurstActivated = activated;
            DirtyField(gun.AsNullable(), nameof(GunComponent.BurstActivated));
        }

        if (gun.Comp.BurstShotsCount != shotsCount)
        {
            gun.Comp.BurstShotsCount = shotsCount;
            DirtyField(gun.AsNullable(), nameof(GunComponent.BurstShotsCount));
        }
    }

    public bool ContinueBurst(EntityUid user, Entity<GunComponent> gun)
    {
        if (gun.Comp.ShootCoordinates == null)
        {
            SetBurst(gun, false, 0);
            return false;
        }

        var previous = _shotTick;
        _shotTick = GetBurstShotTick(gun.Comp) ?? previous;
        try
        {
            return AttemptShoot(user, gun);
        }
        finally
        {
            _shotTick = previous;
        }
    }

    public void RefreshModifiers(Entity<GunComponent?> gun)
    {
        if (!Resolve(gun, ref gun.Comp))
            return;

        var comp = gun.Comp;
        var ev = new GunRefreshModifiersEvent(
            (gun, comp),
            comp.SoundGunshot,
            comp.CameraRecoilScalar,
            comp.AngleIncrease,
            comp.AngleDecay,
            comp.MaxAngle,
            comp.MinAngle,
            comp.ShotsPerBurst,
            comp.FireRate,
            comp.ProjectileSpeed
        );

        RaiseLocalEvent(gun, ref ev);

        if (comp.SoundGunshotModified != ev.SoundGunshot)
        {
            comp.SoundGunshotModified = ev.SoundGunshot;
            DirtyField(gun, nameof(GunComponent.SoundGunshotModified));
        }

        if (!MathHelper.CloseTo(comp.CameraRecoilScalarModified, ev.CameraRecoilScalar))
        {
            comp.CameraRecoilScalarModified = ev.CameraRecoilScalar;
            DirtyField(gun, nameof(GunComponent.CameraRecoilScalarModified));
        }

        if (!comp.AngleIncreaseModified.EqualsApprox(ev.AngleIncrease))
        {
            comp.AngleIncreaseModified = ev.AngleIncrease;
            DirtyField(gun, nameof(GunComponent.AngleIncreaseModified));
        }

        if (!comp.AngleDecayModified.EqualsApprox(ev.AngleDecay))
        {
            comp.AngleDecayModified = ev.AngleDecay;
            DirtyField(gun, nameof(GunComponent.AngleDecayModified));
        }

        if (!comp.MaxAngleModified.EqualsApprox(ev.MaxAngle))
        {
            comp.MaxAngleModified = ev.MaxAngle;
            DirtyField(gun, nameof(GunComponent.MaxAngleModified));
        }

        if (!comp.MinAngleModified.EqualsApprox(ev.MinAngle))
        {
            comp.MinAngleModified = ev.MinAngle;
            DirtyField(gun, nameof(GunComponent.MinAngleModified));
        }

        if (comp.ShotsPerBurstModified != ev.ShotsPerBurst)
        {
            comp.ShotsPerBurstModified = ev.ShotsPerBurst;
            DirtyField(gun, nameof(GunComponent.ShotsPerBurstModified));
        }

        if (!MathHelper.CloseTo(comp.FireRateModified, ev.FireRate))
        {
            comp.FireRateModified = ev.FireRate;
            DirtyField(gun, nameof(GunComponent.FireRateModified));
        }

        if (!MathHelper.CloseTo(comp.ProjectileSpeedModified, ev.ProjectileSpeed))
        {
            comp.ProjectileSpeedModified = ev.ProjectileSpeed;
            DirtyField(gun, nameof(GunComponent.ProjectileSpeedModified));
        }
    }

    protected abstract void CreateEffect(EntityUid gunUid, MuzzleFlashEvent message, EntityUid? user = null);

    public abstract void PlayImpactSound(EntityUid otherEntity, DamageSpecifier? modifiedDamage, SoundSpecifier? weaponSound, bool forceWeaponSound);

    /// <summary>
    /// Used for animated effects on the client.
    /// </summary>
    [Serializable, NetSerializable]
    public sealed class HitscanEvent : EntityEventArgs
    {
// ADT-Tweak Start
//         public List<(NetCoordinates coordinates, Angle angle, SpriteSpecifier Sprite, float Distance)> Sprites = new();
//         public float Lifetime; // ADT-Tweak BAS
// ADT-Tweak End
        /// <summary>
        /// Legacy sprite list (BSA / lasers without Trace aggregation).
        /// </summary>
        public List<(NetCoordinates coordinates, Angle angle, SpriteSpecifier Sprite, float Distance)>? Sprites;

        /// <summary>
        /// ADT BSA lifetime for legacy <see cref="Sprites"/> playback.
        /// </summary>
        public float Lifetime;

        // ADT: Starlight Shooting 2.0 / Hollow Point multi-segment traces
        public List<HitscanTrace>? Traces;
        public SpriteSpecifier? MuzzleFlash;
        public SpriteSpecifier? TravelFlash;
        public SpriteSpecifier? ImpactFlash;
        public ExtendedSpriteSpecifier? Bullet;
        public float Speed = 315f;
        public float MuzzleLinger = 0.6f;
        public float TravelLinger = 0.8f;
        public float ImpactLinger = 1.3f;
        public float BeamStartScale = 0.05f;
        public float FlashThickness = 0.5f;
        public string? ImpactSparks = "ImpactSparksEffect";
        public string? BulletHole = "BulletHoleEffect";
        public float BulletHoleOffset = 0.15f;

        public NetEntity? Shooter;
        public NetEntity? Gun;

        /// <summary>
        /// Seed of the shot this trace belongs to, so the shooter can match a predicted trace.
        /// </summary>
        public int? PredictionSeed;

        /// <summary>
        /// Prototype of the hitscan, so the shooter can play the impact sound the server leaves to it.
        /// </summary>
        public string? Prototype;
    }

    /// <summary>
    /// Get the ammo count for a given EntityUid. Can be a firearm or magazine.
    /// </summary>
    public int GetAmmoCount(EntityUid uid)
    {
        var ammoEv = new GetAmmoCountEvent();
        RaiseLocalEvent(uid, ref ammoEv);
        return ammoEv.Count;
    }

    /// <summary>
    /// Get the ammo capacity for a given EntityUid. Can be a firearm or magazine.
    /// </summary>
    public int GetAmmoCapacity(EntityUid uid)
    {
        var ammoEv = new GetAmmoCountEvent();
        RaiseLocalEvent(uid, ref ammoEv);
        return ammoEv.Capacity;
    }

    public override void Update(float frameTime)
    {
        UpdateBattery(frameTime);
        UpdateBallistic(frameTime);
    }
}

/// <summary>
///     Raised directed on the gun before firing to see if the shot should go through.
/// </summary>
/// <remarks>
///     Handling this in server exclusively will lead to mispredicts.
/// </remarks>
/// <param name="User">The user that attempted to fire this gun.</param>
/// <param name="Cancelled">Set this to true if the shot should be cancelled.</param>
/// <param name="ThrowItems">Set this to true if the ammo shouldn't actually be fired, just thrown.</param>
[ByRefEvent]
public record struct AttemptShootEvent(EntityUid User, string? Message, bool Cancelled = false, bool ThrowItems = false);

/// <summary>
///     Raised directed on the gun after firing.
/// </summary>
/// <param name="User">The user that fired this gun.</param>
[ByRefEvent]
public record struct GunShotEvent(EntityUid User, List<(EntityUid? Uid, IShootable Shootable)> Ammo, EntityCoordinates FromCoordinates, EntityCoordinates ToCoordinates); // ADT TWEAK

/// <summary>
/// Raised on an entity after firing a gun to see if any components or systems would allow this entity to be pushed
/// by the gun they're firing. If true, GunSystem will create an impulse on our entity.
/// </summary>
[ByRefEvent]
public record struct ShooterImpulseEvent()
{
    public bool Push;
};

public enum EffectLayers : byte
{
    Unshaded,
}

[Serializable, NetSerializable]
public enum AmmoVisuals : byte
{
    Spent,
    AmmoCount,
    AmmoMax,
    HasAmmo, // used for generic visualizers. c# stuff can just check ammocount != 0
    IsFull, // used for generic visualizers. c# stuff can just check ammocount == ammomax
    MagLoaded,
    BoltClosed,
}
