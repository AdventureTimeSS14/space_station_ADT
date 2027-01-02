using System.Linq;
using System.Numerics;
using Content.Shared.ADT.Cult;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.Ghost.Components;
using Content.Shared.Hands;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Maps;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Content.Shared.StepTrigger.Systems;
using Content.Shared.Verbs;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server.ADT.Cult;

public sealed partial class ADTCultSystem
{
    [Dependency] private ITileDefinitionManager _tileDefs = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private StatusEffectsSystem _status = default!;
    [Dependency] private TileSystem _tile = default!;

    private const string GrindOption = "grind";

    private void InitializeTome()
    {
        SubscribeLocalEvent<ADTCultTomeComponent, UseInHandEvent>(OnTomeUse);
        SubscribeLocalEvent<ADTCultTomeComponent, ExaminedEvent>(OnTomeExamined);
        SubscribeLocalEvent<ADTCultTomeComponent, GetVerbsEvent<Verb>>(OnTomeVerbs);
        SubscribeLocalEvent<ADTCultTomeComponent, GetUsedEntityEvent>(OnTomeGetUsed);
        SubscribeLocalEvent<ADTCultTomeComponent, AfterInteractEvent>(OnTomeInteract);
        SubscribeLocalEvent<ADTCultTomeComponent, GotEquippedHandEvent>(OnTomeEquipped);
        SubscribeLocalEvent<ADTCultPlacementComponent, GotUnequippedHandEvent>(OnPlacementUnequipped);
        SubscribeNetworkEvent<ADTCultPlaceBuildingEvent>(OnPlaceBuilding);
        SubscribeLocalEvent<ADTCultTomeRejectEvent>(OnTomeRejected);
        SubscribeLocalEvent<ADTCultTomeComponent, StepTriggerAttemptEvent>(OnTomeStepAttempt);
        SubscribeLocalEvent<ADTCultTomeComponent, StepTriggeredOnEvent>(OnTomeStep);
        SubscribeLocalEvent<ADTCultTomeComponent, ADTCultRadialSelectMessage>(OnTomeSelected);
        SubscribeLocalEvent<ADTCultTomeComponent, ADTCultDismantleDoAfterEvent>(OnDismantle);
        SubscribeLocalEvent<ADTCultMemberDataComponent, ADTCultRadialSelectMessage>(OnMemorizeSelected);
        SubscribeLocalEvent<ADTCultMemberDataComponent, ADTCultScribeDoAfterEvent>(OnScribed);
        SubscribeLocalEvent<ADTCultMemberDataComponent, ADTCultMemorizeRuneEvent>(OnMemorize);
        SubscribeLocalEvent<ADTCultMemberDataComponent, ADTCultScribeMemorizedEvent>(OnScribeMemorized);
    }

    public void OpenRadial(EntityUid owner, EntityUid user, List<ADTCultRadialOption> options)
    {
        EnsureComp<UserInterfaceComponent>(owner);

        if (!_ui.HasUi(owner, ADTCultRadialUiKey.Key))
            _ui.SetUi(owner, ADTCultRadialUiKey.Key, new InterfaceData("ADTCultRadialBoundUserInterface"));

        _ui.SetUiState(owner, ADTCultRadialUiKey.Key, new ADTCultRadialState(options));
        _ui.TryOpenUi(owner, ADTCultRadialUiKey.Key, user);
    }

    private IEnumerable<ADTCultProductPrototype> GetProducts(ADTCultProductCategory category)
    {
        return ProtoMan.EnumeratePrototypes<ADTCultProductPrototype>()
            .Where(product => product.Category == category)
            .OrderBy(product => product.Order);
    }

    private ADTCultRadialOption GetProductOption(ADTCultProductPrototype product, float multiplier = 1f)
    {
        return new ADTCultRadialOption(product.ID,
            GetCostText(Loc.GetString(product.Name), product.Favor * multiplier, product.Piety * multiplier),
            product.Icon);
    }

    private string GetCostText(string name, float favor, float piety)
    {
        if (favor > 0 && piety > 0)
            return Loc.GetString("adt-cult-cost-both", ("name", name), ("favor", (int) favor), ("piety", (int) piety));

        if (favor > 0)
            return Loc.GetString("adt-cult-cost-favor", ("name", name), ("favor", (int) favor));

        if (piety > 0)
            return Loc.GetString("adt-cult-cost-piety", ("name", name), ("piety", (int) piety));

        return name;
    }

