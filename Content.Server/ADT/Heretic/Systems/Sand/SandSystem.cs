using Content.Shared.ADT.Heretic.Common;
using Content.Shared.ADT.Heretic.Components;
using Content.Shared.ADT.Heretic.Systems;
using Content.Shared.ADT.HolyDamage;
using Content.Shared.Alert;
using Content.Shared.Clothing.Components;
using Content.Shared.Coordinates.Helpers;
using Content.Shared.Maps;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Weapons.Melee.Events;
using Robust.Server.Audio;
using Robust.Shared.Audio;
using Robust.Shared.Map;
using Robust.Shared.Physics.Events;
using Robust.Shared.Spawners;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Heretic.Systems;

public sealed partial class SandSystem : SharedSandSystem
{
    [Dependency] private readonly AlertsSystem _alerts = default!;
    [Dependency] private readonly SharedAppearanceSystem _appearance = default!;
    [Dependency] private readonly AudioSystem _audio = default!;
    [Dependency] private readonly EntityLookupSystem _lookup = default!;
    [Dependency] private readonly SharedMapSystem _map = default!;
    [Dependency] private readonly ITileDefinitionManager _tiles = default!;

    private readonly HashSet<Entity<MobStateComponent>> _mobs = new();
    private GameTick _lastCountdownTick;
    private GameTick _lastImpactTick;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SandComponent, ComponentStartup>(OnSandStartup);
        SubscribeLocalEvent<SandComponent, ComponentShutdown>(OnSandShutdown);

        SubscribeLocalEvent<SandHourglassComponent, ComponentShutdown>(OnHourglassShutdown);
        SubscribeLocalEvent<SandHourglassComponent, AttackedEvent>(OnHourglassAttacked);
        SubscribeLocalEvent<SandAnchorComponent, ComponentShutdown>(OnAnchorShutdown);
        SubscribeLocalEvent<SandAnchorComponent, AttackedEvent>(OnAnchorAttacked);
        SubscribeLocalEvent<SandMireComponent, StartCollideEvent>(OnMireCollide);

