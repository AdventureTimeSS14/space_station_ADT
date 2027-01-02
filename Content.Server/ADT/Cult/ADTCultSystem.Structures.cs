using System.Linq;
using Content.Server.Fluids.EntitySystems;
using Content.Shared.ADT.Cult;
using Content.Shared.Buckle;
using Content.Shared.Buckle.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Destructible;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Ghost.Components;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Whitelist;
using Robust.Server.GameObjects;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Utility;

namespace Content.Server.ADT.Cult;

public sealed partial class ADTCultSystem
{
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedBuckleSystem _buckle = default!;
    [Dependency] private SmokeSystem _smoke = default!;

    private const string AspectPrefix = "aspect:";

    private void InitializeStructures()
    {
        SubscribeLocalEvent<ADTCultForgeComponent, InteractHandEvent>(OnForgeInteract);
        SubscribeLocalEvent<ADTCultForgeComponent, ADTCultRadialSelectMessage>(OnForgeSelected);
        SubscribeLocalEvent<ADTCultForgeComponent, ExaminedEvent>(OnForgeExamined);
        SubscribeLocalEvent<ADTCultTechTableComponent, InteractHandEvent>(OnTechInteract);
        SubscribeLocalEvent<ADTCultTechTableComponent, ActivateInWorldEvent>(OnTechActivate);
        SubscribeLocalEvent<ADTCultTechTableComponent, ADTCultRadialSelectMessage>(OnTechSelected);
        SubscribeLocalEvent<ADTCultTechTableComponent, ExaminedEvent>(OnTechExamined);
        SubscribeLocalEvent<ADTCultTechTableComponent, ComponentShutdown>(OnTechShutdown);
        SubscribeLocalEvent<ADTCultStatueComponent, DestructionEventArgs>(OnStatueDestroyed);
        SubscribeLocalEvent<ADTCultHardStructureComponent, InteractHandEvent>(OnHardStructureInteract);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        UpdateCapture();
        UpdatePylons();
        UpdateStructures();
        UpdateAuras();
        UpdatePedestals();
        UpdateSongs();
        UpdateNarsie();
        UpdateChaplain();
        UpdateSpires();
        UpdateEminence();
        UpdateBounds();
        UpdateHomunculi();
    }

    private void OnHardStructureInteract(Entity<ADTCultHardStructureComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled || IsCultist(args.User))
            return;

