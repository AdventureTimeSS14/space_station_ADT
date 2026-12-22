using Content.Server.Explosion.EntitySystems;
using Content.Server.Stealth;
using Content.Shared.Actions;
using Content.Shared.ADT.Crawling;
using Content.Shared.ADT.Implants;
using Content.Shared.Armor;
using Content.Shared.Damage;
using Content.Shared.Explosion;
using Content.Shared.Inventory;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Stealth.Components;
using Content.Shared.Storage.EntitySystems;
using Content.Shared.Tag;
using Content.Shared.Weapons.Melee;
using Robust.Server.Audio;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Content.Shared.Interaction.Components;
using Robust.Shared.Timing;
using Robust.Shared.Prototypes;
using Content.Shared.Damage.Prototypes;
using Content.Server.Emp;
using Content.Shared.Stunnable;
using Content.Shared.Jittering;
using Content.Shared.Damage.Systems;
using Content.Shared.Weapons.Reflect;
using Content.Shared.ADT.CantShoot;
using Content.Shared.Emp;

namespace Content.Server.ADT.Implants;

public sealed class VisibleImplantSystem : SharedVisibleImplantSystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MovementSpeedModifierSystem _movementSpeed = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private ExplosionSystem _explosion = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private SharedActionsSystem _action = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private StealthSystem _stealth = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedJitteringSystem _jittering = default!;
    [Dependency] private DamageableSystem _damageable = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MantisDaggersComponent, MapInitEvent>(InitDaggers);
        SubscribeLocalEvent<MantisDaggersComponent, ComponentShutdown>(ShutdownDaggers);
        SubscribeLocalEvent<MantisDaggersComponent, ToggleMantisDaggersEvent>(OnToggleDaggers);
        SubscribeLocalEvent<MantisDaggersComponent, EmpPulseEvent>(OnEmpPulse);

        SubscribeLocalEvent<MistralFistsComponent, MapInitEvent>(InitFists);
        SubscribeLocalEvent<MistralFistsComponent, ComponentShutdown>(ShutdownFists);

        SubscribeLocalEvent<SundownerShieldsComponent, MapInitEvent>(InitShields);
        SubscribeLocalEvent<SundownerShieldsComponent, ComponentShutdown>(ShutdownShields);
        SubscribeLocalEvent<SundownerShieldsComponent, InventoryRelayedEvent<ExplosionDownAttemptEvent>>(OnSundownerExplosionDown);
        SubscribeLocalEvent<SundownerShieldsComponent, GetExplosionResistanceEvent>(OnGetExplosionResistance);
        SubscribeLocalEvent<SundownerShieldsComponent, DamageModifyEvent>(OnDamage);
        SubscribeLocalEvent<SundownerShieldsComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshMovespeed);
        SubscribeLocalEvent<SundownerShieldsComponent, ToggleSundownerShieldsEvent>(OnToggleShields);

        SubscribeLocalEvent<GigaMusclesComponent, MapInitEvent>(OnMusclesInit);
        SubscribeLocalEvent<GigaMusclesComponent, ComponentShutdown>(OnMusclesShutdown);
        SubscribeLocalEvent<GigaMusclesComponent, ToggleMusclesEvent>(OnMusclesToggle);

        SubscribeLocalEvent<ToggleableStealthComponent, MapInitEvent>(InitStealth);
        SubscribeLocalEvent<ToggleableStealthComponent, ComponentShutdown>(ShutdownStealth);
        SubscribeLocalEvent<ToggleableStealthComponent, ToggleCompStealthEvent>(OnToggleStealth);
    }

    #region Daggers
    private void InitDaggers(EntityUid uid, MantisDaggersComponent comp, MapInitEvent args)
    {
        comp.EmpLastPulse = _timing.CurTime - comp.EmpCooldown;
        _action.AddAction(uid, ref comp.ActionEntity, "ActionToggleMantisDaggers");
        comp.Container = _container.EnsureContainer<Container>(uid, "MantisDaggersContainer");
        Dirty(uid, comp);
    }

    public void SetDaggerSides(EntityUid uid, MantisDaggerSide sides)
    {
        if (TerminatingOrDeleted(uid) || !HasComp<MobStateComponent>(uid))
            return;

        if (sides == MantisDaggerSide.None)
        {
            RemComp<MantisDaggersComponent>(uid);
            return;
        }

        var comp = EnsureComp<MantisDaggersComponent>(uid);
        if (comp.Sides == sides)
            return;

        comp.Sides = sides;
        UpdateDaggerWeapon(uid, comp);
    }

    private void UpdateDaggerWeapon(EntityUid uid, MantisDaggersComponent comp)
    {
        QueueDel(comp.InnateWeapon);

        comp.Container = _container.EnsureContainer<Container>(uid, "MantisDaggersContainer");
        var proto = comp.Sides == (MantisDaggerSide.Left | MantisDaggerSide.Right) ? comp.PairWeapon : comp.SingleWeapon;
        comp.InnateWeapon = Spawn(proto, Transform(uid).Coordinates);
        _container.Insert(comp.InnateWeapon.Value, comp.Container, force: true);

        if (comp.Active)
            SetDaggersActive(uid, comp, true);

        Dirty(uid, comp);
    }

    private void SetDaggersActive(EntityUid uid, MantisDaggersComponent comp, bool active)
    {
        comp.Active = active;

        _appearance.SetData(uid, MantisDaggersVisuals.Left, active && (comp.Sides & MantisDaggerSide.Left) != 0);
        _appearance.SetData(uid, MantisDaggersVisuals.Right, active && (comp.Sides & MantisDaggerSide.Right) != 0);

        if (!active)
        {
            RemComp<ReflectComponent>(uid);
            RemComp<CantShootComponent>(uid);
            return;
        }

        var cantshoot = EnsureComp<CantShootComponent>(uid);
        cantshoot.Popup = "mantis-daggers-cantshoot";

        if (TryComp<ReflectComponent>(comp.InnateWeapon, out var weaponReflect))
        {
            var reflect = EnsureComp<ReflectComponent>(uid);
            reflect.ReflectProb = weaponReflect.ReflectProb;
            Dirty(uid, reflect);
        }
    }

    private void ShutdownDaggers(EntityUid uid, MantisDaggersComponent comp, ComponentShutdown args)
    {
        if (comp.Active && !TerminatingOrDeleted(uid))
            SetDaggersActive(uid, comp, false);

        _action.RemoveAction(uid, comp.ActionEntity);
        QueueDel(comp.InnateWeapon);
        _container.ShutdownContainer(comp.Container);
    }

    private void OnToggleDaggers(EntityUid uid, MantisDaggersComponent comp, ToggleMantisDaggersEvent args)
    {
        if (_timing.CurTime < comp.EmpLastPulse + comp.EmpCooldown)
        {
            args.Handled = true;
            return;
        }

        if (args.Handled)
            return;

        if (comp.Sides == MantisDaggerSide.None)
            return;

        if (!TryComp<MeleeWeaponComponent>(uid, out var melee))
            return;

        _action.SetCooldown(comp.ActionEntity, TimeSpan.FromSeconds(comp.Active ? 1 : 2));
        SetDaggersActive(uid, comp, !comp.Active);
        _audio.PlayEntity(comp.Sound, Filter.Pvs(uid), uid, true);
        Dirty(uid, comp);
    }

    private void OnEmpPulse(Entity<MantisDaggersComponent> ent, ref EmpPulseEvent args)
    {
        ent.Comp.EmpLastPulse = _timing.CurTime;
        var uid = ent.Owner;

        _damageable.TryChangeDamage(uid, ent.Comp.EmpDamage, ignoreResistances: true);

        if (ent.Comp.Active)
        {
            SetDaggersActive(uid, ent.Comp, false);
            _jittering.DoJitter(uid, TimeSpan.FromSeconds(10f), true);
            Spawn("EffectSparks", Transform(uid).Coordinates);
            _audio.PlayEntity(ent.Comp.Sound, Filter.Pvs(uid), uid, true);
            Dirty(uid, ent.Comp);
        }
    }
    #endregion

    #region Fists
    private void InitFists(EntityUid uid, MistralFistsComponent comp, MapInitEvent args)
    {
        comp.Container = _container.EnsureContainer<Container>(uid, "MantisDaggersContainer");
        comp.InnateWeapon = Spawn("ADTMistralFists", Transform(uid).Coordinates);
        _container.Insert(comp.InnateWeapon.Value, comp.Container, force: true);
        Dirty(uid, comp);
        _appearance.SetData(uid, MistralFistsVisuals.Active, true);
        _appearance.SetData(uid, MistralFistsVisuals.Inactive, false);
    }

    private void ShutdownFists(EntityUid uid, MistralFistsComponent comp, ComponentShutdown args)
    {
        QueueDel(comp.InnateWeapon);
        _container.ShutdownContainer(comp.Container);
        _appearance.SetData(uid, MistralFistsVisuals.Active, false);
        _appearance.SetData(uid, MistralFistsVisuals.Inactive, true);
    }
    #endregion

    #region Sundowner
    private void InitShields(EntityUid uid, SundownerShieldsComponent comp, MapInitEvent args)
    {
        _action.AddAction(uid, ref comp.ActionEntity, "ActionToggleSundownerShields");
        comp.Container = _container.EnsureContainer<Container>(uid, "MantisDaggersContainer");
        comp.InnateWeapon = Spawn("ADTMistralFists", Transform(uid).Coordinates);
        _container.Insert(comp.InnateWeapon.Value, comp.Container, force: true);
        Dirty(uid, comp);
        _movementSpeed.RefreshMovementSpeedModifiers(uid);
        _appearance.SetData(uid, SundownerShieldsVisuals.Open, true);
        _appearance.SetData(uid, SundownerShieldsVisuals.Closed, false);
    }

    private void ShutdownShields(EntityUid uid, SundownerShieldsComponent comp, ComponentShutdown args)
    {
        _action.RemoveAction(uid, comp.ActionEntity);
        _movementSpeed.RefreshMovementSpeedModifiers(uid);
        QueueDel(comp.InnateWeapon);
        _container.ShutdownContainer(comp.Container);
        _appearance.SetData(uid, SundownerShieldsVisuals.Open, false);
        _appearance.SetData(uid, SundownerShieldsVisuals.Closed, false);
    }

    private void OnSundownerExplosionDown(EntityUid uid, SundownerShieldsComponent comp, ref InventoryRelayedEvent<ExplosionDownAttemptEvent> args)
    {
        args.Args.Cancelled = true;
    }

    private void OnGetExplosionResistance(EntityUid uid, SundownerShieldsComponent comp, ref GetExplosionResistanceEvent args)
    {
        if (comp.Active)
        {
            args.DamageCoefficient = 0f;
        }
        else
            args.DamageCoefficient = 0.5f;
    }

    private void OnDamage(EntityUid uid, SundownerShieldsComponent comp, ref DamageModifyEvent args)
    {
        if (TryComp<ArmorComponent>(comp.InnateWeapon, out var armor))
        {
            args.Damage = DamageSpecifier.ApplyModifierSet(args.Damage, armor.Modifiers);
        }

        if (comp.Active)
        {
            if (!args.OriginalDamage.AnyPositive() || args.OriginalDamage.GetTotal() <= 5)
                return;
            _explosion.QueueExplosion(_transform.GetMapCoordinates(uid), "Default", 2f, 1f, 0f, null, canCreateVacuum: false);
            comp.DisableTime = _timing.CurTime + TimeSpan.FromSeconds(2);
        }
    }

    private void OnRefreshMovespeed(EntityUid uid, SundownerShieldsComponent comp, RefreshMovementSpeedModifiersEvent args)
    {
        if (!comp.Active)
            args.ModifySpeed(0.8f, 0.8f);
        else
            args.ModifySpeed(0.4f, 0.4f);
    }

    private void OnToggleShields(EntityUid uid, SundownerShieldsComponent comp, ToggleSundownerShieldsEvent args)
    {
        if (args.Handled)
            return;
        args.Handled = true;

        ToggleShields(uid, comp);
    }

    private void ToggleShields(EntityUid uid, SundownerShieldsComponent comp)
    {
        comp.Active = !comp.Active;
        _appearance.SetData(uid, SundownerShieldsVisuals.Closed, comp.Active);
        _appearance.SetData(uid, SundownerShieldsVisuals.Open, !comp.Active);
        _movementSpeed.RefreshMovementSpeedModifiers(uid);
        _action.SetToggled(comp.ActionEntity, comp.Active);
        _audio.PlayEntity(comp.Sound, Filter.Pvs(uid), uid, true);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<SundownerShieldsComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.DisableTime == TimeSpan.Zero)
                continue;
            if (comp.DisableTime <= _timing.CurTime)
            {
                comp.DisableTime = TimeSpan.Zero;
                ToggleShields(uid, comp);
                _action.SetCooldown(comp.ActionEntity, TimeSpan.FromSeconds(30));
            }
        }
    }
    #endregion

    #region Muscles
    private void OnMusclesInit(EntityUid uid, GigaMusclesComponent comp, MapInitEvent args)
    {
        _action.AddAction(uid, ref comp.ActionEntity, "ActionToggleMuscles");
    }

    private void OnMusclesShutdown(EntityUid uid, GigaMusclesComponent comp, ComponentShutdown args)
    {
        _action.RemoveAction(comp.ActionEntity);
    }

    private void OnMusclesToggle(EntityUid uid, GigaMusclesComponent comp, ToggleMusclesEvent args)
    {
        if (comp.SpawnedEntity == null)
        {
            if (_inventory.TryGetSlotEntity(uid, "outerClothing", out var equipped))
                _inventory.TryUnequip(uid, "outerClothing", true);
            var muscles = Spawn("ADTClothingGigaMuscles");
            if (_inventory.TryEquip(uid, muscles, "outerClothing", force: true))
            {
                comp.SpawnedEntity = muscles;
                EnsureComp<UnremoveableComponent>(muscles);
            }

            else
                QueueDel(muscles);
        }
        else
        {
            QueueDel(comp.SpawnedEntity);
            comp.SpawnedEntity = null;
        }
        _audio.PlayEntity(comp.Sound, Filter.Pvs(uid), uid, true);
    }

    #endregion

    #region Stealth
    private void InitStealth(EntityUid uid, ToggleableStealthComponent comp, MapInitEvent args)
    {
        _action.AddAction(uid, ref comp.ActionEntity, "ActionToggleCompStealth");
    }

    private void ShutdownStealth(EntityUid uid, ToggleableStealthComponent comp, ComponentShutdown args)
    {
        _action.RemoveAction(comp.ActionEntity);
    }

    private void OnToggleStealth(EntityUid uid, ToggleableStealthComponent comp, ToggleCompStealthEvent args)
    {
        if (args.Handled)
            return;
        args.Handled = true;

        if (!comp.Toggled)
        {
            if (HasComp<StealthComponent>(uid))
                return;
            var stealth = EnsureComp<StealthComponent>(uid);
            stealth.MinVisibility = -1f;
            _stealth.SetVisibility(uid, -1f);
            Dirty(uid, stealth);
        }
        else
        {
            RemCompDeferred<StealthComponent>(uid);
        }
        comp.Toggled = !comp.Toggled;
    }
    #endregion

}