    private void OnTomeUse(Entity<ADTCultTomeComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        if (!IsCultist(args.User))
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-tome-unreadable"), args.User, args.User);
            return;
        }

        RemComp<ADTCultPlacementComponent>(ent);
        OpenTome(ent, args.User);
    }

    private void OnTomeEquipped(Entity<ADTCultTomeComponent> ent, ref GotEquippedHandEvent args)
    {
        if (ent.Comp.HereticBurn <= 0 || IsCultist(args.User))
            return;

        Damage(args.User, 0, ent.Comp.HereticBurn, ent);
        _status.TryAddStatusEffectDuration(args.User, ent.Comp.HereticEffect, ent.Comp.HereticEffectTime);
        Popup.PopupEntity(Loc.GetString("adt-cult-tome-burn"), args.User, args.User, PopupType.MediumCaution);
        QueueLocalEvent(new ADTCultTomeRejectEvent(ent, args.User));
    }

    private void OnTomeRejected(ADTCultTomeRejectEvent args)
    {
        if (!TerminatingOrDeleted(args.Tome) && !TerminatingOrDeleted(args.User))
            _hands.TryDrop(args.User, args.Tome, checkActionBlocker: false);
    }

    private void OnTomeStepAttempt(Entity<ADTCultTomeComponent> ent, ref StepTriggerAttemptEvent args)
    {
        args.Continue |= ent.Comp.HereticBurn > 0 && !IsCultist(args.Tripper) && HasComp<HumanoidProfileComponent>(args.Tripper);
    }

    private void OnTomeStep(Entity<ADTCultTomeComponent> ent, ref StepTriggeredOnEvent args)
    {
        Damage(args.Tripper, 0, ent.Comp.HereticBurn, ent);
        Popup.PopupEntity(Loc.GetString("adt-cult-tome-step"), args.Tripper, args.Tripper, PopupType.MediumCaution);
    }

    public void OpenTome(Entity<ADTCultTomeComponent> ent, EntityUid user)
    {
        var runes = GetProducts(ADTCultProductCategory.Rune).Select(product => GetProductOption(product, ent.Comp.CostMultiplier)).ToList();
        var buildings = GetProducts(ADTCultProductCategory.Building).Select(product => GetProductOption(product, ent.Comp.CostMultiplier)).ToList();

        buildings.Insert(0, new ADTCultRadialOption(GrindOption,
            Loc.GetString(ent.Comp.Dismantling ? "adt-cult-tome-grind-off" : "adt-cult-tome-grind-on"),
            new SpriteSpecifier.Rsi(new ResPath("/Textures/ADT/Cult/aspects.rsi"), "grind")));

        OpenRadial(ent, user, new List<ADTCultRadialOption>
        {
            new("runes", Loc.GetString("adt-cult-tome-runes"), runes[0].Icon, runes),
            new("buildings", Loc.GetString("adt-cult-tome-buildings"), buildings[1].Icon, buildings),
        });
    }

    private void OnTomeExamined(Entity<ADTCultTomeComponent> ent, ref ExaminedEvent args)
    {
        if (!IsCultist(args.Examiner) && !HasComp<GhostComponent>(args.Examiner) || !TryGetCult(out var cult))
            return;

        using (args.PushGroup(nameof(ADTCultTomeComponent)))
        {
            args.PushMarkup(Loc.GetString("adt-cult-tome-examine-resources", ("favor", (int) cult.Comp.Favor), ("piety", (int) cult.Comp.Piety)));
            args.PushMarkup(Loc.GetString("adt-cult-tome-examine-members", ("count", GetMembers().Count(member => !_mobState.IsDead(member)))));
            args.PushMarkup(Loc.GetString("adt-cult-tome-examine-runes", ("count", CountRunes(cult, args.Examiner)), ("max", cult.Comp.MaxRunes)));

            if (ent.Comp.Dismantling)
                args.PushMarkup(Loc.GetString("adt-cult-tome-examine-grind"));
        }
    }

    private void OnTomeVerbs(Entity<ADTCultTomeComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess || !args.CanInteract || !IsCultist(args.User))
            return;

        var user = args.User;
        args.Verbs.Add(new Verb
        {
            Text = Loc.GetString("adt-cult-tome-delete-runes"),
            Icon = new SpriteSpecifier.Rsi(new ResPath("/Textures/ADT/Cult/actions.rsi"), "del_runes"),
            Act = () => DeleteRunes(user),
        });
    }

    private int CountRunes(Entity<ADTCultRuleComponent> cult, EntityUid user)
    {
        if (!TryComp<ActorComponent>(user, out var actor))
            return 0;

        return cult.Comp.Runes.Count(rune => TryComp<ADTCultRuneComponent>(rune, out var comp) && comp.Owner == actor.PlayerSession.UserId);
    }

    public void DeleteRunes(EntityUid user)
    {
        if (!TryGetCult(out var cult) || !TryComp<ActorComponent>(user, out var actor))
            return;

        foreach (var rune in cult.Comp.Runes.ToList())
        {
            if (TryComp<ADTCultRuneComponent>(rune, out var comp) && comp.Owner == actor.PlayerSession.UserId)
                QueueDel(rune);
        }

        Popup.PopupEntity(Loc.GetString("adt-cult-tome-runes-deleted"), user, user);
    }

    private void OnTomeSelected(Entity<ADTCultTomeComponent> ent, ref ADTCultRadialSelectMessage args)
    {
        if (!IsCultist(args.Actor) || _mobState.IsIncapacitated(args.Actor))
            return;

        _ui.CloseUi(ent.Owner, ADTCultRadialUiKey.Key, args.Actor);

        if (args.Id == GrindOption)
        {
            ent.Comp.Dismantling = !ent.Comp.Dismantling;
            Popup.PopupEntity(Loc.GetString(ent.Comp.Dismantling ? "adt-cult-tome-grind-enabled" : "adt-cult-tome-grind-disabled"), args.Actor, args.Actor);
            return;
        }

        if (args.Id.StartsWith(ReactionPrefix))
        {
            React(ent, args.Id[ReactionPrefix.Length..], args.Actor);
            return;
        }

        if (!ProtoMan.TryIndex<ADTCultProductPrototype>(args.Id, out var product))
            return;

        switch (product.Category)
        {
            case ADTCultProductCategory.Rune:
                TryStartScribe(ent, args.Actor, product);
                break;
            case ADTCultProductCategory.Building:
                SelectBuilding(ent, args.Actor, product);
                break;
        }
    }

    private bool CanScribe(EntityUid user, out Entity<ADTCultRuleComponent> cult)
    {
        if (!TryGetCult(out cult) || _turf.GetTileRef(Transform(user).Coordinates) is not { } tile || _turf.IsSpace(tile))
            return false;

        if (CountRunes(cult, user) < cult.Comp.MaxRunes)
            return true;

        Popup.PopupEntity(Loc.GetString("adt-cult-rune-limit"), user, user, PopupType.MediumCaution);
        return false;
    }

    private void TryStartScribe(Entity<ADTCultTomeComponent> ent, EntityUid user, ADTCultProductPrototype product)
    {
        var data = EnsureComp<ADTCultMemberDataComponent>(user);

        if (data.NextRune > _timing.CurTime)
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-rune-cooldown", ("seconds", (int) (data.NextRune - _timing.CurTime).TotalSeconds + 1)), user, user);
            return;
        }

        if (!CanScribe(user, out var cult))
            return;

        if (!CheckCosts(cult, product.Favor * ent.Comp.CostMultiplier, product.Piety * ent.Comp.CostMultiplier, user))
            return;

        var doAfter = new DoAfterArgs(EntityManager, user, ent.Comp.ScribeTime, new ADTCultScribeDoAfterEvent(product.ID), user, used: ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = ent.Owner != user,
        };

        _doAfter.TryStartDoAfter(doAfter);
    }

    private void OnScribed(Entity<ADTCultMemberDataComponent> ent, ref ADTCultScribeDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || !TryComp<ADTCultTomeComponent>(args.Used, out var tome))
            return;

        args.Handled = true;

        if (!ProtoMan.TryIndex<ADTCultProductPrototype>(args.Rune, out var product) || !CanScribe(ent, out var cult))
            return;

        if (!TryPay(cult, product.Favor * tome.CostMultiplier, product.Piety * tome.CostMultiplier, ent))
            return;

        ent.Comp.NextRune = _timing.CurTime + tome.RuneCooldown;

        if (args.Used != ent.Owner)
            Damage(ent, _random.NextFloat(0.1f, 1f), 0);

        SpawnRune(cult, product, ent);
    }

    private EntityUid? SpawnRune(Entity<ADTCultRuleComponent> cult, ADTCultProductPrototype product, EntityUid user)
    {
        if (product.Entity is not { } proto || _turf.GetTileRef(Transform(user).Coordinates) is not { } tile)
            return null;

        return SpawnRune(cult, proto, user, _turf.GetTileCenter(tile), product);
    }

    private EntityUid SpawnRune(Entity<ADTCultRuleComponent> cult, EntProtoId proto, EntityUid user, EntityCoordinates coordinates, ADTCultProductPrototype? product = null)
    {
        var rune = Spawn(proto, coordinates);
        var comp = Comp<ADTCultRuneComponent>(rune);

        if (TryComp<ActorComponent>(user, out var actor))
            comp.Owner = actor.PlayerSession.UserId;

        if (product != null)
            comp.Product = product.ID;

        cult.Comp.Runes.Add(rune);
        SpawnSparks(coordinates);
        return rune;
    }

    private void OnMemorize(Entity<ADTCultMemberDataComponent> ent, ref ADTCultMemorizeRuneEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        OpenRadial(ent, ent, GetProducts(ADTCultProductCategory.Rune)
            .Select(product => new ADTCultRadialOption(product.ID, Loc.GetString(product.Name), product.Icon))
            .ToList());
    }

    private void OnMemorizeSelected(Entity<ADTCultMemberDataComponent> ent, ref ADTCultRadialSelectMessage args)
    {
        if (args.Actor != ent.Owner)
            return;

        if (TrySummonSelected(ent, args.Id))
        {
            _ui.CloseUi(ent.Owner, ADTCultRadialUiKey.Key, args.Actor);
            return;
        }

        if (TryEminenceSelected(ent, args.Id))
        {
            _ui.CloseUi(ent.Owner, ADTCultRadialUiKey.Key, args.Actor);
            return;
        }

        if (HasComp<ADTCultTomeComponent>(ent) || ent.Comp.MemorizeAction == null)
            return;

        _ui.CloseUi(ent.Owner, ADTCultRadialUiKey.Key, args.Actor);

        if (!ProtoMan.TryIndex<ADTCultProductPrototype>(args.Id, out var product) || product.Category != ADTCultProductCategory.Rune || !TryGetCult(out var cult))
            return;

        _actions.RemoveAction(ent.Owner, ent.Comp.MemorizeAction);
        ent.Comp.MemorizeAction = null;
        ent.Comp.MemorizedRune = product.ID;

        if (_actions.AddAction(ent, ref ent.Comp.ScribeAction, cult.Comp.ScribeAction))
            _meta.SetEntityName(ent.Comp.ScribeAction.Value, Loc.GetString(product.Name));
    }

    private void OnScribeMemorized(Entity<ADTCultMemberDataComponent> ent, ref ADTCultScribeMemorizedEvent args)
    {
        if (args.Handled || ent.Comp.MemorizedRune is not { } rune || !ProtoMan.TryIndex<ADTCultProductPrototype>(rune, out var product) || !CanScribe(ent, out var cult))
            return;

        args.Handled = true;
        SpawnRune(cult, product, ent);
    }

    private bool CanBuildAt(Entity<ADTCultRuleComponent> cult, Entity<ADTCultTomeComponent> ent, EntityUid user)
    {
        if (!ent.Comp.OnlyTerritory && cult.Comp.Techs.Contains(ADTCultTech.BuildEverywhere))
            return true;

        if (IsTerritory(cult, Transform(user).Coordinates))
            return true;

        Popup.PopupEntity(Loc.GetString("adt-cult-build-territory"), user, user, PopupType.MediumCaution);
        return false;
    }

    private bool CanStartBuild(Entity<ADTCultRuleComponent> cult, Entity<ADTCultTomeComponent> ent, EntityUid user)
    {
        var data = EnsureComp<ADTCultMemberDataComponent>(user);
        if (data.NextBuild <= _timing.CurTime)
            return CanBuildAt(cult, ent, user);

        Popup.PopupEntity(Loc.GetString("adt-cult-build-cooldown", ("seconds", (int) (data.NextBuild - _timing.CurTime).TotalSeconds + 1)), user, user);
        return false;
    }

    private void SelectBuilding(Entity<ADTCultTomeComponent> ent, EntityUid user, ADTCultProductPrototype product)
    {
        if (!TryGetCult(out var cult)
            || ent.Owner != user && !_hands.IsHolding(user, ent)
            || !CanStartBuild(cult, ent, user)
            || !CheckCosts(cult, product.Favor * ent.Comp.CostMultiplier, product.Piety * ent.Comp.CostMultiplier, user))
            return;

        var placement = EnsureComp<ADTCultPlacementComponent>(ent);
        placement.Product = product.ID;
        Dirty(ent, placement);
        Popup.PopupEntity(Loc.GetString("adt-cult-build-select"), user, user);
    }

    private void OnPlacementUnequipped(Entity<ADTCultPlacementComponent> ent, ref GotUnequippedHandEvent args)
    {
        RemCompDeferred<ADTCultPlacementComponent>(ent);
    }

    private void OnPlaceBuilding(ADTCultPlaceBuildingEvent args, EntitySessionEventArgs session)
    {
        if (session.SenderSession.AttachedEntity is not { } user
            || !IsCultist(user)
            || !TryComp<ADTCultPlacementComponent>(user, out var placement))
            return;

        var coordinates = GetCoordinates(args.Coordinates);
        if (coordinates.IsValid(EntityManager)
            && _transform.InRange(Transform(user).Coordinates, coordinates, SharedInteractionSystem.InteractionRange))
            PlaceBuilding((user, placement), user, coordinates);
    }

    protected override void PlaceBuilding(Entity<ADTCultPlacementComponent> ent, EntityUid user, EntityCoordinates coordinates)
    {
        if (!TryComp<ADTCultTomeComponent>(ent, out var tome) || !ProtoMan.Resolve(ent.Comp.Product, out var product))
            return;

        if (TryBuild((ent, tome), user, product, coordinates) && !tome.RepeatBuild)
            RemCompDeferred<ADTCultPlacementComponent>(ent);
    }

    private bool TryBuild(Entity<ADTCultTomeComponent> ent, EntityUid user, ADTCultProductPrototype product, EntityCoordinates coordinates)
    {
        if (!TryGetCult(out var cult) || !CanStartBuild(cult, ent, user))
            return false;

        if (!CanPlaceBuilding(product, coordinates, out var tile))
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-build-blocked"), user, user);
            return false;
        }

        coordinates = _turf.GetTileCenter(tile);

        if (product.Entity is { } altarProto
            && ProtoMan.Index(altarProto).TryGetComponent<ADTCultAltarComponent>(out _, _factory)
            && FindNearestAltar(coordinates) is { } distance
            && distance <= cult.Comp.AltarDistance)
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-build-altar-near", ("distance", (int) distance)), user, user, PopupType.MediumCaution);
            return false;
        }

        if (!TryPay(cult, product.Favor * ent.Comp.CostMultiplier, product.Piety * ent.Comp.CostMultiplier, user))
            return false;

        EnsureComp<ADTCultMemberDataComponent>(user).NextBuild = _timing.CurTime + ent.Comp.BuildCooldown;

        if (product.Tile is { } floor)
            _tile.ReplaceTile(tile, ProtoMan.Index(floor));

        if (product.Entity is { } proto)
            Spawn(proto, coordinates);

        SpawnSparks(coordinates);
        return true;
    }

    private float? FindNearestAltar(EntityCoordinates coordinates)
    {
        float? nearest = null;
        var position = _transform.ToMapCoordinates(coordinates);
        var query = EntityQueryEnumerator<ADTCultAltarComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapID != position.MapId)
                continue;

            var distance = Vector2.Distance(_transform.GetWorldPosition(uid), position.Position);
            if (nearest == null || distance < nearest)
                nearest = distance;
        }

        return nearest;
    }

    private void OnTomeGetUsed(Entity<ADTCultTomeComponent> ent, ref GetUsedEntityEvent args)
    {
        if (ent.Comp.Dismantling && !args.Handled)
            args.Used = ent;
    }

    private void OnTomeInteract(Entity<ADTCultTomeComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || !IsCultist(args.User) || !TryGetCult(out var cult))
            return;

        if (GetBuckledSurface(args.Target) is { } target)
        {
            if (TryComp<ADTCultAnomalyComponent>(target, out var anomaly))
            {
                args.Handled = true;
                DestroyAnomaly((target, anomaly), cult);
                return;
            }

            if (HasComp<ADTCultRuneComponent>(target))
            {
                args.Handled = true;
                QueueDel(target);
                Popup.PopupEntity(Loc.GetString("adt-cult-rune-erased"), args.User, args.User);
                return;
            }

            if (TryComp<ADTCultChargedPylonComponent>(target, out var charged))
            {
                args.Handled = true;
                charged.RevertTime = _timing.CurTime;
                return;
            }

            if (!ent.Comp.Dismantling && TryComp<ADTCultTortureTableComponent>(target, out var table) && !table.Charged)
            {
                args.Handled = true;
                ChargeTortureTable((target, table));
                return;
            }

            if (!ent.Comp.Dismantling && TryComp<ADTCultAltarComponent>(target, out var altar))
            {
                args.Handled = true;
                OpenAltar((target, altar), args.User);
                return;
            }

            if (!ent.Comp.Dismantling && TryOpenReactions(ent, target, args.User))
            {
                args.Handled = true;
                return;
            }
        }

        if (ent.Comp.Dismantling)
            args.Handled = TryStartDismantle(cult, ent, args.User, args.Target, args.ClickLocation);
    }

    private ADTCultProductPrototype? GetBuilding(EntityUid? target, EntityCoordinates coordinates)
    {
        if (target is { } uid)
        {
            var id = MetaData(uid).EntityPrototype?.ID;

            if (id != null && TryGetCult(out var cult) && cult.Comp.Walls.Contains(id))
                return GetProducts(ADTCultProductCategory.Building).FirstOrDefault(product => product.Entity is { } proto && cult.Comp.Walls.Contains(proto));

            return GetProducts(ADTCultProductCategory.Building).FirstOrDefault(product => product.Entity?.Id == id);
        }

        if (_turf.GetTileRef(coordinates) is not { } tile)
            return null;

        var tileId = _turf.GetContentTileDefinition(tile).ID;
        return GetProducts(ADTCultProductCategory.Building).FirstOrDefault(product => product.Tile?.Id == tileId);
    }

    private bool TryStartDismantle(Entity<ADTCultRuleComponent> cult, Entity<ADTCultTomeComponent> ent, EntityUid user, EntityUid? target, EntityCoordinates coordinates)
    {
        if (GetBuilding(target, coordinates) == null)
            return false;

        var data = EnsureComp<ADTCultMemberDataComponent>(user);
        if (data.NextDismantle > _timing.CurTime)
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-dismantle-cooldown", ("seconds", (int) (data.NextDismantle - _timing.CurTime).TotalSeconds + 1)), user, user);
            return true;
        }

        if (!CanDismantle(cult, ent, user, target))
            return true;

        if (target == null)
        {
            data.NextDismantle = _timing.CurTime + ent.Comp.DismantleCooldown;

            if (_turf.GetTileRef(coordinates) is { } tile)
                _tile.ReplaceTile(tile, (ContentTileDefinition) _tileDefs[cult.Comp.DismantledFloor]);

            return true;
        }

        var doAfter = new DoAfterArgs(EntityManager, user, ent.Comp.DismantleTime, new ADTCultDismantleDoAfterEvent(), ent, target, ent)
        {
            BreakOnMove = true,
            NeedHand = ent.Owner != user,
        };

        _doAfter.TryStartDoAfter(doAfter);
        return true;
    }

    private bool CanDismantle(Entity<ADTCultRuleComponent> cult, Entity<ADTCultTomeComponent> ent, EntityUid user, EntityUid? target)
    {
        if (ent.Comp.OnlyTerritory && !IsTerritory(cult, Transform(user).Coordinates))
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-build-territory"), user, user, PopupType.MediumCaution);
            return false;
        }

        if (HasComp<ADTCultAltarComponent>(target))
        {
            if (IsInHeaven(target.Value) || EntityQuery<ADTCultAltarComponent>().Count() < 2)
            {
                Popup.PopupEntity(Loc.GetString("adt-cult-dismantle-altar"), user, user, PopupType.MediumCaution);
                return false;
            }
        }

        if (TryComp<ADTCultTechTableComponent>(target, out var table) && table.Current != null)
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-dismantle-research"), user, user, PopupType.MediumCaution);
            return false;
        }

        return true;
    }

    private void OnDismantle(Entity<ADTCultTomeComponent> ent, ref ADTCultDismantleDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } target || !TryGetCult(out var cult))
            return;

        args.Handled = true;

        if (!CanDismantle(cult, ent, args.User, target) || GetBuilding(target, Transform(target).Coordinates) is not { } product)
            return;

        EnsureComp<ADTCultMemberDataComponent>(args.User).NextDismantle = _timing.CurTime + ent.Comp.DismantleCooldown;
        SpawnSparks(Transform(target).Coordinates);
        QueueDel(target);
        AdjustFavor(cult, product.RefundFavor * ent.Comp.CostMultiplier);
        AdjustPiety(cult, product.RefundPiety * ent.Comp.CostMultiplier * cult.Comp.PietyRatio);
    }
}