        args.Handled = true;
        Damage(args.User, ent.Comp.Damage, 0);
        _audio.PlayPvs(ent.Comp.Sound, ent);
        Popup.PopupEntity(Loc.GetString("adt-cult-structure-kick"), args.User, args.User);
    }

    private void OnStatueDestroyed(Entity<ADTCultStatueComponent> ent, ref DestructionEventArgs args)
    {
        ShatterStatue(ent);
    }

    private void ShatterStatue(EntityUid uid)
    {
        if (!TryComp<ADTCultStatueComponent>(uid, out var statue))
            return;

        var coordinates = Transform(uid).Coordinates;
        _audio.PlayPvs(statue.BreakSound, coordinates);

        var smoke = Spawn(statue.Smoke, coordinates);
        _smoke.StartSmoke(smoke, new Solution(statue.Reagent, FixedPoint2.New(statue.Amount)), statue.SmokeDuration, statue.SmokeSpread);
    }

    private void OnForgeInteract(Entity<ADTCultForgeComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled || !IsCultist(args.User))
            return;

        args.Handled = true;
        OpenRadial(ent, args.User, GetProducts(ADTCultProductCategory.Forge).Select(product => GetProductOption(product)).ToList());
    }

    private void OnForgeSelected(Entity<ADTCultForgeComponent> ent, ref ADTCultRadialSelectMessage args)
    {
        if (!IsCultist(args.Actor) || !TryGetCult(out var cult))
            return;

        if (!ProtoMan.TryIndex<ADTCultProductPrototype>(args.Id, out var product) || product.Category != ADTCultProductCategory.Forge || product.Entity is not { } proto)
            return;

        if (!TryPay(cult, product.Favor, product.Piety, args.Actor))
            return;

        var item = Spawn(proto, Transform(ent).Coordinates);
        _hands.PickupOrDrop(args.Actor, item);
        _audio.PlayPvs(ent.Comp.Sound, ent);
        _appearance.SetData(ent, ADTCultStructureVisuals.Active, true);
        ent.Comp.ActiveUntil = _timing.CurTime + ent.Comp.ActiveTime;
    }

    private void OnForgeExamined(Entity<ADTCultForgeComponent> ent, ref ExaminedEvent args)
    {
        if (!CanSeeCult(args.Examiner) || !TryGetCult(out var cult))
            return;

        using (args.PushGroup(nameof(ADTCultForgeComponent)))
        {
            foreach (var id in cult.Comp.Aspects.Keys)
            {
                var aspect = ProtoMan.Index(id);
                args.PushMarkup(Loc.GetString("adt-cult-aspect-desire", ("color", aspect.Color.ToHex()), ("name", Loc.GetString(aspect.Name)), ("description", Loc.GetString(aspect.Description))));
            }
        }
    }

    public bool CanSeeCult(EntityUid uid)
    {
        return IsCultist(uid) || HasComp<GhostComponent>(uid);
    }

    private void OnTechInteract(Entity<ADTCultTechTableComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled || !IsCultist(args.User))
            return;

        args.Handled = true;
        OpenResearch(ent, args.User);
    }

    private void OnTechActivate(Entity<ADTCultTechTableComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !HasComp<ADTCultEminenceComponent>(args.User))
            return;

        args.Handled = true;
        OpenResearch(ent, args.User);
    }

    private bool CanResearch(Entity<ADTCultRuleComponent> cult, Entity<ADTCultTechTableComponent> ent, EntityUid user)
    {
        if (cult.Comp.Aspects.Count == 0)
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-need-aspects"), user, user);
            return false;
        }

        if (ent.Comp.Current != null)
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-research-busy", ("seconds", (int) (ent.Comp.EndTime - _timing.CurTime).TotalSeconds)), user, user);
            return false;
        }

        if (!cult.Comp.ResearchForbidden || HasComp<ADTCultEminenceComponent>(user))
            return true;

        Popup.PopupEntity(Loc.GetString("adt-cult-research-forbidden"), user, user, PopupType.MediumCaution);
        return false;
    }

    private void OpenResearch(Entity<ADTCultTechTableComponent> ent, EntityUid user)
    {
        if (!TryGetCult(out var cult) || !CanResearch(cult, ent, user))
            return;

        var aspects = ProtoMan.EnumeratePrototypes<ADTCultAspectPrototype>()
            .Where(aspect => !cult.Comp.Researching.Contains(AspectPrefix + aspect.ID))
            .OrderBy(aspect => aspect.ID)
            .Select(aspect => new ADTCultRadialOption(AspectPrefix + aspect.ID,
                GetCostText(Loc.GetString(aspect.Name), 0, GetAspectCost(cult, ent, aspect.ID)),
                aspect.Icon))
            .ToList();

        var techs = GetProducts(ADTCultProductCategory.Tech)
            .Where(product => product.Tech is { } tech && !cult.Comp.Techs.Contains(tech) && !cult.Comp.Researching.Contains(product.ID))
            .Select(product => GetProductOption(product))
            .ToList();

        var options = new List<ADTCultRadialOption>();

        if (aspects.Count > 0)
            options.Add(new ADTCultRadialOption("aspects", Loc.GetString("adt-cult-research-aspects"), aspects[0].Icon, aspects));

        if (techs.Count > 0)
            options.Add(new ADTCultRadialOption("techs", Loc.GetString("adt-cult-research-techs"), techs[0].Icon, techs));

        OpenRadial(ent, user, options);
    }

    private int GetAspectCost(Entity<ADTCultRuleComponent> cult, Entity<ADTCultTechTableComponent> ent, ProtoId<ADTCultAspectPrototype> aspect)
    {
        if (cult.Comp.Aspects.TryGetValue(aspect, out var power))
            return power * ent.Comp.AspectUpgradeCost;

        return Math.Max(ent.Comp.AspectNewMin, ent.Comp.AspectNewBase + ent.Comp.AspectNewPerAspect * cult.Comp.Aspects.Count);
    }

    private void OnTechSelected(Entity<ADTCultTechTableComponent> ent, ref ADTCultRadialSelectMessage args)
    {
        var user = args.Actor;
        if (!IsCultist(user) || !TryGetCult(out var cult) || !CanResearch(cult, ent, user) || cult.Comp.Researching.Contains(args.Id))
            return;

        float favor;
        float piety;
        string name;

        if (args.Id.StartsWith(AspectPrefix))
        {
            if (!ProtoMan.TryIndex<ADTCultAspectPrototype>(args.Id[AspectPrefix.Length..], out var aspect))
                return;

            favor = 0;
            piety = GetAspectCost(cult, ent, aspect.ID);
            name = Loc.GetString(aspect.Name);
        }
        else
        {
            if (!ProtoMan.TryIndex<ADTCultProductPrototype>(args.Id, out var product) || product.Tech is not { } tech || cult.Comp.Techs.Contains(tech))
                return;

            favor = product.Favor;
            piety = product.Piety;
            name = Loc.GetString(product.Name);
        }

        if (!TryPay(cult, favor, piety, user))
            return;

        ent.Comp.Pylons = GetPylonsAround(ent, ent.Comp.PylonRange).Select(pylon => pylon.Owner).ToList();
        foreach (var pylon in ent.Comp.Pylons)
        {
            SpawnSparks(Transform(pylon).Coordinates);
            _appearance.SetData(pylon, ADTCultStructureVisuals.Active, true);
        }

        var time = ent.Comp.ResearchTime - TimeSpan.FromMinutes(ent.Comp.PylonReduction * Math.Sqrt(ent.Comp.Pylons.Count));
        ent.Comp.EndTime = _timing.CurTime + (time > TimeSpan.Zero ? time : TimeSpan.FromSeconds(1));
        ent.Comp.Current = args.Id;
        ent.Comp.CurrentName = name;
        cult.Comp.Researching.Add(args.Id);
        Popup.PopupEntity(Loc.GetString("adt-cult-research-started", ("name", name)), user, user);
    }

    private void StopResearch(Entity<ADTCultTechTableComponent> ent)
    {
        if (ent.Comp.Current is not { } current)
            return;

        ent.Comp.Current = null;

        foreach (var pylon in ent.Comp.Pylons)
        {
            if (!TerminatingOrDeleted(pylon))
                _appearance.SetData(pylon, ADTCultStructureVisuals.Active, false);
        }

        ent.Comp.Pylons.Clear();

        if (TryGetCult(out var cult))
            cult.Comp.Researching.Remove(current);
    }

    private void FinishResearch(Entity<ADTCultTechTableComponent> ent)
    {
        if (ent.Comp.Current is not { } current || !TryGetCult(out var cult))
            return;

        StopResearch(ent);

        if (current.StartsWith(AspectPrefix))
            AddAspect(cult, current[AspectPrefix.Length..]);
        else if (ProtoMan.TryIndex<ADTCultProductPrototype>(current, out var product) && product.Tech is { } tech)
            AddTech(cult, tech);

        SendMessage(cult, Loc.GetString("adt-cult-research-finished", ("name", ent.Comp.CurrentName)), size: 13);
    }

    private void OnTechShutdown(Entity<ADTCultTechTableComponent> ent, ref ComponentShutdown args)
    {
        StopResearch(ent);
    }

    private void OnTechExamined(Entity<ADTCultTechTableComponent> ent, ref ExaminedEvent args)
    {
        if (!CanSeeCult(args.Examiner) || !TryGetCult(out var cult) || cult.Comp.Aspects.Count == 0)
            return;

        using (args.PushGroup(nameof(ADTCultTechTableComponent)))
        {
            args.PushMarkup(ent.Comp.Current == null
                ? Loc.GetString("adt-cult-research-examine-none")
                : Loc.GetString("adt-cult-research-examine", ("name", ent.Comp.CurrentName), ("seconds", (int) (ent.Comp.EndTime - _timing.CurTime).TotalSeconds)));

            foreach (var (id, power) in cult.Comp.Aspects)
            {
                var aspect = ProtoMan.Index(id);
                args.PushMarkup(Loc.GetString("adt-cult-aspect-power", ("color", aspect.Color.ToHex()), ("name", Loc.GetString(aspect.Name)), ("power", power)));
            }
        }
    }

    private void UpdateStructures()
    {
        var tables = EntityQueryEnumerator<ADTCultTechTableComponent>();
        while (tables.MoveNext(out var uid, out var table))
        {
            if (table.Current != null && _timing.CurTime >= table.EndTime)
                FinishResearch((uid, table));
        }

        var forges = EntityQueryEnumerator<ADTCultForgeComponent>();
        while (forges.MoveNext(out var uid, out var forge))
        {
            if (forge.ActiveUntil is not { } until || _timing.CurTime < until)
                continue;

            forge.ActiveUntil = null;
            _appearance.SetData(uid, ADTCultStructureVisuals.Active, false);
        }
    }

    private List<Entity<ADTCultPylonComponent>> GetPylonsAround(EntityUid uid, float range)
    {
        return _lookup.GetEntitiesInRange<ADTCultPylonComponent>(Transform(uid).Coordinates, range)
            .Where(pylon => Transform(pylon).Anchored)
            .ToList();
    }

    private void ChargePylon(Entity<ADTCultPylonComponent> ent, bool permanent = false)
    {
        var charged = Spawn(ent.Comp.ChargedPrototype, Transform(ent).Coordinates);
        EnsureComp<ADTCultChargedPylonComponent>(charged).RevertTime = permanent ? null : _timing.CurTime + ent.Comp.ChargedTime;
        QueueDel(ent);
    }

    private void UpdatePylons()
    {
        var charged = EntityQueryEnumerator<ADTCultChargedPylonComponent, TransformComponent>();
        while (charged.MoveNext(out var uid, out var comp, out var xform))
        {
            if (comp.RevertTime is not { } revert || _timing.CurTime < revert)
                continue;

            if (!_mobState.IsDead(uid))
                Spawn(comp.Prototype, xform.Coordinates);

            QueueDel(uid);
        }

        if (!TryGetCult(out var cult) || !cult.Comp.Techs.Contains(ADTCultTech.ImprovedPylons))
            return;

        var query = EntityQueryEnumerator<ADTCultPylonComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var pylon, out var xform))
        {
            if (!xform.Anchored || _timing.CurTime < pylon.NextHeal)
                continue;

            pylon.NextHeal = _timing.CurTime + TimeSpan.FromSeconds(1);

            foreach (var acolyte in GetAcolytes(uid, pylon.Range))
            {
                if (_examine.InRangeUnOccluded(uid, acolyte, pylon.Range))
                    _damageable.TryChangeDamage(acolyte, pylon.Healing, true, false);
            }

            if (_timing.CurTime < pylon.NextCorruption || xform.GridUid is not { } gridUid || gridUid == cult.Comp.Heaven || !TryComp<MapGridComponent>(gridUid, out var grid))
                continue;

            pylon.NextCorruption = _timing.CurTime + pylon.CorruptionDelay;

            if (pylon.Tiles.Count == 0)
            {
                pylon.Tiles = _map.GetLocalTilesIntersecting(gridUid, grid, new Circle(xform.LocalPosition, pylon.Range))
                    .Select(tile => tile.GridIndices)
                    .ToList();
                continue;
            }

            var picked = _random.PickAndTake(pylon.Tiles);
            pylon.CorruptionDelay += pylon.CorruptionDelayGrowth;

            foreach (var (target, tile) in GetConvertible(cult, (gridUid, grid), picked).ToList())
            {
                Religify(cult, (gridUid, grid), target, tile);
            }
        }
    }

    private void ChargeTortureTable(Entity<ADTCultTortureTableComponent> ent)
    {
        ent.Comp.Charged = true;
        _meta.SetEntityName(ent, Loc.GetString("adt-cult-torture-table-charged"));
        _appearance.SetData(ent, ADTCultStructureVisuals.Active, true);
        SpawnSparks(Transform(ent).Coordinates);
    }

    private List<EntityUid> GetTortureVictims()
    {
        var victims = new List<EntityUid>();
        var query = EntityQueryEnumerator<ADTCultTortureTableComponent, StrapComponent>();
        while (query.MoveNext(out _, out var table, out var strap))
        {
            if (!table.Charged)
                continue;

            victims.AddRange(strap.BuckledEntities.Where(victim => !_mobState.IsDead(victim) && !HasComp<ADTCultHomunculusComponent>(victim)));
        }

        return victims;
    }
}
