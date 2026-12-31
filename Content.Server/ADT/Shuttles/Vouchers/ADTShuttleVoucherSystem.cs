using System.Diagnostics.CodeAnalysis;
using Content.Server.Popups;
using Content.Server.Power.EntitySystems;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Events;
using Content.Server.Shuttles.Systems;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Shuttles.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.Map.Components;
using Robust.Shared.Spawners;

namespace Content.Server.ADT.Shuttles.Vouchers;

public sealed class ADTShuttleVoucherSystem : EntitySystem
{
    [Dependency] private DockingSystem _docking = default!;
    [Dependency] private MapLoaderSystem _loader = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private PowerReceiverSystem _power = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private ShuttleSystem _shuttle = default!;

    private const float StartupTime = 1f;
    private const float StagingMapLifetime = 15f;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTShuttleVoucherComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<ADTShuttleVoucherComponent, ComponentShutdown>(OnVoucherShutdown);
        SubscribeLocalEvent<ADTReservedDockComponent, ExaminedEvent>(OnDockExamined);
        SubscribeLocalEvent<FTLCompletedEvent>(OnFtlCompleted);
    }

    public bool IsReserved(EntityUid dock, EntityUid otherDock)
    {
        return TryComp<ADTReservedDockComponent>(dock, out var reserved)
               && !TerminatingOrDeleted(reserved.Shuttle)
               && Transform(otherDock).GridUid != reserved.Shuttle;
    }

    private void OnAfterInteract(Entity<ADTShuttleVoucherComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target || !TryComp<DockingComponent>(target, out var docking))
            return;

        args.Handled = true;

        if (!TryGetDockGrid((target, docking), out var grid, out var problem) || !TryCall(ent, (target, docking), grid.Value, out problem))
        {
            _popup.PopupEntity(Loc.GetString(problem), target, args.User, PopupType.MediumCaution);
            _audio.PlayPvs(ent.Comp.DenySound, target);
            return;
        }

        var time = (int) (ent.Comp.TravelTime.TotalSeconds + StartupTime);
        _popup.PopupEntity(Loc.GetString("adt-shuttle-voucher-called", ("time", time)), target, args.User, PopupType.Medium);
        _audio.PlayPvs(ent.Comp.CallSound, target);
        QueueDel(ent);
    }

    private void OnVoucherShutdown(Entity<ADTShuttleVoucherComponent> ent, ref ComponentShutdown args)
    {
        QueueDel(ent.Comp.StagingMap);
    }

    private void OnDockExamined(Entity<ADTReservedDockComponent> ent, ref ExaminedEvent args)
    {
        if (!TerminatingOrDeleted(ent.Comp.Shuttle))
            args.PushMarkup(Loc.GetString("adt-shuttle-voucher-dock-examine"));
    }

    private void OnFtlCompleted(ref FTLCompletedEvent args)
    {
        var query = EntityQueryEnumerator<ADTReservedDockComponent>();
        while (query.MoveNext(out var uid, out var reserved))
        {
            if (reserved.Shuttle == args.Entity || TerminatingOrDeleted(reserved.Shuttle))
                RemCompDeferred<ADTReservedDockComponent>(uid);
        }
    }

    private bool TryGetDockGrid(
        Entity<DockingComponent> dock,
        [NotNullWhen(true)] out EntityUid? grid,
        [NotNullWhen(false)] out string? problem)
    {
        var xform = Transform(dock);
        grid = xform.GridUid;

        if (TryComp<ADTReservedDockComponent>(dock, out var reserved) && !TerminatingOrDeleted(reserved.Shuttle))
            problem = "adt-shuttle-voucher-reserved";
        else if (dock.Comp.Docked)
            problem = "adt-shuttle-voucher-occupied";
        else if (HasComp<PriorityDockComponent>(dock))
            problem = "adt-shuttle-voucher-priority";
        else if (!_power.IsPowered(dock.Owner))
            problem = "adt-shuttle-voucher-unpowered";
        else if (grid == null || !xform.Anchored || HasComp<MapGridComponent>(xform.MapUid) || HasComp<FTLComponent>(grid))
            problem = "adt-shuttle-voucher-wrong-place";
        else
            problem = null;

        return problem == null && grid != null;
    }

    private bool TryCall(
        Entity<ADTShuttleVoucherComponent> voucher,
        Entity<DockingComponent> dock,
        EntityUid grid,
        [NotNullWhen(false)] out string? problem)
    {
        if (!TryStage(voucher, out var shuttle))
        {
            problem = "adt-shuttle-voucher-broken";
            return false;
        }

        if (_docking.GetDockingConfig(shuttle.Value.Owner, grid, dock) is not { } config || IsAreaReserved(grid, config.Area))
        {
            problem = "adt-shuttle-voucher-no-space";
            return false;
        }

        foreach (var (_, dockUid, _, _) in config.Docks)
        {
            var reserved = EnsureComp<ADTReservedDockComponent>(dockUid);
            reserved.Shuttle = shuttle.Value.Owner;
            reserved.Area = config.Area;
        }

        if (voucher.Comp.StagingMap is { } map)
        {
            _map.SetPaused(map, false);
            EnsureComp<TimedDespawnComponent>(map).Lifetime = StagingMapLifetime;
        }

        voucher.Comp.StagingMap = null;
        voucher.Comp.Staged = null;

        _shuttle.FTLToCoordinates(
            shuttle.Value.Owner,
            shuttle.Value.Comp,
            config.Coordinates,
            config.Angle,
            StartupTime,
            (float) voucher.Comp.TravelTime.TotalSeconds);

        problem = null;
        return true;
    }

    private bool IsAreaReserved(EntityUid grid, Box2 area)
    {
        var inner = area.Enlarged(-0.1f);

        var query = EntityQueryEnumerator<ADTReservedDockComponent, TransformComponent>();
        while (query.MoveNext(out _, out var reserved, out var xform))
        {
            if (xform.GridUid == grid && !TerminatingOrDeleted(reserved.Shuttle) && reserved.Area.Intersects(inner))
                return true;
        }

        return false;
    }

    private bool TryStage(Entity<ADTShuttleVoucherComponent> voucher, [NotNullWhen(true)] out Entity<ShuttleComponent>? shuttle)
    {
        shuttle = null;

        if (voucher.Comp.Staged is { } existing && TryComp<ShuttleComponent>(existing, out var staged))
        {
            shuttle = new Entity<ShuttleComponent>(existing, staged);
            return true;
        }

        var map = _map.CreateMap(out var mapId);

        if (!_loader.TryLoadGrid(mapId, voucher.Comp.Shuttle, out var grid) || !TryComp<ShuttleComponent>(grid.Value.Owner, out var comp))
        {
            Log.Error($"Failed to load shuttle {voucher.Comp.Shuttle} for {ToPrettyString(voucher)}");
            QueueDel(map);
            return false;
        }

        _map.SetPaused(map, true);

        voucher.Comp.StagingMap = map;
        voucher.Comp.Staged = grid.Value.Owner;
        shuttle = new Entity<ShuttleComponent>(grid.Value.Owner, comp);
        return true;
    }
}
