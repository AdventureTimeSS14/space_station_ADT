using System.Numerics;
using Content.Server.ADT.Shadowling;
using Content.Server.Examine;
using Content.Shared.ADT.NightVision;
using Content.Shared.ADT.Shadowling;
using Content.Shared.ADT.ZombieJump;
using Content.Shared.ADT.Zombies;
using Content.Shared.Ensnaring;
using Content.Shared.Humanoid;
using Content.Shared.Maps;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Overlays;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Melee;
using Content.Shared.Zombies;
using Robust.Server.GameObjects;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.Zombies;

public sealed partial class ZombieSystem
{
    [Dependency] private ADTShadowlingAbilitySystem _shadowling = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private ExamineSystem _examine = default!;
    [Dependency] private MovementModStatusSystem _movementMod = default!;
    [Dependency] private SharedEnsnareableSystem _ensnareable = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedNightVisionSystem _nightVision = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;
    [Dependency] private ThrowingSystem _throwing = default!;
    [Dependency] private TileSystem _tile = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private void InitializeClasses()
    {
        SubscribeLocalEvent<ZombieComponent, ADTZombieClassMenuEvent>(OnClassMenu);
        SubscribeLocalEvent<ZombieComponent, ADTZombieClassSelectedMessage>(OnClassSelected);
        SubscribeLocalEvent<ZombieComponent, ADTZombieStompActionEvent>(OnStomp);
        SubscribeLocalEvent<ZombieComponent, ADTZombieHowlActionEvent>(OnHowl);
        SubscribeLocalEvent<ZombieComponent, ADTShadowlingVeilEvent>(OnVeil);
    }

    private void GrantClassMenu(Entity<ZombieComponent> ent)
    {
        if (!HasComp<HumanoidProfileComponent>(ent))
            return;

        ent.Comp.CanChooseClass = true;
        var ui = EnsureComp<UserInterfaceComponent>(ent);
        _ui.SetUi((ent.Owner, ui), ADTZombieClassUiKey.Key, new InterfaceData(ent.Comp.ClassInterface));
        AddClassAction(ent, ent.Comp.ClassAction);
    }

    private void GrantNightVision(Entity<ZombieComponent> ent)
    {
        if (HasComp<OverlayNightVisionComponent>(ent))
            return;

        _nightVision.DisableDevices(ent);

        var vision = EnsureComp<NightVisionComponent>(ent);
        _nightVision.SetVision((ent.Owner, vision), ent.Comp.NightVisionShader, ent.Comp.NightVisionEffect, ent.Comp.NightVisionTint, true, true);
        _nightVision.SetToggleAction((ent.Owner, vision), ent.Comp.NightVisionAction);
        _nightVision.SetActive((ent.Owner, vision), true);
    }

    private void AddClassAction(Entity<ZombieComponent> ent, EntProtoId action)
    {
        if (_actions.AddAction(ent.Owner, action) is { } uid)
            ent.Comp.ClassActionEntities.Add(uid);
    }

    private void ClearClassActions(ZombieComponent zombie)
    {
        foreach (var action in zombie.ClassActionEntities)
        {
            QueueDel(action);
        }

        zombie.ClassActionEntities.Clear();
    }

    private void OnClassMenu(Entity<ZombieComponent> ent, ref ADTZombieClassMenuEvent args)
    {
        if (args.Handled || !ent.Comp.CanChooseClass || ent.Comp.Class != null)
            return;

        args.Handled = _ui.TryToggleUi(ent.Owner, ADTZombieClassUiKey.Key, ent.Owner);
    }

    private void OnClassSelected(Entity<ZombieComponent> ent, ref ADTZombieClassSelectedMessage args)
    {
        if (args.Actor != ent.Owner || !ent.Comp.CanChooseClass || ent.Comp.Class != null || !ProtoMan.TryIndex(args.Class, out var zombieClass))
            return;

        ApplyClass(ent, zombieClass);
    }

