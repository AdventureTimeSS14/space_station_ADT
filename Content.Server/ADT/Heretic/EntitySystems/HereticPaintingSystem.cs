using Content.Server.Heretic.Abilities;
using Content.Shared.Actions;
using Content.Shared.ADT.Heretic;
using Content.Shared.ADT.Heretic.Components.Side;
using Content.Shared.ADT.Heretic.Systems;
using Content.Shared.ADT.Heretic.Systems.Moon;
using Content.Shared.Damage.Systems;
using Content.Shared.Examine;
using Content.Shared.Inventory;
using Content.Shared.Jittering;
using Content.Shared.Maps;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.Speech.EntitySystems;
using Content.Shared.Station;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Timing;
using OldStatusEffectsSystem = Content.Shared.StatusEffect.StatusEffectsSystem;
using StatusEffectsSystem = Content.Shared.StatusEffectNew.StatusEffectsSystem;

namespace Content.Server.ADT.Heretic.EntitySystems;

public sealed partial class HereticPaintingSystem : EntitySystem
{
    [Dependency] private readonly SharedHereticSystem _heretic = default!;
    [Dependency] private readonly SharedHereticMoonSystem _moon = default!;
    [Dependency] private readonly HereticAbilitySystem _ability = default!;
    [Dependency] private readonly StatusEffectsSystem _statusNew = default!;
    [Dependency] private readonly OldStatusEffectsSystem _statusOld = default!;
    [Dependency] private readonly SatiationSystem _satiation = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly SharedJitteringSystem _jitter = default!;
    [Dependency] private readonly StutteringSystem _stutter = default!;
    [Dependency] private readonly DamageableSystem _damage = default!;
    [Dependency] private readonly InventorySystem _inventory = default!;
    [Dependency] private readonly SharedMapSystem _map = default!;
    [Dependency] private readonly SharedTransformSystem _xform = default!;
    [Dependency] private readonly ITileDefinitionManager _tileDef = default!;
    [Dependency] private readonly SharedUserInterfaceSystem _ui = default!;
    [Dependency] private readonly SharedStationSystem _station = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedActionsSystem _actions = default!;
    [Dependency] private readonly IGameTiming _timing = default!;

    private static readonly TimeSpan BlessingTick = TimeSpan.FromSeconds(1);

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HereticPaintingComponent, ExaminedEvent>(OnExamine);
        SubscribeLocalEvent<HereticPaintingComponent, BoundUIOpenedEvent>(OnUiOpened);
        SubscribeLocalEvent<HereticPaintingComponent, PaintingCurseSelectMessage>(OnSelect);
        SubscribeLocalEvent<HereticPaintingComponent, BoundUIClosedEvent>(OnUiClosed);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;

        var curses = EntityQueryEnumerator<HereticPaintingCurseComponent>();
        while (curses.MoveNext(out var uid, out var curse))
        {
            if (now < curse.NextTick)
                continue;

            if (now >= curse.EndTime)
            {
                RemCompDeferred<HereticPaintingCurseComponent>(uid);
                continue;
            }

            curse.NextTick = now + curse.Effects.CurseInterval;
            if (_mobState.IsAlive(uid))
                ApplyCurse(uid, curse.Kind, curse.Effects);
        }

