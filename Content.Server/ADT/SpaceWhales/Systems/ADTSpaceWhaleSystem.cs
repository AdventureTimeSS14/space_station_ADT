using System.Numerics;
using Content.Server.ADT.BossBar;
using Content.Server.ADT.Underfloor;
using Content.Shared.ADT.Segmented.Components;
using Content.Shared.ADT.Underfloor;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;

namespace Content.Server.ADT.SpaceWhale;

public sealed partial class ADTSpaceWhaleSystem : EntitySystem
{
    [Dependency] private ADTBossBarSystem _bossBar = default!;
    [Dependency] private ADTUnderfloorSystem _underfloor = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTSpaceWhaleComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<ADTSpaceWhaleComponent, MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<ADTSpaceWhaleComponent, ComponentShutdown>(OnShutdown);

        InitializeAttacks();
        InitializeHarpoon();
        InitializeHunt();
        InitializeLoot();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        UpdateWounds();

        var query = EntityQueryEnumerator<ADTSpaceWhaleComponent, ADTSegmentedComponent, ADTUnderfloorComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var whale, out var segmented, out var underfloor, out var xform))
        {
            if (whale.Landed || xform.MapUid is not { } map)
                continue;

            if (xform.ParentUid != map)
            {
                if (!HasComp<MapGridComponent>(xform.ParentUid))
                    continue;

                AttachToMap(uid, xform, map);
            }

            var ent = new Entity<ADTSpaceWhaleComponent>(uid, whale);
            var dead = _mobState.IsDead(uid);

            if (!dead)
            {
                UpdateHunt(ent, xform);
                UpdateTail((uid, whale, segmented));

                if (UpdateRift((uid, whale, segmented), xform))
                    continue;

                UpdateAttack(ent, xform);
            }

            if (HasComp<ActorComponent>(uid))
                Track((uid, whale, segmented), xform);
            else
                Swim((uid, whale, segmented), xform, frameTime);

            UpdateHull(ent, xform, map, dead);
            UpdateLayers((uid, whale, segmented), xform);
            UpdateWatchers((uid, whale, segmented), xform);

            if (!dead && !underfloor.Submerged && !IsPeaceful(ent))
                Strike(ent, xform, IsHeadOnSurface(whale));
        }
    }

    private void OnMapInit(Entity<ADTSpaceWhaleComponent> ent, ref MapInitEvent args)
    {
        var xform = Transform(ent);

        if (xform.MapUid is not { } map)
            return;

        if (xform.ParentUid != map && HasComp<MapGridComponent>(xform.ParentUid))
            AttachToMap(ent, xform, map);

        ent.Comp.HomeMap = map;
        ent.Comp.LastPosition = xform.LocalPosition;
        ent.Comp.Speed = ent.Comp.CruiseSpeed;

        if (ent.Comp.Fighting)
            _bossBar.Show(ent);
    }

    private void OnMobStateChanged(Entity<ADTSpaceWhaleComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead)
            return;

        FinishAttack(ent);
        CloseRift(ent.Comp);
        _bossBar.Hide(ent);

        var ev = new ADTSpaceWhaleKilledEvent(ent);
        RaiseLocalEvent(ref ev);

        LeaveCorpse(ent);
    }

    private void OnShutdown(Entity<ADTSpaceWhaleComponent> ent, ref ComponentShutdown args)
    {
        ClearCracks(ent.Comp);
        CloseRift(ent.Comp);
    }

    private void AttachToMap(EntityUid uid, TransformComponent xform, EntityUid map)
    {
        var position = _transform.GetWorldPosition(xform);
        _transform.SetCoordinates(uid, xform, new EntityCoordinates(map, position));
    }

    private void Track(Entity<ADTSpaceWhaleComponent, ADTSegmentedComponent> ent, TransformComponent xform)
    {
        var (_, whale, segmented) = ent;

        var delta = xform.LocalPosition - whale.LastPosition;
        var distance = delta.Length();
        whale.LastPosition = xform.LocalPosition;

        if (distance < 0.0001f)
            return;

        whale.Direction = delta / distance;

        if (distance <= segmented.TeleportDistance)
            whale.Travelled += distance;
        else
            ResetTrail(whale);
    }

    private static void ResetTrail(ADTSpaceWhaleComponent whale)
    {
        whale.Surfaces.Clear();
        whale.Struck.Clear();
        whale.CoastUntil = 0f;
        whale.Passed = false;
        whale.OrbitSide = 0f;
        whale.Coil = 0f;
    }

    private void UpdateHull(Entity<ADTSpaceWhaleComponent> ent, TransformComponent xform, EntityUid map, bool dead)
    {
        var whale = ent.Comp;
        var nose = xform.LocalPosition + whale.Direction * whale.HeadReach;
        var hull = _map.TryFindGridAt(map, nose, out var found, out _) && found != map ? found : (EntityUid?) null;
        var entered = hull != null && whale.NoseHull != hull;

        whale.NoseHull = hull;

        if (dead)
        {
            CloseSurface(whale);
            return;
        }

        if (whale.Attack == ADTSpaceWhaleAttack.Emerge || whale.Passing)
            return;

        if (hull is not { } grid)
        {
            CloseSurface(whale);
            return;
        }

        var coordinates = new MapCoordinates(nose, xform.MapID);

        if (whale.Executing && grid == whale.AttackGrid && whale.Attack is ADTSpaceWhaleAttack.Ram or ADTSpaceWhaleAttack.Bite)
        {
            if (whale.Attack == ADTSpaceWhaleAttack.Bite)
            {
                HitBite(ent, grid, coordinates);
                return;
            }

            HitRam(ent, grid, coordinates);
            PassThrough(whale, grid);
            return;
        }

        if (whale.Fighting || IsPeaceful(ent))
            return;

        if (entered)
        {
            StartBreach(ent, grid, coordinates);
            return;
        }

        if (whale.Travelled - whale.BreachStart >= whale.BreachDistance)
            CloseSurface(whale);
    }
}
