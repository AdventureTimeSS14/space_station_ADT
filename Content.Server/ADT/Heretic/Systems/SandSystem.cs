using System.Linq;
using Content.Shared.ADT.Heretic.Common;
using Content.Shared.ADT.Heretic.Components;
using Content.Shared.ADT.Heretic.Systems;
using Content.Shared.ADT.HolyDamage;
using Content.Shared.Alert;
using Content.Shared.Damage;
using Content.Shared.Coordinates.Helpers;
using Content.Shared.Maps;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.StatusEffectNew;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Heretic.Systems;

public sealed class SandSystem : SharedSandSystem
{
    [Dependency] private readonly AlertsSystem _alerts = default!;
    [Dependency] private readonly SharedAppearanceSystem _appearance = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly SharedMapSystem _map = default!;
    [Dependency] private readonly ITileDefinitionManager _tiles = default!;

    private static readonly EntProtoId HourglassProto = "SandHourglass";
    private static readonly EntProtoId AnchorProto = "SandAnchor";
    private static readonly EntProtoId TempAnchorProto = "SandTempAnchor";
    private static readonly EntProtoId MireProto = "SandMire";
    private const string SandResourceAlert = "SandResource";
    private static readonly TimeSpan CountdownLead = TimeSpan.FromSeconds(0.5);
    private static readonly SoundSpecifier ImpactSound = new SoundPathSpecifier("/Audio/ADT/Heretic/sand_impact.ogg");
    private static readonly SoundSpecifier[] CountdownSounds =
    {
        new SoundPathSpecifier("/Audio/ADT/Heretic/sand_countdown_1.ogg"),
        new SoundPathSpecifier("/Audio/ADT/Heretic/sand_countdown_2.ogg"),
        new SoundPathSpecifier("/Audio/ADT/Heretic/sand_countdown_3.ogg"),
    };

