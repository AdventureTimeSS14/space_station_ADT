using System.Linq;
using Content.Shared.ADT.Chaplain.Components;
using Content.Shared.ADT.Cult;
using Content.Shared.CombatMode;
using Content.Shared.DoAfter;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Maps;
using Content.Shared.Popups;
using Content.Shared.Wall;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Map;

namespace Content.Server.ADT.Cult;

public sealed partial class ADTCultSystem
{
    [Dependency] private SharedCombatModeSystem _combat = default!;
    [Dependency] private SharedPointLightSystem _pointLight = default!;

    private void InitializeChaplain()
    {
        SubscribeLocalEvent<ADTCultPurgerComponent, AfterInteractEvent>(OnPurgerInteract);
        SubscribeLocalEvent<ADTCultPurgerComponent, ADTCultPurgeDoAfterEvent>(OnPurged);
        SubscribeLocalEvent<ADTCultPurgerComponent, MeleeHitEvent>(OnPurgerMelee);
    }

    private void OnPurgerMelee(Entity<ADTCultPurgerComponent> ent, ref MeleeHitEvent args)
    {
        if (!args.IsHit || !IsCultist(args.User))
            return;

        Damage(args.User, 0, ent.Comp.HereticDamage, ent);
        Stun.TryKnockdown(args.User, TimeSpan.FromSeconds(3));
        Popup.PopupEntity(Loc.GetString("adt-cult-holy-weapon-reject"), args.User, args.User, PopupType.LargeCaution);
    }

    private void OnPurgerInteract(Entity<ADTCultPurgerComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || !HasComp<ChaplainComponent>(args.User) || _combat.IsInCombatMode(args.User))
            return;

        if (args.Target is { } target && HasComp<HumanoidProfileComponent>(target))
        {
            if (target == args.User || !_mobState.IsAlive(target) && !_mobState.IsCritical(target))
                return;

            args.Handled = _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, args.User, ent.Comp.PurgeTime, new ADTCultPurgeDoAfterEvent(), ent, target, ent)
            {
                BreakOnMove = true,
                BreakOnDamage = true,
                NeedHand = true,
            });

            if (args.Handled)
                Popup.PopupEntity(Loc.GetString("adt-cult-purge-start", ("name", target)), args.User, PopupType.Medium);

            return;
        }

        args.Handled = TryClean(ent, args.User, args.Target, args.ClickLocation);
    }

    private void OnPurged(Entity<ADTCultPurgerComponent> ent, ref ADTCultPurgeDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } target)
            return;

        args.Handled = true;

        if (!Deconvert(target))
        {
            Damage(args.User, 0, ent.Comp.MistakeBurn, ent, true);
            Popup.PopupEntity(Loc.GetString("adt-cult-purge-mistake"), args.User, args.User, PopupType.LargeCaution);
            return;
        }

        _audio.PlayPvs(ent.Comp.Sound, target);
        Stun.TryUpdateParalyzeDuration(target, ent.Comp.PurgeParalyze);
        Popup.PopupEntity(Loc.GetString("adt-cult-purge-done", ("name", target)), target, PopupType.LargeCaution);
    }

    private bool TryClean(Entity<ADTCultPurgerComponent> ent, EntityUid user, EntityUid? target, EntityCoordinates coordinates)
    {
        if (!TryGetCult(out var cult))
            return false;

        var isRune = HasComp<ADTCultRuneComponent>(target);
        var isWall = target != null && MetaData(target.Value).EntityPrototype?.ID is { } id && cult.Comp.Walls.Contains(id);
        var tile = target == null ? _turf.GetTileRef(coordinates) : null;
        var isFloor = tile != null && cult.Comp.Floors.Contains(_turf.GetContentTileDefinition(tile.Value).ID);

        if (!isRune && !isWall && !isFloor)
            return false;

        if (_timing.CurTime < ent.Comp.NextClean)
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-clean-cooldown"), user, user);
            return true;
        }

        if (!isRune && IsTerritory(cult, target is { } wallTarget ? Transform(wallTarget).Coordinates : coordinates))
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-clean-territory"), user, user);
            return true;
        }

        ent.Comp.NextClean = _timing.CurTime + ent.Comp.CleanCooldown;
        _audio.PlayPvs(ent.Comp.Sound, user);

        if (isRune)
        {
            QueueDel(target);
            Popup.PopupEntity(Loc.GetString("adt-cult-clean-rune"), user, user);
            return true;
        }

        if (tile != null)
        {
            _tile.ReplaceTile(tile.Value, (ContentTileDefinition) _tileDefs[ent.Comp.FallbackFloor]);
            return true;
        }

        if (target is not { } wall)
            return true;

        var original = CompOrNull<ADTCultConvertedComponent>(wall)?.Original ?? ent.Comp.FallbackWall;
        var wallCoordinates = Transform(wall).Coordinates;
        Del(wall);
        Spawn(original, wallCoordinates);
        return true;
    }

    private void UpdateChaplain()
    {
        var query = EntityQueryEnumerator<ADTCultPurgerComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var purger, out var xform))
        {
            if (_timing.CurTime < purger.NextSense)
                continue;

            purger.NextSense = _timing.CurTime + purger.SenseInterval;
            var sensing = HasComp<ChaplainComponent>(xform.ParentUid) && SensesCult(uid, purger.SenseRange);

            if (sensing == purger.Sensing)
                continue;

            purger.Sensing = sensing;

            if (purger.Glow)
                _pointLight.SetEnabled(uid, sensing);

            if (sensing)
                Popup.PopupEntity(Loc.GetString("adt-cult-sense"), xform.ParentUid, xform.ParentUid, PopupType.Medium);
        }
    }

    private bool SensesCult(EntityUid uid, float range)
    {
        var coordinates = _transform.GetMoverCoordinates(uid);
        return _lookup.GetEntitiesInRange<ADTCultistComponent>(coordinates, range).Any(cultist => !HasComp<ADTCultEminenceComponent>(cultist))
            || _lookup.GetEntitiesInRange<ADTCultRuneComponent>(coordinates, range).Count > 0
            || _lookup.GetEntitiesInRange<ADTCultHardStructureComponent>(coordinates, range).Count > 0;
    }

    public bool TryHolyWaterPurge(EntityUid uid, string protectingAspect)
    {
        if (!IsCultist(uid) || TryGetCult(out var cult) && cult.Comp.Aspects.ContainsKey(protectingAspect))
            return false;

        return Deconvert(uid);
    }

    public bool IsAspectActive(string aspect)
    {
        return TryGetCult(out var cult) && cult.Comp.Aspects.ContainsKey(aspect);
    }
}