        var blessings = EntityQueryEnumerator<HereticPaintingBlessingComponent>();
        while (blessings.MoveNext(out var uid, out var bless))
        {
            if (now < bless.NextTick)
                continue;

            if (now >= bless.EndTime)
            {
                RemCompDeferred<HereticPaintingBlessingComponent>(uid);
                continue;
            }

            bless.NextTick = now + BlessingTick;
            ReduceCooldowns((uid, bless), now);
        }
    }

    private void ReduceCooldowns(Entity<HereticPaintingBlessingComponent> ent, TimeSpan now)
    {
        foreach (var action in _actions.GetActions(ent))
        {
            if (action.Comp.Cooldown is not { } cooldown)
            {
                ent.Comp.Processed.Remove(action);
                continue;
            }

            if (ent.Comp.Processed.TryGetValue(action, out var seen) && seen == cooldown.Start)
                continue;

            ent.Comp.Processed[action] = cooldown.Start;
            var reduced = cooldown.End - ent.Comp.CooldownReduction;
            if (reduced <= now)
                _actions.ClearCooldown(action.AsNullable());
            else
                _actions.SetCooldown(action.AsNullable(), cooldown.Start, reduced);
        }
    }

    private void ApplyCurse(EntityUid victim, HereticPaintingKind kind, HereticPaintingEffects effects)
    {
        switch (kind)
        {
            case HereticPaintingKind.Weeping:
                _jitter.DoJitter(victim, effects.JitterTime, true);
                break;

            case HereticPaintingKind.Desire:
                if (TryComp<SatiationComponent>(victim, out var satiation))
                    _satiation.ModifyValue((victim, satiation), SatiationSystem.Hunger, -effects.HungerDrain);
                break;

            case HereticPaintingKind.Vines:
                _statusNew.TryAddStatusEffectDuration(victim, effects.SlowStatus, effects.SlowTime);
                break;

            case HereticPaintingKind.Beauty:
                Scratch(victim, effects);
                break;

            case HereticPaintingKind.Rust:
                RustUnder(victim, effects);
                break;
        }
    }

    private void RustUnder(EntityUid victim, HereticPaintingEffects effects)
    {
        var coords = _xform.GetMapCoordinates(victim);
        if (!_map.TryFindGridAt(coords, out var gridUid, out var grid))
            return;

        var tile = _map.GetTileRef((gridUid, grid), coords);
        if (_ability.CanRustTile((ContentTileDefinition) _tileDef[tile.Tile.TypeId]))
            _ability.MakeRustTile(gridUid, grid, tile, effects.RustTile);
    }

    private void Scratch(EntityUid ent, HereticPaintingEffects effects)
    {
        if (_inventory.TryGetSlotEntity(ent, effects.ProtectedSlot, out _))
            return;

        _jitter.DoJitter(ent, effects.ScratchJitterTime, true);
        _stutter.DoStutter(ent, effects.StutterTime, true);
        _damage.TryChangeDamage(ent, effects.ScratchDamage, true);
    }

    private void OnUiOpened(Entity<HereticPaintingComponent> ent, ref BoundUIOpenedEvent args)
    {
        if (!_heretic.IsHereticOrGhoul(args.Actor))
        {
            _ui.CloseUi(ent.Owner, PaintingCurseUiKey.Key, args.Actor);
            return;
        }

        var targets = new List<PaintingCurseTargetInfo>();
        ent.Comp.ValidTargets.Clear();

        var query = EntityQueryEnumerator<ActorComponent, MobStateComponent, MetaDataComponent>();
        while (query.MoveNext(out var uid, out _, out _, out var meta))
        {
            if (uid == args.Actor || !_mobState.IsAlive(uid) || _heretic.IsHereticOrGhoul(uid))
                continue;

            if (_station.GetOwningStation(uid) == null)
                continue;

            var netEntity = GetNetEntity(uid);
            ent.Comp.ValidTargets.Add(netEntity);
            targets.Add(new PaintingCurseTargetInfo
            {
                Entity = netEntity,
                Name = meta.EntityName,
            });
        }

        _ui.SetUiState(ent.Owner, PaintingCurseUiKey.Key, new PaintingCurseBuiState(targets));
    }

    private void OnSelect(Entity<HereticPaintingComponent> ent, ref PaintingCurseSelectMessage args)
    {
        if (!_heretic.IsHereticOrGhoul(args.Actor) || !ent.Comp.ValidTargets.Contains(args.Target))
            return;

        var victim = GetEntity(args.Target);
        if (!Exists(victim) || victim == args.Actor || !_mobState.IsAlive(victim))
            return;

        ent.Comp.ValidTargets.Clear();
        _ui.CloseUi(ent.Owner, PaintingCurseUiKey.Key);

        var now = _timing.CurTime;
        var curse = EnsureComp<HereticPaintingCurseComponent>(victim);
        curse.Kind = ent.Comp.Kind;
        curse.Effects = ent.Comp.Effects;
        curse.EndTime = now + ent.Comp.Effects.CurseDuration;
        curse.NextTick = now + ent.Comp.Effects.CurseInterval;

        _popup.PopupEntity(Loc.GetString("heretic-painting-cursed", ("target", victim)), args.Actor, args.Actor, PopupType.Medium);
        BlessHeretic(args.Actor, ent.Comp.Kind, ent.Comp.Effects);
        QueueDel(ent.Owner);
    }

    private void OnUiClosed(Entity<HereticPaintingComponent> ent, ref BoundUIClosedEvent args)
    {
        ent.Comp.ValidTargets.Clear();
    }

    private void BlessHeretic(EntityUid heretic, HereticPaintingKind kind, HereticPaintingEffects effects)
    {
        switch (kind)
        {
            case HereticPaintingKind.Weeping:
                _moon.AdjustSanity(heretic, effects.SanityGain);
                _statusOld.TryRemoveStatusEffect(heretic, effects.JitterOldStatus);
                break;

            case HereticPaintingKind.Desire:
                if (TryComp<SatiationComponent>(heretic, out var satiation))
                    _satiation.ModifyValue((heretic, satiation), SatiationSystem.Hunger, effects.HungerGain);
                break;

            case HereticPaintingKind.Vines:
                _statusNew.TryRemoveStatusEffect(heretic, effects.SlowStatus);
                _statusNew.TryAddStatusEffectDuration(heretic, effects.SpeedStatus, effects.SpeedTime);
                break;

            case HereticPaintingKind.Beauty:
                var bless = EnsureComp<HereticPaintingBlessingComponent>(heretic);
                bless.CooldownReduction = effects.CooldownReduction;
                bless.EndTime = _timing.CurTime + effects.BlessDuration;
                bless.Processed.Clear();
                break;

            case HereticPaintingKind.Rust:
                _statusNew.TryRemoveStatusEffect(heretic, effects.SlowStatus);
                _statusOld.TryRemoveStatusEffect(heretic, effects.JitterOldStatus);
                break;
        }
    }

    private void OnExamine(Entity<HereticPaintingComponent> ent, ref ExaminedEvent args)
    {
        var isHeretic = _heretic.IsHereticOrGhoul(args.Examiner);
        args.PushMarkup(Loc.GetString(isHeretic ? ent.Comp.HereticExamine : ent.Comp.HeathenExamine));

        if (isHeretic)
            args.PushMarkup(Loc.GetString("heretic-painting-choose"));
    }
}