        InitializeRelic();
        InitializeStasis();
        InitializeSlowtime();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        UpdateHourglasses();
        UpdateStasis();
        UpdateSlowtime();
    }

    private void OnSandStartup(Entity<SandComponent> ent, ref ComponentStartup args)
    {
        UpdateCapacity(ent);
    }

    private void OnSandShutdown(Entity<SandComponent> ent, ref ComponentShutdown args)
    {
        foreach (var anchor in ent.Comp.Anchors)
        {
            QueueDel(anchor);
        }

        ent.Comp.Anchors.Clear();
        _alerts.ClearAlert(ent.Owner, ent.Comp.ResourceAlert);
    }

    protected override void UpdateResourceAlert(Entity<SandComponent> ent)
    {
        _alerts.ShowAlert(ent.Owner, ent.Comp.ResourceAlert, (short) Math.Clamp(ent.Comp.Sand, 1, ent.Comp.AscendedMaxSand));
    }

    public EntityUid? SpawnHourglass(EntityUid heretic, EntityCoordinates coords, EntProtoId? proto = null)
    {
        if (!TryComp(heretic, out SandComponent? sand))
            return null;

        while (sand.Hourglasses.Count >= sand.HourglassLimit && TryGetOldestFreeHourglass(sand, out var oldest))
        {
            sand.Hourglasses.Remove(oldest);
            QueueDel(oldest);
        }

        var ent = SpawnAnchored(proto ?? sand.HourglassPrototype, coords);
        var hourglass = EnsureComp<SandHourglassComponent>(ent);
        hourglass.Heretic = heretic;
        hourglass.ResolveTime = Timing.CurTime + hourglass.Fuse;
        Dirty(ent, hourglass);

        sand.Hourglasses.Add(ent);
        return ent;
    }

    private bool TryGetOldestFreeHourglass(SandComponent sand, out EntityUid oldest)
    {
        foreach (var uid in sand.Hourglasses)
        {
            if (TryComp(uid, out SandHourglassComponent? glass) && glass.RecordedTarget != null)
                continue;

            oldest = uid;
            return true;
        }

        oldest = default;
        return false;
    }

    public void ApplyMarkEffect(EntityUid user, EntityUid target)
    {
        if (!IsSandHeretic(user, out _, out var sand))
            return;

        Stamina.TakeStaminaDamage(target, sand.MarkStaminaDamage);
        if (SpawnHourglass(user, Transform(target).Coordinates) is { } glass)
            RecordTarget(glass, target);

        GainSand((user, sand), sand.MarkSandGain);
    }

    public void RecordTarget(EntityUid hourglass, EntityUid target)
    {
        if (!TryComp(hourglass, out SandHourglassComponent? glass) ||
            glass.Heretic is not { } heretic ||
            !TryComp(heretic, out SandComponent? sand))
            return;

        glass.RecordedTarget = target;
        Dirty(hourglass, glass);
        StatusNew.TryAddStatusEffectDuration(target, sand.RecallStatus, sand.RecallDuration);
    }

    public bool DelayHourglass(Entity<SandHourglassComponent> ent, EntityUid user)
    {
        if (ent.Comp.Delayed || !IsSandHeretic(user, out _, out var sand) || !SpendSand((user, sand), 1))
            return false;

        ent.Comp.Delayed = true;
        ent.Comp.CountedDown = false;
        ent.Comp.ResolveTime += ent.Comp.DelayTime;
        Dirty(ent);
        _appearance.SetData(ent, SandHourglassVisuals.Counted, false);
        return true;
    }

    private void UpdateHourglasses()
    {
        var now = Timing.CurTime;
        var query = EntityQueryEnumerator<SandHourglassComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var glass, out var xform))
        {
            if (!glass.CountedDown && now >= glass.ResolveTime - glass.CountdownLead)
            {
                glass.CountedDown = true;
                _appearance.SetData(uid, SandHourglassVisuals.Counted, true);

                if (Timing.CurTick != _lastCountdownTick)
                {
                    _lastCountdownTick = Timing.CurTick;
                    _audio.PlayPvs(glass.CountdownSound, uid, AudioParams.Default.WithVolume(-5f));
                }
            }

            if (now >= glass.ResolveTime)
                ResolveHourglass((uid, glass), xform);
        }
    }

    private void ResolveHourglass(Entity<SandHourglassComponent> ent, TransformComponent xform)
    {
        var heretic = ent.Comp.Heretic;
        var coords = xform.Coordinates;

        if (ent.Comp.RecordedTarget is { } target && !TerminatingOrDeleted(target) && CanAffect(target))
            TryRecall(target, xform, ent.Comp.RecallRange);

        _mobs.Clear();
        _lookup.GetEntitiesInRange(coords, ent.Comp.ImpactRange, _mobs, LookupFlags.Dynamic);
        foreach (var mob in _mobs)
        {
            if (mob.Owner == heretic || !CanAffect(mob))
                continue;

            Damageable.TryChangeDamage(mob.Owner, ent.Comp.ImpactDamage, origin: heretic);
            Stamina.TakeStaminaDamage(mob, ent.Comp.ImpactStaminaDamage);
            Trip(mob);
        }

        Spawn(ent.Comp.ImpactEffect, coords);
        if (Timing.CurTick != _lastImpactTick)
        {
            _lastImpactTick = Timing.CurTick;
            _audio.PlayPvs(ent.Comp.ImpactSound, ent);
        }

        if (heretic != null)
            CreateMire(heretic.Value, coords);

        QueueDel(ent);
    }

    private void TryRecall(EntityUid target, TransformComponent glassXform, float range)
    {
        var targetXform = Transform(target);
        if (targetXform.MapID != glassXform.MapID || targetXform.Anchored)
            return;

        if (TryComp(target, out PullableComponent? pullable) && pullable.BeingPulled)
            return;

        var distance = (Xform.GetWorldPosition(targetXform) - Xform.GetWorldPosition(glassXform)).Length();
        if (distance > range)
            return;

        var ev = new TeleportAttemptEvent();
        RaiseLocalEvent(target, ref ev);
        if (!ev.Cancelled)
            Xform.SetCoordinates(target, glassXform.Coordinates);
    }

    private void OnHourglassShutdown(Entity<SandHourglassComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.Heretic is { } heretic && TryComp(heretic, out SandComponent? sand))
        {
            sand.Hourglasses.Remove(ent);

            if (ent.Comp.RecordedTarget is { } target && !TerminatingOrDeleted(target))
                StatusNew.TryRemoveStatusEffect(target, sand.RecallStatus);
        }
    }

    private void OnHourglassAttacked(Entity<SandHourglassComponent> ent, ref AttackedEvent args)
    {
        if (HasComp<HolyDamageComponent>(args.Used))
            QueueDel(ent);
    }

    public void CreateMire(EntityUid heretic, EntityCoordinates coords)
    {
        if (!TryComp(heretic, out SandComponent? sand))
            return;

        var ent = SpawnAnchored(sand.MirePrototype, coords);
        var mire = EnsureComp<SandMireComponent>(ent);
        mire.Heretic = heretic;
        mire.HoldTime = TimeSpan.FromSeconds(sand.MireHold);
        EnsureComp<TimedDespawnComponent>(ent).Lifetime = sand.MireLifetime + sand.SustainLevel;
    }

    private void OnMireCollide(Entity<SandMireComponent> ent, ref StartCollideEvent args)
    {
        var other = args.OtherEntity;
        if (other == ent.Comp.Heretic || !HasComp<MobStateComponent>(other) || !ent.Comp.Caught.Add(other))
            return;

        StatusNew.TryAddStatusEffectDuration(other, ent.Comp.MiredStatus, ent.Comp.HoldTime);
    }

    public bool PlaceAnchor(EntityUid user, EntityCoordinates coords)
    {
        if (!IsSandHeretic(user, out _, out var sand))
            return false;

        if (!_map.TryFindGridAt(Xform.ToMapCoordinates(coords), out var gridUid, out var grid))
            return false;

        var tile = _map.GetTileRef(gridUid, grid, coords);
        if (((ContentTileDefinition) _tiles[tile.Tile.TypeId]).MapAtmosphere)
            return false;

        var permanent = 0;
        foreach (var uid in sand.Anchors)
        {
            if (TryComp(uid, out SandAnchorComponent? anchor) && !anchor.Temporary)
                permanent++;
        }

        for (var i = 0; permanent >= sand.AnchorLimit && i < sand.Anchors.Count; i++)
        {
            if (!TryComp(sand.Anchors[i], out SandAnchorComponent? anchor) || anchor.Temporary)
                continue;

            QueueDel(sand.Anchors[i]);
            permanent--;
        }

        SpawnAnchor(user, sand, coords, false);
        return true;
    }

    public EntityUid SpawnAnchor(EntityUid user, SandComponent sand, EntityCoordinates coords, bool temporary)
    {
        var ent = SpawnAnchored(temporary ? sand.TempAnchorPrototype : sand.AnchorPrototype, coords);
        var anchor = EnsureComp<SandAnchorComponent>(ent);
        anchor.Heretic = user;
        anchor.Temporary = temporary;
        Dirty(ent, anchor);

        sand.Anchors.Add(ent);
        return ent;
    }

    private void OnAnchorShutdown(Entity<SandAnchorComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.Heretic is { } heretic && TryComp(heretic, out SandComponent? sand))
            sand.Anchors.Remove(ent);
    }

    private void OnAnchorAttacked(Entity<SandAnchorComponent> ent, ref AttackedEvent args)
    {
        if (HasComp<HolyDamageComponent>(args.Used))
            QueueDel(ent);
    }

    public bool TeleportToAnchor(EntityUid user, EntityUid anchor)
    {
        return TeleportTo(user, Transform(anchor).Coordinates);
    }

    public bool TeleportTo(EntityUid user, EntityCoordinates coords)
    {
        var ev = new TeleportAttemptEvent();
        RaiseLocalEvent(user, ref ev);
        if (ev.Cancelled)
            return false;

        Xform.SetCoordinates(user, coords);
        return true;
    }

    public bool TryTransformArmor(EntityUid armor)
    {
        if (!TryComp(armor, out SandArmorComponent? comp) ||
            !TryComp(armor, out ClothingComponent? clothing) ||
            clothing.InSlotFlag != null)
            return false;

        comp.OldForm = !comp.OldForm;
        Dirty(armor, comp);
        return true;
    }

    private EntityUid SpawnAnchored(EntProtoId proto, EntityCoordinates coords)
    {
        var ent = Spawn(proto, coords.SnapToGrid(EntityManager));
        var xform = Transform(ent);
        Xform.AttachToGridOrMap(ent, xform);
        Xform.AnchorEntity((ent, xform));
        return ent;
    }
}