    private void ApplyClass(Entity<ZombieComponent> ent, ADTZombieClassPrototype zombieClass)
    {
        ent.Comp.Class = zombieClass.ID;
        ClearClassActions(ent.Comp);

        _damageable.SetDamageModifierSetId(ent.Owner, zombieClass.ModifierSet);
        ent.Comp.PassiveHealing *= zombieClass.HealingModifier;
        ent.Comp.BaseZombieInfectionChance *= zombieClass.InfectionModifier;

        if (TryComp<MeleeWeaponComponent>(ent, out var melee))
        {
            melee.Damage = ent.Comp.DamageOnBite * zombieClass.DamageModifier + zombieClass.BonusDamage;
            Dirty(ent, melee);
        }

        RemComp<ZombieJumpComponent>(ent);
        EntityManager.AddComponents(ent, zombieClass.Components);
        ScaleSpeed(ent, zombieClass.SpeedModifier);

        foreach (var action in zombieClass.Actions)
        {
            AddClassAction(ent, action);
        }
    }

    private void ApplyClassBite(EntityUid target, ZombieComponent zombie)
    {
        if (!ProtoMan.TryIndex(zombie.Class, out var zombieClass) || zombieClass.BiteStatusEffect is not { } effect)
            return;

        _statusEffects.TryUpdateStatusEffectDuration(target, effect, zombieClass.BiteStatusDuration);
    }

    private void OnHowl(Entity<ZombieComponent> ent, ref ADTZombieHowlActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        _audio.PlayPvs(args.Sound, ent);
        _popup.PopupEntity(Loc.GetString("adt-zombie-howl"), ent, PopupType.MediumCaution);

        foreach (var zombie in _lookup.GetEntitiesInRange<ZombieComponent>(Transform(ent).Coordinates, args.Range))
        {
            if (!_mobState.IsAlive(zombie))
                continue;

            _movementMod.TryUpdateMovementSpeedModDuration(zombie, args.StatusEffect, args.Duration, args.SpeedModifier);
        }
    }

    private void OnVeil(Entity<ZombieComponent> ent, ref ADTShadowlingVeilEvent args)
    {
        if (!args.Handled)
            args.Handled = _shadowling.TryVeil(ent, args.Action);
    }

    private void OnStomp(Entity<ZombieComponent> ent, ref ADTZombieStompActionEvent args)
    {
        if (args.Handled || _ensnareable.IsEnsnared(ent.Owner))
            return;

        args.Handled = true;

        var xform = Transform(ent);
        var origin = _transform.GetWorldPosition(xform);

        _audio.PlayPvs(args.Sound, ent);
        if (args.Effect is { } effect)
            Spawn(effect, xform.Coordinates);

        BreakFloor(xform, origin, args);

        foreach (var target in _lookup.GetEntitiesInRange<MobStateComponent>(xform.Coordinates, args.Range))
        {
            if (target.Owner == ent.Owner || HasComp<ZombieComponent>(target))
                continue;

            if (!_examine.InRangeUnOccluded(ent.Owner, target.Owner, args.Range))
                continue;

            var direction = _transform.GetWorldPosition(target.Owner) - origin;
            if (direction != Vector2.Zero)
                _throwing.TryThrow(target.Owner, direction.Normalized() * args.ThrowDistance, args.ThrowSpeed, ent.Owner);

            _stun.TryKnockdown(target.Owner, args.Knockdown, force: true);
        }
    }

    private void BreakFloor(TransformComponent xform, Vector2 origin, ADTZombieStompActionEvent args)
    {
        if (xform.GridUid is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
            return;

        foreach (var tile in _map.GetTilesIntersecting(gridUid, grid, new Circle(origin, args.Range)))
        {
            var distance = (_map.GridTileToWorldPos(gridUid, grid, tile.GridIndices) - origin).Length();
            if (_random.Prob(Math.Clamp(1f - distance * args.FloorBreakFalloff, 0f, 1f)))
                _tile.PryTile(tile);
        }
    }
}
