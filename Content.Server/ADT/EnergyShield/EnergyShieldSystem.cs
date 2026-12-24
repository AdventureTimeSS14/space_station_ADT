using System.Numerics;
using Content.Server.Popups;
using Content.Shared.ADT.EMP;
using Content.Shared.ADT.EnergyShield;
using Content.Shared.ADT.ModSuits;
using Content.Shared.Clothing;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Emp;
using Content.Shared.Inventory;
using Content.Shared.Popups;
using Content.Shared.Projectiles;
using Robust.Server.Audio;
using Robust.Shared.Map;
using Robust.Shared.Timing;

namespace Content.Server.ADT.EnergyShield;

public sealed partial class EnergyShieldSystem : EntitySystem
{
    [Dependency] private readonly AudioSystem _audio = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly InventorySystem _inventory = default!;
    [Dependency] private readonly PopupSystem _popup = default!;
    [Dependency] private readonly SharedEmpSystem _emp = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<EnergyShieldComponent, ComponentStartup>(OnShieldStartup);
        SubscribeLocalEvent<EnergyShieldComponent, ComponentShutdown>(OnShieldShutdown);
        SubscribeLocalEvent<EnergyShieldComponent, ClothingGotEquippedEvent>(OnShieldEquipped);
        SubscribeLocalEvent<EnergyShieldComponent, ClothingGotUnequippedEvent>(OnShieldUnequipped);
        SubscribeLocalEvent<EnergyShieldComponent, InventoryRelayedEvent<DamageModifyEvent>>(OnDamageModify);
        SubscribeLocalEvent<EnergyShieldComponent, InventoryRelayedEvent<ProjectileReflectAttemptEvent>>(OnProjectileReflectAttempt);
        SubscribeLocalEvent<EnergyShieldComponent, EmpPulseEvent>(OnEmpPulse);
        SubscribeLocalEvent<EmpOnCollideComponent, ProjectileHitEvent>(OnEmpProjectileHit);
    }

    private void OnShieldStartup(Entity<EnergyShieldComponent> ent, ref ComponentStartup args)
    {
        if (TryComp<ModSuitComponent>(ent.Owner, out var modSuit))
        {
            foreach (var moduleUid in modSuit.ModuleContainer.ContainedEntities)
            {
                if (!TryComp<EnergyShieldModuleComponent>(moduleUid, out var module))
                    continue;

                if (module.NextRechargeTime is { } nextRecharge)
                {
                    if (_timing.CurTime >= nextRecharge)
                    {
                        ent.Comp.Health = ent.Comp.MaxHealth;
                        ent.Comp.NextRechargeTime = null;
                    }
                    else
                    {
                        ent.Comp.Health = module.Health ?? 0f;
                        ent.Comp.NextRechargeTime = nextRecharge;
                    }
                }
                else if (module.Health is { } savedHealth)
                {
                    ent.Comp.Health = Math.Clamp(savedHealth, 0f, ent.Comp.MaxHealth);
                    ent.Comp.NextRechargeTime = null;
                }

                break;
            }
        }

        RefreshShield(ent.Owner, ent.Comp);
    }

    private void OnShieldShutdown(Entity<EnergyShieldComponent> ent, ref ComponentShutdown args)
    {
        if (TryComp<ModSuitComponent>(ent.Owner, out var modSuit))
        {
            foreach (var moduleUid in modSuit.ModuleContainer.ContainedEntities)
            {
                if (TerminatingOrDeleted(moduleUid) || !TryComp<EnergyShieldModuleComponent>(moduleUid, out var module))
                    continue;

                module.Health = ent.Comp.Health;
                module.NextRechargeTime = ent.Comp.NextRechargeTime;
                break;
            }
        }

        RemoveBubble(ent.Comp, clearWearer: true);
    }

    private void OnShieldEquipped(Entity<EnergyShieldComponent> ent, ref ClothingGotEquippedEvent args)
    {
        ent.Comp.Wearer = args.Wearer;
        RefreshShield(ent.Owner, ent.Comp);
    }

    private void OnShieldUnequipped(Entity<EnergyShieldComponent> ent, ref ClothingGotUnequippedEvent args)
    {
        RemoveBubble(ent.Comp, clearWearer: true);
    }

    private void OnDamageModify(Entity<EnergyShieldComponent> ent, ref InventoryRelayedEvent<DamageModifyEvent> args)
    {
        var damage = args.Args.Damage;

        if (damage.Empty || !damage.AnyPositive() || args.Args.Origin == null)
            return;

        if (!TryGetWearer(ent.Owner, ent.Comp, out var wearer))
            return;

        if (!TryBlockHit(ent, wearer))
            return;

        var filtered = new DamageSpecifier();
        foreach (var (type, value) in damage.DamageDict)
        {
            if (value < 0)
                filtered.DamageDict[type] = value;
        }

        args.Args.Damage = filtered;
    }

    private void OnProjectileReflectAttempt(Entity<EnergyShieldComponent> ent, ref InventoryRelayedEvent<ProjectileReflectAttemptEvent> args)
    {
        if (args.Args.Cancelled || args.Args.Component.Shooter != null)
            return;

        if (args.Args.Component.Damage.Empty || !args.Args.Component.Damage.AnyPositive())
            return;

        if (!TryGetWearer(ent.Owner, ent.Comp, out var wearer))
            return;

        if (!TryBlockHit(ent, wearer))
            return;

        if (TryComp<EmpOnCollideComponent>(args.Args.ProjUid, out var empOnCollide))
            _emp.TryEmpEffects(ent.Owner, empOnCollide.EnergyConsumption, TimeSpan.FromSeconds(empOnCollide.DisableDuration));

        args.Args.Component.ProjectileSpent = true;
        QueueDel(args.Args.ProjUid);
        args.Args.Cancelled = true;
    }

    private void OnEmpProjectileHit(Entity<EmpOnCollideComponent> ent, ref ProjectileHitEvent args)
    {
        if (!_inventory.TryGetContainerSlotEnumerator(args.Target, out var enumerator, SlotFlags.WITHOUT_POCKET))
            return;

        var duration = TimeSpan.FromSeconds(ent.Comp.DisableDuration);
        while (enumerator.NextItem(out var item))
        {
            if (HasComp<EnergyShieldComponent>(item))
                _emp.TryEmpEffects(item, ent.Comp.EnergyConsumption, duration, args.Shooter);
        }
    }

    private void OnEmpPulse(Entity<EnergyShieldComponent> ent, ref EmpPulseEvent args)
    {
        var current = ent.Comp.Health ?? ent.Comp.MaxHealth;
        var wasActive = current > 0f;

        ent.Comp.Health = 0f;

        var disableUntil = _timing.CurTime + ent.Comp.EmpDisableTime;
        if (ent.Comp.NextRechargeTime == null || disableUntil > ent.Comp.NextRechargeTime.Value)
            ent.Comp.NextRechargeTime = disableUntil;

        RemoveBubble(ent.Comp);
        args.Affected = true;

        if (wasActive && TryGetWearer(ent.Owner, ent.Comp, out var wearer))
        {
            SpawnAtPosition(ent.Comp.SparksPrototype, Transform(wearer).Coordinates);
            _audio.PlayPvs(ent.Comp.BlockSound, wearer);
            _popup.PopupEntity(Loc.GetString("modsuit-energy-shield-overload"), wearer, wearer, PopupType.MediumCaution);
        }
    }

    private bool TryBlockHit(Entity<EnergyShieldComponent> ent, EntityUid wearer)
    {
        var current = ent.Comp.Health ?? ent.Comp.MaxHealth;
        if (current <= 0f)
            return false;

        var health = Math.Max(0f, current - ent.Comp.DamagePerBlock);
        ent.Comp.Health = health;

        SpawnAtPosition(ent.Comp.SparksPrototype, Transform(wearer).Coordinates);
        _audio.PlayPvs(ent.Comp.BlockSound, wearer);

        if (health <= 0f)
        {
            ent.Comp.NextRechargeTime = _timing.CurTime + ent.Comp.RechargeTime;
            RemoveBubble(ent.Comp);
            _popup.PopupEntity(Loc.GetString("modsuit-energy-shield-overload"), wearer, wearer, PopupType.MediumCaution);
        }

        return true;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = _timing.CurTime;
        var query = EntityQueryEnumerator<EnergyShieldComponent>();

        while (query.MoveNext(out var uid, out var shield))
        {
            if (shield.NextRechargeTime is not { } nextRecharge)
                continue;

            if (curTime < nextRecharge)
                continue;

            shield.Health = shield.MaxHealth;
            shield.NextRechargeTime = null;

            RefreshShield(uid, shield);

            if (TryGetWearer(uid, shield, out var wearer))
                _popup.PopupEntity(Loc.GetString("modsuit-energy-shield-recharged"), wearer, wearer);
        }
    }

    private void RefreshShield(EntityUid uid, EnergyShieldComponent shield)
    {
        if (!TryGetWearer(uid, shield, out var wearer))
        {
            RemoveBubble(shield);
            return;
        }

        var health = Math.Clamp(shield.Health ?? shield.MaxHealth, 0f, shield.MaxHealth);
        if (health <= 0f)
        {
            RemoveBubble(shield);
            return;
        }

        EnsureBubble(shield, wearer);
    }

    private bool TryGetWearer(EntityUid uid, EnergyShieldComponent shield, out EntityUid wearer)
    {
        if (TryComp<ModSuitComponent>(uid, out var suit))
        {
            if (suit.TempUser is { } modWearer && Exists(modWearer))
            {
                wearer = modWearer;
                return true;
            }

            wearer = default;
            return false;
        }

        if (shield.Wearer is { } clothingWearer && Exists(clothingWearer))
        {
            wearer = clothingWearer;
            return true;
        }

        wearer = default;
        return false;
    }

    private void EnsureBubble(EnergyShieldComponent shield, EntityUid wearer)
    {
        if (shield.Bubble is { } bubble && !TerminatingOrDeleted(bubble))
        {
            if (Transform(bubble).ParentUid == wearer)
                return;

            _transform.SetParent(bubble, wearer);
            _transform.SetLocalRotation(bubble, Angle.Zero);
            return;
        }

        shield.Bubble = SpawnAttachedTo(shield.BubblePrototype, new EntityCoordinates(wearer, Vector2.Zero));
    }

    private void RemoveBubble(EnergyShieldComponent shield, bool clearWearer = false)
    {
        if (shield.Bubble is { } bubble && !TerminatingOrDeleted(bubble))
            QueueDel(bubble);

        shield.Bubble = null;
        if (clearWearer)
            shield.Wearer = null;
    }
}
