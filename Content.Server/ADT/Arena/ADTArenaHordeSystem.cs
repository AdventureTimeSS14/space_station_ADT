using System.Numerics;
using Content.Shared.ADT.Arena;
using Content.Shared.ADT.Arena.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Maps;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Arena;

public sealed partial class ADTArenaHordeSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ADTArenaSystem _arena = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MovementSpeedModifierSystem _speed = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private TurfSystem _turf = default!;

    private static readonly TimeSpan HudInterval = TimeSpan.FromSeconds(0.5);
    private static readonly TimeSpan FlashTime = TimeSpan.FromSeconds(0.12);
    private static readonly TimeSpan StunTime = TimeSpan.FromSeconds(0.12);
    private static readonly TimeSpan BannerTime = TimeSpan.FromSeconds(3.5);
    private static readonly TimeSpan EndDelay = TimeSpan.FromSeconds(8);

    private const int MaxSoundsPerTick = 3;
    private const float VelocityTolerance = 0.04f;

    private readonly List<Survivor> _survivors = new();
    private readonly List<Survivor> _alive = new();
    private readonly List<Enemy> _enemies = new();

    private int _sounds;
    private int _gems;
    private EntityUid? _mergeGem;

    private readonly record struct Survivor(EntityUid Uid, ADTArenaHordeSurvivorComponent Comp, ADTArenaTeam Team, Vector2 Position);

    private readonly record struct Enemy(EntityUid Uid, ADTArenaHordeEnemyComponent Comp, PhysicsComponent Body, Vector2 Position);

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTArenaHordeRuleComponent, ADTArenaRoundStartedEvent>(OnRoundStarted);
        SubscribeLocalEvent<ADTArenaHordeRuleComponent, ADTArenaAvatarSpawnedEvent>(OnAvatarSpawned);
        SubscribeLocalEvent<ADTArenaHordeRuleComponent, ADTArenaGetInfoEvent>(OnGetInfo);
        SubscribeLocalEvent<ADTArenaHordeRuleComponent, ADTArenaAvatarStateEvent>(OnAvatarState);
        SubscribeLocalEvent<ADTArenaHordeRuleComponent, ADTArenaPlayerLeftEvent>(OnPlayerLeft);
        SubscribeLocalEvent<ADTArenaHordeRuleComponent, ADTArenaSessionEndingEvent>(OnSessionEnding);

        SubscribeNetworkEvent<ADTArenaHordePickEvent>(OnPick);
    }

    private void OnRoundStarted(Entity<ADTArenaHordeRuleComponent> ent, ref ADTArenaRoundStartedEvent args)
    {
        var rule = ent.Comp;

        rule.Running = false;
        rule.Finished = false;
        rule.Grid = null;
        rule.SpawnSpots.Clear();
        rule.Floor.Clear();
        rule.Blocked.Clear();
        rule.NextWave.Clear();
        rule.NextSwarm = 0;
        rule.Bombs.Clear();
        rule.BannerUntil = TimeSpan.Zero;

        if (!TryComp<ADTArenaSessionComponent>(ent, out var session) || session.Map is not { } map)
            return;

        rule.MapId = Transform(map).MapID;

        var grids = EntityQueryEnumerator<MapGridComponent, TransformComponent>();
        while (grids.MoveNext(out var grid, out var gridComp, out var xform))
        {
            if (xform.MapUid != map)
                continue;

            rule.Grid = grid;
            rule.InvGridMatrix = _transform.GetInvWorldMatrix(grid);

            var matrix = _transform.GetWorldMatrix(grid);

            foreach (var tile in _map.GetAllTiles(grid, gridComp))
            {
                if (_turf.IsTileBlocked(tile, CollisionGroup.Impassable))
                {
                    rule.Blocked.Add(tile.GridIndices);
                    continue;
                }

                rule.Floor.Add(tile.GridIndices);
                rule.SpawnSpots.Add(Vector2.Transform(new Vector2(tile.GridIndices.X + 0.5f, tile.GridIndices.Y + 0.5f), matrix));
            }

            break;
        }

        var now = _timing.CurTime;
        rule.StartedAt = now;
        rule.NextHud = now;
        rule.NextRelocate = now + TimeSpan.FromSeconds(1);
        rule.Running = rule.Grid != null && rule.SpawnSpots.Count > 0;
    }

    private void OnAvatarSpawned(Entity<ADTArenaHordeRuleComponent> ent, ref ADTArenaAvatarSpawnedEvent args)
    {
        var survivor = EnsureComp<ADTArenaHordeSurvivorComponent>(args.Avatar);
        survivor.Console = ent.Owner;
        survivor.Level = 1;
        survivor.Xp = 0;
        survivor.XpCarry = 0f;
        survivor.XpNext = XpFor(ent.Comp, 1);
        survivor.PendingLevels = 0;
        survivor.Choices.Clear();
        survivor.Upgrades.Clear();
        survivor.Upgrades[ent.Comp.StartingWeapon] = 1;
        survivor.NextFire.Clear();
        survivor.NextFire[ent.Comp.StartingWeapon] = _timing.CurTime + TimeSpan.FromSeconds(1);
        survivor.Downed = false;
        survivor.RevivalsUsed = 0;
        survivor.ReviveProgress = 0f;
        survivor.ReviveTime = ent.Comp.ReviveTime;

        Recalculate(ent.Comp, (args.Avatar, survivor));
        Dirty(args.Avatar, survivor);
    }

    private void OnGetInfo(Entity<ADTArenaHordeRuleComponent> ent, ref ADTArenaGetInfoEvent args)
    {
        if (!ent.Comp.Running)
            return;

        var left = ent.Comp.Duration - (float) (_timing.CurTime - ent.Comp.StartedAt).TotalSeconds;
        args.Info = Loc.GetString("adt-arena-info-horde", ("time", FormatTime(left)));
    }

    private void OnAvatarState(Entity<ADTArenaHordeRuleComponent> ent, ref ADTArenaAvatarStateEvent args)
    {
        args.Handled = true;

        if (!TryComp<ADTArenaHordeSurvivorComponent>(args.Avatar, out var survivor))
            return;

        survivor.Downed = args.State != MobState.Alive;
        survivor.ReviveProgress = 0f;
        Dirty(args.Avatar, survivor);

        if (survivor.Downed && ent.Comp.Running)
            _popup.PopupEntity(Loc.GetString("adt-arena-horde-down"), args.Avatar, PopupType.LargeCaution);

        CheckDefeat(ent);
    }

    private void OnPlayerLeft(Entity<ADTArenaHordeRuleComponent> ent, ref ADTArenaPlayerLeftEvent args)
    {
        CheckDefeat(ent);
    }

    private void OnSessionEnding(Entity<ADTArenaHordeRuleComponent> ent, ref ADTArenaSessionEndingEvent args)
    {
        ent.Comp.Running = false;
        ent.Comp.Bombs.Clear();
    }

    private void CheckDefeat(Entity<ADTArenaHordeRuleComponent> ent)
    {
        if (!ent.Comp.Running || ent.Comp.Finished || !TryComp<ADTArenaSessionComponent>(ent, out var session))
            return;

        var any = false;

        foreach (var avatar in session.Avatars.Values)
        {
            if (!HasComp<ADTArenaHordeSurvivorComponent>(avatar) || TerminatingOrDeleted(avatar))
                continue;

            any = true;

            if (_mobState.IsAlive(avatar))
                return;
        }

        if (any)
            Finish(ent, session, false);
    }

    private void Finish(Entity<ADTArenaHordeRuleComponent> ent, ADTArenaSessionComponent session, bool victory)
    {
        var rule = ent.Comp;
        var now = _timing.CurTime;

        rule.Finished = true;
        rule.Running = false;
        rule.Bombs.Clear();

        var elapsed = (float) (now - rule.StartedAt).TotalSeconds;

        session.RoundOver = true;
        session.EndAt = now + EndDelay;
        session.Banner = victory
            ? Loc.GetString("adt-arena-banner-horde-victory")
            : Loc.GetString("adt-arena-banner-horde-defeat", ("time", FormatTime(elapsed)));

        foreach (var avatar in session.Avatars.Values)
        {
            _audio.PlayEntity(victory ? rule.VictorySound : rule.DefeatSound, avatar, avatar);
        }

        var enemies = EntityQueryEnumerator<ADTArenaHordeEnemyComponent>();
        while (enemies.MoveNext(out var uid, out var enemy))
        {
            if (enemy.Console != ent.Owner)
                continue;

            if (victory)
            {
                enemy.Dead = true;
                QueueDel(uid);
                continue;
            }

            _physics.SetLinearVelocity(uid, Vector2.Zero);
        }

        var projectiles = EntityQueryEnumerator<ADTArenaHordeProjectileComponent>();
        while (projectiles.MoveNext(out var uid, out var projectile))
        {
            if (projectile.Console == ent.Owner)
                QueueDel(uid);
        }

        var turrets = EntityQueryEnumerator<ADTArenaHordeTurretComponent>();
        while (turrets.MoveNext(out var uid, out var turret))
        {
            if (turret.Console == ent.Owner)
                QueueDel(uid);
        }

        _arena.UpdateHud((ent.Owner, session));
    }

    private void OnPick(ADTArenaHordePickEvent msg, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is not { } avatar || !TryComp<ADTArenaHordeSurvivorComponent>(avatar, out var survivor))
            return;

        if (msg.Version != survivor.ChoiceVersion || msg.Choice < 0 || msg.Choice >= survivor.Choices.Count)
            return;

        if (survivor.Console is not { } console || !TryComp<ADTArenaHordeRuleComponent>(console, out var rule) || rule.Finished)
            return;

        var id = survivor.Choices[msg.Choice];

        if (!_prototypes.TryIndex(id, out var upgrade))
            return;

        var level = survivor.Upgrades.GetValueOrDefault(id);

        if (level >= upgrade.MaxLevel)
            return;

        if (upgrade.EvolvesFrom is { } baseId)
        {
            if (!CanEvolve(survivor, id))
                return;

            survivor.Upgrades.Remove(baseId);
            survivor.NextFire.Remove(baseId);
        }

        survivor.Upgrades[id] = level + 1;
        survivor.PendingLevels = Math.Max(0, survivor.PendingLevels - 1);

        if (level == 0 && upgrade.Weapon != null)
            survivor.NextFire[id] = _timing.CurTime + TimeSpan.FromSeconds(0.3);

        Recalculate(rule, (avatar, survivor));
        RollChoices(rule, (avatar, survivor));
        Dirty(avatar, survivor);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;

        var query = EntityQueryEnumerator<ADTArenaHordeRuleComponent, ADTArenaSessionComponent>();
        while (query.MoveNext(out var uid, out var rule, out var session))
        {
            if (!rule.Running || rule.Finished || session.StartAt != null)
                continue;

            UpdateSession((uid, rule), session, frameTime, now);
        }
    }

    private void UpdateSession(Entity<ADTArenaHordeRuleComponent> ent, ADTArenaSessionComponent session, float frameTime, TimeSpan now)
    {
        var rule = ent.Comp;
        var elapsed = (float) (now - rule.StartedAt).TotalSeconds;

        _sounds = 0;

        CollectSurvivors(session);
        CollectEnemies(ent.Owner);

        if (elapsed >= rule.Duration)
        {
            Finish(ent, session, true);
            return;
        }

        if (_alive.Count > 0)
        {
            UpdateSpawns(ent, session, elapsed, now);
            UpdateEnemies(rule, now);
            UpdateContact(rule, now);

            if (rule.Finished)
                return;

            UpdateWeapons(ent, session, now);
            UpdateTurrets(ent, session, now);
        }
        else
        {
            foreach (var enemy in _enemies)
            {
                SetVelocity(enemy, Vector2.Zero);
            }
        }

        UpdateProjectiles(ent, session, now);
        UpdateBombs(ent, session, now);
        UpdatePickups(ent, now);
        UpdateRevive(rule, frameTime);
        UpdateRegen(rule, now);

        if (now >= rule.NextRelocate)
        {
            rule.NextRelocate = now + TimeSpan.FromSeconds(1);
            Relocate(rule);
        }

        UpdateCamera(session);

        if (rule.BannerUntil != TimeSpan.Zero && now >= rule.BannerUntil)
        {
            rule.BannerUntil = TimeSpan.Zero;
            session.Banner = string.Empty;
            rule.NextHud = now;
        }

        if (now < rule.NextHud)
            return;

        rule.NextHud = now + HudInterval;
        _arena.UpdateHud((ent.Owner, session));
    }

    private void CollectSurvivors(ADTArenaSessionComponent session)
    {
        _survivors.Clear();
        _alive.Clear();

        foreach (var (team, avatar) in session.Avatars)
        {
            if (TerminatingOrDeleted(avatar) || !TryComp<ADTArenaHordeSurvivorComponent>(avatar, out var comp))
                continue;

            var survivor = new Survivor(avatar, comp, team, _transform.GetWorldPosition(avatar));

            _survivors.Add(survivor);

            if (!_mobState.IsAlive(avatar))
                continue;

            _alive.Add(survivor);

            if (TryComp<PhysicsComponent>(avatar, out var body) && body.LinearVelocity.LengthSquared() > 0.04f)
                comp.Facing = body.LinearVelocity.Normalized();
        }
    }

    private void CollectEnemies(EntityUid console)
    {
        _enemies.Clear();

        var query = EntityQueryEnumerator<ADTArenaHordeEnemyComponent, PhysicsComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var comp, out var body, out var xform))
        {
            if (comp.Console != console || comp.Dead)
                continue;

            _enemies.Add(new Enemy(uid, comp, body, _transform.GetWorldPosition(xform)));
        }
    }

    private void SetVelocity(Enemy enemy, Vector2 velocity)
    {
        if ((enemy.Body.LinearVelocity - velocity).LengthSquared() < VelocityTolerance)
            return;

        _physics.SetLinearVelocity(enemy.Uid, velocity, body: enemy.Body);
    }

    private void UpdateCamera(ADTArenaSessionComponent session)
    {
        if (session.Camera is not { } camera || _survivors.Count == 0)
            return;

        var sum = Vector2.Zero;
        var list = _alive.Count > 0 ? _alive : _survivors;

        foreach (var survivor in list)
        {
            sum += survivor.Position;
        }

        var target = sum / list.Count;

        if ((_transform.GetWorldPosition(camera) - target).LengthSquared() > 0.0625f)
            _transform.SetWorldPosition(camera, target);
    }

    private void ShowBanner(Entity<ADTArenaHordeRuleComponent> ent, ADTArenaSessionComponent session, string text)
    {
        session.Banner = text;
        ent.Comp.BannerUntil = _timing.CurTime + BannerTime;
        ent.Comp.NextHud = _timing.CurTime;
    }

    private void Heal(ADTArenaHordeRuleComponent rule, EntityUid uid, float amount)
    {
        if (amount <= 0f || !_prototypes.TryIndex(rule.DamageType, out var type))
            return;

        _damageable.TryChangeDamage(uid, new DamageSpecifier(type, FixedPoint2.New(-amount)), true, false);
    }

    private Vector2i ToTile(ADTArenaHordeRuleComponent rule, Vector2 position)
    {
        var local = Vector2.Transform(position, rule.InvGridMatrix);
        return new Vector2i((int) MathF.Floor(local.X), (int) MathF.Floor(local.Y));
    }

    private Survivor? NearestAlive(Vector2 position, out float distanceSquared)
    {
        Survivor? best = null;
        distanceSquared = float.MaxValue;

        foreach (var survivor in _alive)
        {
            var distance = (survivor.Position - position).LengthSquared();

            if (distance >= distanceSquared)
                continue;

            distanceSquared = distance;
            best = survivor;
        }

        return best;
    }

    private static int XpFor(ADTArenaHordeRuleComponent rule, int level)
    {
        var xp = rule.XpBase + rule.XpPerLevel * (level - 1);

        if (level >= 20)
            xp += (level - 19) * 6;

        return xp;
    }

    private static string FormatTime(float seconds)
    {
        var total = Math.Max(0, (int) MathF.Ceiling(seconds));
        return $"{total / 60:00}:{total % 60:00}";
    }

    private bool TryPlaySound(SoundSpecifier? sound, EntityUid uid)
    {
        if (sound == null || _sounds >= MaxSoundsPerTick)
            return false;

        _sounds++;
        _audio.PlayPvs(sound, uid);
        return true;
    }
}
