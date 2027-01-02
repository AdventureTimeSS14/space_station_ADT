using System.Numerics;
using Content.Server.ADT.Salvage.Systems;
using Content.Shared.ADT.Salvage.Components;
using Content.Shared.ADT.Segmented.Components;
using Content.Shared.ADT.SpaceWhale;
using Content.Shared.Buckle.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Random.Helpers;
using Content.Shared.Station.Components;
using Content.Shared.Stunnable;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.ADT.SpaceWhale;

public sealed partial class ADTSpaceWhaleSystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ADTShuttleShoveSystem _shove = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedGunSystem _gun = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedStunSystem _stun = default!;

    private const int RoarRange = 30;
    private const float RoarShake = 1f;
    private const float EntryTolerance = 1.5f;
    private const float CloseRunDistance = 8f;
    private const float MaxEntryProgress = 0.35f;
    private const float MinEntryAlignment = 0.85f;

    private static readonly TimeSpan RoarFlash = TimeSpan.FromSeconds(0.6);

    private readonly List<EntityUid> _riders = new();

    private void InitializeAttacks()
    {
        SubscribeLocalEvent<ADTSpaceWhaleComponent, ADTMegafaunaAttemptOpenFireEvent>(OnAttemptOpenFire);
        SubscribeLocalEvent<ADTSpaceWhaleComponent, ADTMegafaunaOpenFireEvent>(OnOpenFire);
    }

    public void StartFight(Entity<ADTSpaceWhaleComponent?> ent, EntityUid? aggressor = null)
    {
        if (!Resolve(ent, ref ent.Comp, false) || ent.Comp.Fighting || ent.Comp.Leaving || _mobState.IsDead(ent))
            return;

        ent.Comp.Fighting = true;
        ent.Comp.Overshooting = false;

        Roar((ent.Owner, ent.Comp));

        if (aggressor is { } target && TryComp<MegafaunaComponent>(ent, out var megafauna))
            _megafauna.TryAggro((ent.Owner, megafauna), target);

        _bossBar.Show(ent);
    }

    public bool IsFighting(EntityUid uid)
    {
        return TryComp<ADTSpaceWhaleComponent>(uid, out var whale) && whale.Fighting && !_mobState.IsDead(uid);
    }

    private void EndFight(Entity<ADTSpaceWhaleComponent> ent)
    {
        var whale = ent.Comp;

        FinishAttack(ent);

        whale.Fighting = false;
        whale.Enraged = false;
        whale.ForgetAt = null;
        whale.Prey = null;
        whale.PreyGrid = null;
        whale.Hunting = false;
        whale.WarnUntil = null;
        whale.WarnedLines = 0;
        whale.SlowedUntil = TimeSpan.Zero;

        CloseRift(whale);
        CloseWounds(ent);
        _bossBar.Hide(ent);
        _damageable.ClearAllDamage(ent.Owner);

        if (TryComp<ADTSegmentedComponent>(ent, out var segmented) && !whale.Leaving && !whale.InHyperspace)
            _segmented.Regrow((ent.Owner, segmented));

        if (whale.InHyperspace)
            QueueDel(ent);
    }

    private void Roar(Entity<ADTSpaceWhaleComponent> ent)
    {
        _audio.PlayPvs(ent.Comp.RoarSound, ent);
        _megafauna.FlashAndShakeScreens(ent, RoarRange, ent.Comp.FlashColor, RoarFlash, RoarShake);
    }

    private void OnAttemptOpenFire(Entity<ADTSpaceWhaleComponent> ent, ref ADTMegafaunaAttemptOpenFireEvent args)
    {
        var whale = ent.Comp;

        if (!whale.Fighting
            || whale.Leaving
            || whale.InHyperspace
            || whale.RiftAt != null
            || whale.Attack != ADTSpaceWhaleAttack.None)
        {
            args.Cancelled = true;
        }
    }

    private void OnOpenFire(Entity<ADTSpaceWhaleComponent> ent, ref ADTMegafaunaOpenFireEvent args)
    {
        var whale = ent.Comp;

        if (!whale.Enraged && _megafauna.GetHealth(ent) <= _megafauna.GetMaxHealth(ent) * whale.EnrageFraction)
        {
            whale.Enraged = true;
            Roar(ent);
        }

        var hasGrid = TryGetTargetGrid(ent, out var grid) && !HasComp<BecomesStationComponent>(grid.Owner);

        switch (PickAttack(ent, hasGrid))
        {
            case ADTSpaceWhaleAttack.Emerge:
                StartEmerge(ent, grid, args.Target, whale.Enraged ? 1 : 0);
                break;
            case ADTSpaceWhaleAttack.Spit:
                StartSpit(ent);
                break;
            case ADTSpaceWhaleAttack.Ram:
                StartRam(ent, grid);
                break;
        }
    }

    private ADTSpaceWhaleAttack PickAttack(Entity<ADTSpaceWhaleComponent> ent, bool hasGrid)
    {
        var submerged = IsSubmerged(ent);
        var weights = new Dictionary<ADTSpaceWhaleAttack, float>();

        foreach (var (attack, weight) in ent.Comp.AttackWeights)
        {
            if (weight <= 0f || attack == ADTSpaceWhaleAttack.None)
                continue;

            if (!hasGrid && attack != ADTSpaceWhaleAttack.Spit)
                continue;

            if (submerged && attack != ADTSpaceWhaleAttack.Emerge)
                continue;

            weights.Add(attack, weight);
        }

        if (weights.Count > 1)
            weights.Remove(ent.Comp.LastAttack);

        return weights.Count == 0 ? ADTSpaceWhaleAttack.None : _random.Pick(weights);
    }

    private void BeginAttack(Entity<ADTSpaceWhaleComponent> ent, ADTSpaceWhaleAttack attack)
    {
        ent.Comp.Attack = attack;
        ent.Comp.LastAttack = attack;
        ent.Comp.AttackStart = _timing.CurTime;
        ent.Comp.NextStep = _timing.CurTime;
        ent.Comp.Executing = false;
        ent.Comp.Passing = false;
        ent.Comp.Passed = false;
        ent.Comp.Overshooting = false;
    }

    private void FinishAttack(Entity<ADTSpaceWhaleComponent> ent)
    {
        var whale = ent.Comp;

        if (whale.Attack == ADTSpaceWhaleAttack.None)
            return;

        whale.Attack = ADTSpaceWhaleAttack.None;
        whale.Executing = false;
        whale.Passing = false;
        whale.StepsLeft = 0;
        whale.Struck.Clear();

        CloseSurface(whale);
        ClearCracks(whale);
        SetCharging(ent, false);

        if (TryComp<ADTMegafaunaAIComponent>(ent, out var ai))
            _megafauna.SetRangedCooldown((ent.Owner, ai), whale.Enraged ? whale.EnragedCooldown : whale.AttackCooldown);
    }

    private void UpdateAttack(Entity<ADTSpaceWhaleComponent> ent, TransformComponent xform)
    {
        var whale = ent.Comp;

        if (whale.Attack == ADTSpaceWhaleAttack.None)
            return;

        var gridLost = whale.Attack != ADTSpaceWhaleAttack.Spit
                       && (!TryComp<TransformComponent>(whale.AttackGrid, out var gridXform) || gridXform.MapUid != xform.MapUid);

        if (whale.Leaving || gridLost || _timing.CurTime > whale.AttackStart + whale.AttackTimeout)
        {
            FinishAttack(ent);
            return;
        }

        switch (whale.Attack)
        {
            case ADTSpaceWhaleAttack.Emerge:
                UpdateEmerge(ent, xform);
                break;
            case ADTSpaceWhaleAttack.Spit:
                UpdateSpit(ent, xform);
                break;
            case ADTSpaceWhaleAttack.Bite when whale.Passing:
                UpdatePass(ent, xform);
                break;
            case ADTSpaceWhaleAttack.Ram:
            case ADTSpaceWhaleAttack.Bite:
                UpdateLunge(ent);
                break;
        }
    }

    private void StartEmerge(Entity<ADTSpaceWhaleComponent> ent, Entity<MapGridComponent> grid, EntityUid target, int repeats)
    {
        var whale = ent.Comp;
        var matrix = _transform.GetInvWorldMatrix(grid.Owner);
        var goal = Vector2.Transform(_transform.GetMapCoordinates(target).Position, matrix);
        var approach = goal - Vector2.Transform(_transform.GetMapCoordinates(ent).Position, matrix);

        var direction = approach.Length() > CloseRunDistance
            ? Vector2.Normalize(approach)
            : _random.NextAngle().ToVec();

        ClearCracks(whale);

        whale.AttackGrid = grid;
        whale.RunStart = goal - direction * whale.EmergeLength / 2f;
        whale.RunEnd = goal + direction * whale.EmergeLength / 2f;

        SpawnCracks(whale, grid);

        if (whale.Cracks.Count == 0)
        {
            FinishAttack(ent);
            return;
        }

        BeginAttack(ent, ADTSpaceWhaleAttack.Emerge);
        whale.StepsLeft = repeats;

        _audio.PlayPvs(whale.RumbleSound, new EntityCoordinates(grid.Owner, goal));
    }

    private void SpawnCracks(ADTSpaceWhaleComponent whale, Entity<MapGridComponent> grid)
    {
        if (whale.CrackPrototypes.Count == 0)
            return;

        var area = Box2.FromTwoPoints(whale.RunStart, whale.RunEnd).Enlarged(whale.EmergeWidth);
        var run = whale.RunEnd - whale.RunStart;
        var size = grid.Comp.TileSize;

        for (var x = (int) MathF.Floor(area.Left / size); x <= area.Right / size; x++)
        {
            for (var y = (int) MathF.Floor(area.Bottom / size); y <= area.Top / size; y++)
            {
                var indices = new Vector2i(x, y);

                if (!_map.TryGetTileRef(grid, grid.Comp, indices, out var tile) || tile.Tile.IsEmpty)
                    continue;

                var coordinates = _map.GridTileToLocal(grid, grid.Comp, indices);
                var progress = Math.Clamp(Vector2.Dot(coordinates.Position - whale.RunStart, run) / run.LengthSquared(), 0f, 1f);

                if ((whale.RunStart + run * progress - coordinates.Position).Length() > whale.EmergeWidth)
                    continue;

                whale.Cracks.Add(Spawn(_random.Pick(whale.CrackPrototypes), coordinates));
            }
        }
    }

    private void ClearCracks(ADTSpaceWhaleComponent whale)
    {
        foreach (var crack in whale.Cracks)
        {
            QueueDel(crack);
        }

        whale.Cracks.Clear();
    }

    private void UpdateEmerge(Entity<ADTSpaceWhaleComponent> ent, TransformComponent xform)
    {
        var whale = ent.Comp;
        var now = _timing.CurTime;
        var position = Vector2.Transform(xform.LocalPosition, _transform.GetInvWorldMatrix(whale.AttackGrid));
        var run = whale.RunEnd - whale.RunStart;
        var length = run.Length();
        var direction = run / length;
        var progress = Vector2.Dot(position - whale.RunStart, direction);

        if (now >= whale.NextStep)
        {
            whale.NextStep = now + whale.RumbleInterval;
            Shake(new EntityCoordinates(whale.AttackGrid, whale.RunStart + run / 2f), whale.ShakeRange, _random.NextAngle().ToVec() * whale.RumbleStrength);
        }

        if (!whale.Executing)
        {
            if (now > whale.AttackStart + whale.EmergeTimeout)
            {
                FinishAttack(ent);
                return;
            }

            var lateral = Math.Abs(Vector2Helpers.Cross(direction, position - whale.RunStart));
            var heading = Vector2.TransformNormal(whale.Direction, _transform.GetInvWorldMatrix(whale.AttackGrid));

            if (now < whale.AttackStart + whale.EmergeTelegraph
                || lateral > EntryTolerance
                || progress < -EntryTolerance
                || progress > length * MaxEntryProgress
                || Vector2.Dot(heading, direction) < MinEntryAlignment)
            {
                return;
            }

            whale.Executing = true;
            whale.Struck.Clear();
            OpenSurface(whale, whale.AttackGrid, whale.RunStart + direction * progress, whale.RunEnd);

            _audio.PlayPvs(whale.BreachSound, ent);
            Shake(xform.Coordinates, whale.ShakeRange, whale.Direction * whale.ShakeStrength);
        }

        for (var i = whale.Cracks.Count - 1; i >= 0; i--)
        {
            var crack = whale.Cracks[i];

            if (TerminatingOrDeleted(crack))
            {
                whale.Cracks.RemoveAt(i);
                continue;
            }

            var coordinates = Transform(crack).Coordinates;

            if (Vector2.Dot(coordinates.Position - whale.RunStart, direction) > progress + whale.HeadReach)
                continue;

            if (whale.DustPrototype is { } dust)
                Spawn(dust, coordinates);

            QueueDel(crack);
            whale.Cracks.RemoveAt(i);
        }

        if (progress < length)
            return;

        CloseSurface(whale);

        if (whale.StepsLeft > 0
            && _megafauna.TryGetTarget(ent, out var target)
            && TryComp<MapGridComponent>(whale.AttackGrid, out var grid))
        {
            StartEmerge(ent, (whale.AttackGrid, grid), target.Value, whale.StepsLeft - 1);
            return;
        }

        PassThrough(whale, whale.AttackGrid);
        FinishAttack(ent);
    }

    private void StartSpit(Entity<ADTSpaceWhaleComponent> ent)
    {
        BeginAttack(ent, ADTSpaceWhaleAttack.Spit);

        ent.Comp.NextStep = _timing.CurTime + ent.Comp.SpitWindup;
        ent.Comp.StepsLeft = ent.Comp.Enraged ? ent.Comp.EnragedSpitCount : ent.Comp.SpitCount;
        SetCharging(ent, true);
    }

    private void UpdateSpit(Entity<ADTSpaceWhaleComponent> ent, TransformComponent xform)
    {
        var whale = ent.Comp;

        if (_timing.CurTime < whale.NextStep || IsSubmerged(ent))
            return;

        if (whale.StepsLeft <= 0
            || whale.SpitPrototype is not { } proto
            || !_megafauna.TryGetTarget(ent, out var target))
        {
            FinishAttack(ent);
            return;
        }

        whale.StepsLeft--;
        whale.NextStep = _timing.CurTime + whale.SpitInterval;

        var goal = _transform.GetMapCoordinates(target.Value).Position;
        var velocity = _physics.GetMapLinearVelocity(target.Value);
        var lead = (goal - xform.LocalPosition).Length() / whale.SpitSpeed;
        var direction = goal + velocity * lead - xform.LocalPosition;

        if (direction.LengthSquared() < 0.01f)
            direction = whale.Direction;

        direction = Vector2.Normalize(direction);

        var spit = Spawn(proto, new MapCoordinates(xform.LocalPosition + direction * whale.SpitOffset, xform.MapID));

        if (TryComp<ADTSpaceWhaleSpitComponent>(spit, out var comp))
            comp.Whale = ent.Owner;

        _gun.ShootProjectile(spit, direction, Vector2.Zero, ent.Owner, ent.Owner, whale.SpitSpeed);
        _audio.PlayPvs(whale.SpitSound, ent);

        if (whale.StepsLeft <= 0)
            FinishAttack(ent);
    }

    private void StartRam(Entity<ADTSpaceWhaleComponent> ent, Entity<MapGridComponent> grid)
    {
        BeginAttack(ent, ADTSpaceWhaleAttack.Ram);

        ent.Comp.AttackGrid = grid;
        ent.Comp.NextStep = _timing.CurTime + ent.Comp.RamWindup;
        SetCharging(ent, true);

        _audio.PlayPvs(ent.Comp.RoarSound, ent);

        WarnRiders(grid, ent.Comp.RamWarning);
    }

    private void UpdateLunge(Entity<ADTSpaceWhaleComponent> ent)
    {
        if (!ent.Comp.Executing && _timing.CurTime >= ent.Comp.NextStep)
            ent.Comp.Executing = true;
    }

    private void HitRam(Entity<ADTSpaceWhaleComponent> ent, EntityUid grid, MapCoordinates nose)
    {
        var whale = ent.Comp;
        Crash(ent, grid, nose, whale.RamRadius, whale.WallDamageFraction, whale.StructureDamageFraction, whale.RamPush);
        FinishAttack(ent);
    }

    private void Crash(
        Entity<ADTSpaceWhaleComponent> ent,
        EntityUid grid,
        MapCoordinates nose,
        float radius,
        float wallFraction,
        float structureFraction,
        float push)
    {
        var whale = ent.Comp;

        whale.Struck.Clear();
        StrikeMobs(ent, nose, radius);
        DamageStructures(ent, nose, radius, wallFraction, structureFraction, whale.Struck);

        _audio.PlayPvs(whale.RamSound, ent);
        Shake(_transform.ToCoordinates(nose), whale.ShakeRange * 2f, whale.Direction * whale.ShakeStrength * 2f);

        if (whale.DustPrototype is { } dust)
            Spawn(dust, nose);

        _shove.Shove(grid, whale.Direction * push, whale.PushDuration);

        CollectRiders(grid);

        foreach (var rider in _riders)
        {
            if (TryComp<BuckleComponent>(rider, out var buckle) && buckle.Buckled)
                continue;

            _stun.TryUpdateParalyzeDuration(rider, whale.RamStun);
        }
    }

    private void CollectRiders(EntityUid grid)
    {
        _riders.Clear();

        var query = EntityQueryEnumerator<MobStateComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var mobState, out var xform))
        {
            if (xform.GridUid == grid && mobState.CurrentState != MobState.Dead)
                _riders.Add(uid);
        }
    }

    private void SetCharging(EntityUid uid, bool charging)
    {
        _appearance.SetData(uid, ADTSpaceWhaleVisuals.Charging, charging);
    }
}