    private GameTick _lastCountdownTick;
    private GameTick _lastImpactTick;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SandComponent, ComponentStartup>(OnSandStartup);
        SubscribeLocalEvent<SandComponent, ComponentRemove>(OnSandRemove);
        SubscribeLocalEvent<SandHourglassComponent, ComponentRemove>(OnHourglassRemove);
        SubscribeLocalEvent<SandHourglassComponent, AttackedEvent>(OnHourglassAttacked);
        SubscribeLocalEvent<SandAnchorComponent, AttackedEvent>(OnAnchorAttacked);
    }

    private void OnHourglassAttacked(Entity<SandHourglassComponent> ent, ref AttackedEvent args)
    {
        if (HasComp<HolyDamageComponent>(args.Used))
            QueueDel(ent.Owner);
    }

    private void OnAnchorAttacked(Entity<SandAnchorComponent> ent, ref AttackedEvent args)
    {
        if (HasComp<HolyDamageComponent>(args.Used))
            QueueDel(ent.Owner);
    }

    public void RecordTarget(Entity<SandHourglassComponent> glass, EntityUid target)
    {
        glass.Comp.RecordedTarget = target;
        Dirty(glass);
        StatusNew.TryAddStatusEffectDuration(target, RecallStatus, TimeSpan.FromSeconds(30));
    }

    private void OnHourglassRemove(Entity<SandHourglassComponent> ent, ref ComponentRemove args)
    {
        if (ent.Comp.RecordedTarget is { } target && Exists(target))
            StatusNew.TryRemoveStatusEffect(target, RecallStatus);
    }

    private void OnSandStartup(Entity<SandComponent> ent, ref ComponentStartup args)
    {
        UpdateCapacity(ent);
        UpdateResourceAlert(ent);
    }

    private void OnSandRemove(Entity<SandComponent> ent, ref ComponentRemove args)
    {
        ClearSand(ent.Owner);
        _alerts.ClearAlert((ent.Owner, null), SandResourceAlert);
    }

    protected override void UpdateResourceAlert(Entity<SandComponent> ent)
    {
        var severity = (short) Math.Clamp(ent.Comp.Sand, 1, 8);
        _alerts.ShowAlert((ent.Owner, null), SandResourceAlert, severity);
    }

    public override EntityUid SpawnHourglass(EntityCoordinates coords, EntityUid owner, float damage, EntProtoId proto)
    {
        var spawnCoords = coords.SnapToGrid(EntityManager);

        var existing = new List<Entity<SandHourglassComponent>>();
        var query = EntityQueryEnumerator<SandHourglassComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.Owner == owner)
                existing.Add((uid, comp));
        }

        if (existing.Count >= HourglassLimit)
        {
            foreach (var old in existing.OrderBy(e => e.Comp.ResolveTime))
            {
                if (existing.Count < HourglassLimit)
                    break;

                if (old.Comp.RecordedTarget != null)
                    continue;

                QueueDel(old.Owner);
                existing.Remove(old);
            }
        }

        var ent = Spawn(proto, spawnCoords);
        var xform = Transform(ent);
        _transform.AttachToGridOrMap(ent, xform);
        _transform.AnchorEntity((ent, xform));

        var hourglass = EnsureComp<SandHourglassComponent>(ent);
        hourglass.Owner = owner;
        hourglass.ImpactDamage = damage;
        hourglass.ResolveTime = Timing.CurTime + Fuse;
        Dirty(ent, hourglass);

        return ent;
    }

    public override void CreateMire(EntityCoordinates coords, EntityUid owner)
    {
        var spawnCoords = coords.SnapToGrid(EntityManager);
        var ent = Spawn(MireProto, spawnCoords);
        var xform = Transform(ent);
        _transform.AttachToGridOrMap(ent, xform);
        _transform.AnchorEntity((ent, xform));

        var mire = EnsureComp<SandMireComponent>(ent);
        mire.Owner = owner;
        mire.HoldTime = TryComp(owner, out SandComponent? sand) ? sand.MireHold : 1.5f;
        mire.Expiry = Timing.CurTime + TimeSpan.FromSeconds(TryComp(owner, out sand) ? sand.MireTime : 4.5f);
        Dirty(ent, mire);
    }

    public override bool PlaceAnchor(EntityUid user, EntityCoordinates coords)
    {
        if (!IsSandHeretic(user, out _, out _))
            return false;

        var mapCoords = _transform.ToMapCoordinates(coords);
        if (!_map.TryFindGridAt(mapCoords, out var gridUid, out var grid))
            return false;

        var tileRef = _map.GetTileRef(gridUid, grid, coords);
        var tileDef = (ContentTileDefinition) _tiles[tileRef.Tile.TypeId];
        if (tileDef.MapAtmosphere)
            return false;

        var anchors = new List<Entity<SandAnchorComponent>>();
        var query = EntityQueryEnumerator<SandAnchorComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.Owner == user && !comp.Temporary)
                anchors.Add((uid, comp));
        }

        while (anchors.Count >= AnchorLimit)
        {
            var oldest = anchors[0];
            QueueDel(oldest.Owner);
            anchors.RemoveAt(0);
        }

        SpawnAnchor(user, coords.SnapToGrid(EntityManager), false);
        return true;
    }

    public EntityUid SpawnAnchor(EntityUid user, EntityCoordinates coords, bool temporary)
    {
        var ent = Spawn(temporary ? TempAnchorProto : AnchorProto, coords);
        var xform = Transform(ent);
        _transform.AttachToGridOrMap(ent, xform);
        _transform.AnchorEntity((ent, xform));

        var anchor = EnsureComp<SandAnchorComponent>(ent);
        anchor.Owner = user;
        anchor.Temporary = temporary;
        if (temporary)
            anchor.Expiry = Timing.CurTime + TimeSpan.FromSeconds(5);
        Dirty(ent, anchor);

        return ent;
    }

    public Entity<SandAnchorComponent>? NearestTempAnchor(EntityUid user, float range)
    {
        var coords = _transform.GetMapCoordinates(user);
        Entity<SandAnchorComponent>? best = null;
        var bestDist = float.MaxValue;

        var query = EntityQueryEnumerator<SandAnchorComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var anchor, out var xform))
        {
            if (anchor.Owner != user || !anchor.Temporary || xform.MapID != coords.MapId)
                continue;

            var dist = (_transform.GetWorldPosition(xform) - coords.Position).Length();
            if (dist > range || dist >= bestDist)
                continue;

            bestDist = dist;
            best = (uid, anchor);
        }

        return best;
    }

    public bool DelayHourglass(Entity<SandHourglassComponent> ent, EntityUid user)
    {
        if (ent.Comp.Delayed || !IsSandHeretic(user, out _, out var sand) || !SpendSand((user, sand), 1))
            return false;

        ent.Comp.Delayed = true;
        ent.Comp.CountedDown = false;
        ent.Comp.ResolveTime += TimeSpan.FromSeconds(1.5);
        Dirty(ent);
        _appearance.SetData(ent.Owner, SandHourglassVisuals.Counted, false);
        return true;
    }

    public bool ReturnToAnchor(EntityUid user, Entity<SandAnchorComponent> anchor, float range)
    {
        var userCoords = _transform.GetMapCoordinates(user);
        var anchorCoords = _transform.GetMapCoordinates(anchor.Owner);
        if (userCoords.MapId != anchorCoords.MapId ||
            (anchorCoords.Position - userCoords.Position).Length() > range)
            return false;

        var ev = new TeleportAttemptEvent();
        RaiseLocalEvent(user, ref ev);
        if (ev.Cancelled)
            return false;

        _transform.SetCoordinates(user, Transform(anchor.Owner).Coordinates);
        QueueDel(anchor.Owner);
        if (TryComp(user, out SandComponent? sand))
        {
            sand.ReturnAnchor = null;
            Dirty(user, sand);
        }

        return true;
    }

    public void RewindToAnchor(EntityUid user, Entity<SandAnchorComponent> anchor)
    {
        var ev = new TeleportAttemptEvent();
        RaiseLocalEvent(user, ref ev);
        if (ev.Cancelled)
            return;

        _transform.SetCoordinates(user, Transform(anchor.Owner).Coordinates);
    }

    public override void ClearSand(EntityUid user)
    {
        var anchors = EntityQueryEnumerator<SandAnchorComponent>();
        while (anchors.MoveNext(out var uid, out var comp))
        {
            if (comp.Owner == user)
                QueueDel(uid);
        }

        var mires = EntityQueryEnumerator<SandMireComponent>();
        while (mires.MoveNext(out var uid, out var comp))
        {
            if (comp.Owner == user)
                QueueDel(uid);
        }

        if (TryComp(user, out SandComponent? sand))
        {
            sand.ReturnAnchor = null;
            _alerts.ClearAlert((user, null), SandResourceAlert);
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var hourglasses = EntityQueryEnumerator<SandHourglassComponent, TransformComponent>();
        while (hourglasses.MoveNext(out var uid, out var comp, out var xform))
        {
            if (comp.ResolveTime == TimeSpan.Zero)
                continue;

            if (comp.RecordedTarget is { } recorded && !Exists(recorded))
            {
                comp.RecordedTarget = null;
                Dirty(uid, comp);
            }

            if (!comp.CountedDown && Timing.CurTime >= comp.ResolveTime - CountdownLead)
            {
                comp.CountedDown = true;
                Dirty(uid, comp);
                _appearance.SetData(uid, SandHourglassVisuals.Counted, true);

                if (Timing.CurTick != _lastCountdownTick)
                {
                    _lastCountdownTick = Timing.CurTick;
                    _audio.PlayPvs(_random.Pick(CountdownSounds), uid, AudioParams.Default.WithVolume(-5f));
                }
            }

            if (Timing.CurTime < comp.ResolveTime)
                continue;

            ResolveHourglass((uid, comp), xform);
        }

        var mires = EntityQueryEnumerator<SandMireComponent, TransformComponent>();
        while (mires.MoveNext(out var uid, out var comp, out var xform))
        {
            if (comp.Expiry == TimeSpan.Zero)
                continue;

            if (Timing.CurTime >= comp.Expiry)
            {
                QueueDel(uid);
                continue;
            }

            var coords = _transform.GetMapCoordinates(xform);
            foreach (var mob in Lookup.GetEntitiesInRange<MobStateComponent>(xform.Coordinates, 0.5f, LookupFlags.Dynamic))
            {
                if (mob.Owner == comp.Owner || comp.Caught.Contains(mob.Owner))
                    continue;

                comp.Caught.Add(mob.Owner);
                StatusNew.TryAddStatusEffectDuration(mob.Owner, MiredStatus, TimeSpan.FromSeconds(comp.HoldTime));
            }
        }

        var anchors = EntityQueryEnumerator<SandAnchorComponent>();
        while (anchors.MoveNext(out var uid, out var comp))
        {
            if (comp.Temporary && comp.Expiry != TimeSpan.Zero && Timing.CurTime >= comp.Expiry)
                QueueDel(uid);
        }
    }

    private void ResolveHourglass(Entity<SandHourglassComponent> ent, TransformComponent xform)
    {
        var owner = ent.Comp.Owner;
        var coords = xform.Coordinates;

        if (ent.Comp.RecordedTarget is { } target && Exists(target) && CanAffect(owner, target))
        {
            var targetXform = Transform(target);
            var inRange = targetXform.MapID == xform.MapID &&
                          (_transform.GetWorldPosition(targetXform) - _transform.GetWorldPosition(xform)).Length() <= ent.Comp.RecallRange;
            var free = !targetXform.Anchored &&
                       (!TryComp(target, out PullableComponent? pullable) || !pullable.BeingPulled);

            if (inRange && free)
            {
                var ev = new TeleportAttemptEvent();
                RaiseLocalEvent(target, ref ev);
                if (!ev.Cancelled)
                    _transform.SetCoordinates(target, coords);
            }
        }

        foreach (var mob in Lookup.GetEntitiesInRange<MobStateComponent>(coords, 0.5f, LookupFlags.Dynamic))
        {
            if (mob.Owner == owner || !CanAffect(owner, mob.Owner))
                continue;

            Damageable.TryChangeDamage(mob.Owner,
                new DamageSpecifier
                {
                    DamageDict =
                    {
                        { "Blunt", ent.Comp.ImpactDamage },
                    },
                },
                origin: Exists(owner) ? owner : null);
            Stamina.TakeStaminaDamage(mob.Owner, 20f);
            Trip(mob.Owner);
        }

        Spawn(ent.Comp.ImpactEffect, coords);
        if (Timing.CurTick != _lastImpactTick)
        {
            _lastImpactTick = Timing.CurTick;
            _audio.PlayPvs(ImpactSound, ent.Owner);
        }

        CreateMire(coords, owner);
        QueueDel(ent.Owner);
    }
}