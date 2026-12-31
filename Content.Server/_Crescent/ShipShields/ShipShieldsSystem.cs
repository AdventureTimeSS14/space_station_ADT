using Content.Server.Power.Components;
using Content.Shared._Mono.Weapons.Ranged.Components;
using Content.Shared._Mono.Weapons.Hitscan.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Explosion.Components;
using Content.Shared.Weapons.Hitscan.Components;
using Content.Shared.Weapons.Hitscan.Events;
using Content.Server._Mono.FireControl; // Forge
using Content.Shared._Crescent.ShipShields;
using Content.Shared._Mono.SpaceArtillery;
using Content.Shared.Physics;
using Content.Shared.Projectiles;
using Robust.Server.GameObjects;
using Robust.Server.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Collision.Shapes;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Timing; // LuaM
using System.Numerics;
using Content.Server._Crescent.ShipShields.Components;

namespace Content.Server._Crescent.ShipShields;

public sealed partial class ShipShieldsSystem : EntitySystem
{
    private const string ShipShieldPrototype = "ShipShield";

    private const float EmitterUpdateRate = 1.5f;
    private const int ShieldChainVertices = 64; // LuaM

    [Dependency] private SharedTransformSystem _transformSystem = default!;
    [Dependency] private FixtureSystem _fixtureSystem = default!;
    [Dependency] private PhysicsSystem _physicsSystem = default!;
    [Dependency] private PvsOverrideSystem _pvsSys = default!;
    [Dependency] private FireControlSystem _fireControl = default!; // Forge
    [Dependency] private IGameTiming _timing = default!; // LuaM
    [Dependency] private DamageableSystem _damageable = default!;

    private EntityQuery<ProjectileComponent> _projectileQuery;
    private EntityQuery<ShipWeaponProjectileComponent> _shipWeaponProjectileQuery;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        UpdateShieldVisuals(); // LuaM

        var query = EntityQueryEnumerator<ShipShieldEmitterComponent, ApcPowerReceiverComponent>();
        while (query.MoveNext(out var uid, out var emitter, out var power))
        {
            // LuaM Start
            var transform = Transform(uid);
            var parent = transform.GridUid;
            var disabled = !power.Powered || !transform.Anchored || parent == null ||
                           HasComp<ShipShieldDisabledGridComponent>(parent);

            if (emitter.Damage >= emitter.DamageLimit && !emitter.Recharging)
                emitter.OverloadAccumulator = emitter.DamageOverloadTimePunishment;

            if (disabled || emitter.Damage >= emitter.DamageLimit || CalculateLoadDamage(emitter) >= emitter.MaxDraw)
                emitter.Recharging = true;

            if (emitter.Shielded is { } previous &&
                (parent != previous || emitter.Recharging || emitter.OverloadAccumulator > 0))
            {
                DropEmitterShield(uid, emitter);
                RefreshShieldConsoles(previous);
                _audio.PlayGlobal(emitter.PowerDownSound, _station.GetInOwningStation(uid), true, emitter.PowerDownSound.Params);
            }

            emitter.OverloadAccumulator = Math.Max(0, emitter.OverloadAccumulator - frameTime);
            emitter.Accumulator += frameTime;
            if (emitter.Accumulator < EmitterUpdateRate)
                continue;

            emitter.Accumulator -= EmitterUpdateRate;
            var rate = emitter.HealPerSecond * (emitter.Recharging ? emitter.UnpoweredBonus : 1f);
            emitter.Damage = Math.Max(0, emitter.Damage - rate * EmitterUpdateRate);
            if (!disabled && emitter.Damage == 0)
                emitter.Recharging = false;

            AdjustEmitterLoad(uid, emitter, power);
            if (parent == null)
                continue;

            if (!disabled && !emitter.Recharging && emitter.OverloadAccumulator <= 0 && emitter.Shield == null)
            {
                var shield = ShieldEntity(parent.Value, uid);
                if (shield != EntityUid.Invalid)
                {
                    emitter.Shield = shield;
                    emitter.Shielded = parent.Value;
                    _audio.PlayGlobal(emitter.PowerUpSound, _station.GetInOwningStation(uid), true, emitter.PowerUpSound.Params);
                }
            }

            var consoleState = GetConsoleState(parent.Value, emitter);
            if (emitter.LastConsoleState != consoleState)
            {
                emitter.LastConsoleState = consoleState;
                RefreshShieldConsoles(parent.Value);
            }
            // LuaM End
        }
    }

    // LuaM Start
    private void UpdateShieldVisuals()
    {
        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<ShipShieldVisualsComponent, ShipShieldComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var visuals, out var shield, out var xform))
        {
            if (visuals.ShatterStart != null)
            {
                if (ShipShieldVisualsProgress.IsShatterFinished(visuals, now))
                    TryQueueDel(uid);
                continue;
            }

            // Tile removal detaches every child on that tile, even with GridTraversal off.
            // Reattach outside the transform event to avoid modifying the tile lookup during iteration.
            if (xform.ParentUid == shield.Shielded || TerminatingOrDeleted(uid))
                continue;

            if (TerminatingOrDeleted(shield.Shielded) ||
                !TryComp<MapGridComponent>(shield.Shielded, out var grid) ||
                !TryComp<ShipShieldedComponent>(shield.Shielded, out var owner) || owner.Shield != uid)
            {
                TryQueueDel(uid);
                continue;
            }

            _transformSystem.SetCoordinates(uid, xform,
                new EntityCoordinates(shield.Shielded, grid.LocalAABB.Center), rotation: Angle.Zero);
        }
    }

    private void RefreshShieldConsoles(EntityUid grid)
    {
        if (!TerminatingOrDeleted(grid))
            _fireControl.RefreshConsolesOnGrid(grid);
    }

    private void DropEmitterShield(EntityUid uid, ShipShieldEmitterComponent emitter)
    {
        if (emitter.Shielded is { } grid && TryComp<ShipShieldedComponent>(grid, out var active)
            && active.Source == uid && active.Shield == emitter.Shield)
            UnshieldEntity(grid, active);

        emitter.Shielded = null;
        emitter.Shield = null;
    }

    private void OnFieldShutdown(Entity<ShipShieldComponent> ent, ref ComponentShutdown args)
    {
        // Old shatter animations may finish after another generator has taken over.
        var grid = ent.Comp.Shielded;
        if (!TryComp<ShipShieldedComponent>(grid, out var owner) || owner.Shield != ent.Owner)
            return;

        if (TryComp<ShipShieldEmitterComponent>(owner.Source, out var emitter) && emitter.Shield == ent.Owner)
        {
            emitter.Shielded = null;
            emitter.Shield = null;
        }

        if (!TerminatingOrDeleted(grid))
        {
            RemComp<ShipShieldedComponent>(grid);
            RefreshShieldConsoles(grid);
        }
    }
    // LuaM End

    public override void Initialize()
    {
        base.Initialize();
        _projectileQuery = GetEntityQuery<ProjectileComponent>();
        _shipWeaponProjectileQuery = GetEntityQuery<ShipWeaponProjectileComponent>();

        SubscribeLocalEvent<ShipShieldComponent, PreventCollideEvent>(OnPreventCollide);
        // LuaM Start
        SubscribeLocalEvent<ShipShieldComponent, StartCollideEvent>(OnCollide);
        SubscribeLocalEvent<ShipShieldComponent, ComponentShutdown>(OnFieldShutdown);
        SubscribeLocalEvent<ShipShieldComponent, HitscanRaycastStrikeEvent>(OnLaserStrike);
        // LuaM End
        SubscribeLocalEvent<ShipShieldEmitterComponent, ComponentShutdown>(OnEmitterShutdown); // Mono

        InitializeCommands();
        InitializeEmitters();
    }

    // LuaM Start
    private bool CanIntercept(ShipShieldComponent shield, EntityUid other)
    {
        return _shipWeaponProjectileQuery.HasComp(other) &&
               _projectileQuery.TryComp(other, out var projectile) && !projectile.ProjectileSpent &&
               (!TryComp<ProjectileGridPhaseComponent>(other, out var phase) || phase.SourceGrid != shield.Shielded);
    }

    private void OnPreventCollide(EntityUid uid, ShipShieldComponent shield, ref PreventCollideEvent args)
    {
        // Robust can query a potential contact before the projectile actually reaches the field.
        if (!CanIntercept(shield, args.OtherEntity))
            args.Cancelled = true;
    }

    private void OnCollide(Entity<ShipShieldComponent> ent, ref StartCollideEvent args)
    {
        if (args.OtherFixtureId != SharedProjectileSystem.ProjectileFixture || !CanIntercept(ent.Comp, args.OtherEntity) ||
            !TryComp<ShipShieldedComponent>(ent.Comp.Shielded, out var active) || active.Shield != ent.Owner)
            return;

        var projectile = Comp<ProjectileComponent>(args.OtherEntity);
        projectile.ProjectileSpent = true;
        if (ent.Comp.Source is { } source)
        {
            var ev = new ShieldDeflectedEvent(args.OtherEntity, projectile);
            RaiseLocalEvent(source, ref ev);
        }
        QueueDel(args.OtherEntity);
    }

    private void OnLaserStrike(Entity<ShipShieldComponent> ent, ref HitscanRaycastStrikeEvent args)
    {
        if (!TryComp<ShipShieldEmitterComponent>(ent.Comp.Source, out var emitter) || emitter.Shield != ent.Owner)
            return;

        var beam = args.Data.Hitscan;
        if (TryComp<HitscanBasicDamageComponent>(beam, out var damage))
            emitter.Damage += (float) (damage.Damage * _damageable.UniversalHitscanDamageModifier).GetTotal();

        if (TryComp<HitscanSpawnEntityComponent>(beam, out var spawn) &&
            _prototypeManager.TryIndex(spawn.SpawnedEntity, out var proto) &&
            proto.TryComp<ExplosiveComponent>(out var explosive, Factory) &&
            _prototypeManager.TryIndex(explosive.ExplosionType, out var type))
        {
            emitter.Damage += explosive.TotalIntensity * (float) type.DamagePerIntensity.GetTotal();
        }
    }
    // LuaM End

    private static (EntityUid Grid, bool Online, int Percent, bool Overloaded) GetConsoleState(EntityUid grid, ShipShieldEmitterComponent emitter) // LuaM
    {
        var limit = emitter.DamageLimit > 0 ? emitter.DamageLimit : 1f;
        var percent = (int) MathF.Round(Math.Clamp(1f - emitter.Damage / limit, 0f, 1f) * 100f);
        return (grid, emitter.Shield != null, percent, emitter.OverloadAccumulator > 0);
    }

    private void OnEmitterShutdown(EntityUid uid, ShipShieldEmitterComponent emitter, ComponentShutdown args) // Mono
    {
        var parent = Transform(uid).GridUid; // Forge-Change

        // LuaM Start
        DropEmitterShield(uid, emitter);
        if (parent is { } grid)
            RefreshShieldConsoles(grid);
        // LuaM End
    }

    /// <summary>
    /// Produces a shield around a grid entity, if it doesn't already exist.
    /// </summary>
    /// <param name="entity">The entity being shielded.</param>
    /// <param name="mapGrid">The map grid component of the entity being shielded.</param>
    /// <param name="source">A shield generator or similar providing the shield for the entity</param>
    /// <returns>The shield entity.</returns>
    private EntityUid ShieldEntity(EntityUid entity, EntityUid? source = null, MapGridComponent? mapGrid = null)
    {
        if (TryComp<ShipShieldedComponent>(entity, out var existingShielded))
            return source == null || existingShielded.Source == source ? existingShielded.Shield : EntityUid.Invalid; // LuaM

        if (!Resolve(entity, ref mapGrid, false) || HasComp<ShipShieldDisabledGridComponent>(entity))
            return EntityUid.Invalid;

        var shield = SpawnAttachedTo(ShipShieldPrototype, new EntityCoordinates(entity, mapGrid.LocalAABB.Center)); // LuaM
        var shieldPhysics = EnsureComp<PhysicsComponent>(shield);
        var shieldComp = EnsureComp<ShipShieldComponent>(shield);
        shieldComp.Shielded = entity;
        shieldComp.Source = source;

        // Copy shield color from the generator to the shield visuals
        var shieldVisuals = EnsureComp<ShipShieldVisualsComponent>(shield);
        // LuaM Start: initialize shader animation state.
        shieldVisuals.FormStart = _timing.CurTime; // LuaM
        shieldVisuals.ShatterStart = null; // LuaM
        if (source != null && TryComp<ShipShieldEmitterComponent>(source.Value, out var emitter))
        {
            var color = emitter.ShieldColor;
            if (color.A >= 1f)
                color = color.WithAlpha(0.92f);
            shieldVisuals.ShieldColor = color;
        }
        Dirty(shield, shieldVisuals);
        // LuaM End

        var chain = GenerateOvalFixture(shield, "shield", shieldPhysics, mapGrid, shieldVisuals.Padding);

        List<Vector2> roughPoly = new();

        var interval = chain.Count / PhysicsConstants.MaxPolygonVertices;

        int i = 0;

        while (i < PhysicsConstants.MaxPolygonVertices)
        {
            roughPoly.Add(chain.Vertices[i * interval]);
            i++;
        }

        var internalPoly = new PolygonShape();
        internalPoly.Set(roughPoly);

        _fixtureSystem.TryCreateFixture(shield, internalPoly, "internalShield",
            hard: false, // LuaM: incoming explosives must not also trigger against the field.
            collisionLayer: (int) (CollisionGroup.BulletImpassable | CollisionGroup.ShipShield),
            body: shieldPhysics);

        _physicsSystem.WakeBody(shield, body: shieldPhysics);
        _physicsSystem.SetSleepingAllowed(shield, shieldPhysics, false);

        _pvsSys.AddGlobalOverride(shield);

        var shieldedComp = EnsureComp<ShipShieldedComponent>(entity);
        shieldedComp.Shield = shield;
        shieldedComp.Source = source;

        return shield;
    }

    private bool UnshieldEntity(EntityUid uid, ShipShieldedComponent? component = null)
    {
        if (!Resolve(uid, ref component, false))
            return false;

        // LuaM Start: keep the visual entity briefly for the shatter animation.
        var shield = component.Shield;
        if (TryComp<ShipShieldEmitterComponent>(component.Source, out var source) && source.Shield == shield)
        {
            source.Shielded = null;
            source.Shield = null;
        }
        RemComp<ShipShieldedComponent>(uid);

        if (TryComp<ShipShieldVisualsComponent>(shield, out var visuals) && visuals.ShatterStart == null) // LuaM
        {
            visuals.ShatterStart = _timing.CurTime; // LuaM
            Dirty(shield, visuals);
            _physicsSystem.SetCanCollide(shield, false); // Keep the visual fixtures without allowing further hits.
            return true;
        }

        TryQueueDel(shield);
        // LuaM End
        return true;
    }

    private ChainShape GenerateOvalFixture(EntityUid uid, string name, PhysicsComponent physics, MapGridComponent mapGrid, float padding)
    {
        float radius;
        float scale;
        var scaleX = true;

        var height = mapGrid.LocalAABB.Height + padding;
        var width = mapGrid.LocalAABB.Width + padding;

        if (width > height)
        {
            radius = 0.5f * height;
            scale = width / height;
        }
        else
        {
            radius = 0.5f * width;
            scale = height / width;
            scaleX = false;
        }

        var chain = new ChainShape();

        Span<Vector2> vertices = stackalloc Vector2[ShieldChainVertices + 1]; // LuaM: CreateLoop(radius) > oval vertices with closing edge
        var arcLength = MathF.PI * 2f / ShieldChainVertices;
        for (var i = 0; i < ShieldChainVertices; i++)
        {
            var vertex = new Vector2(MathF.Cos(arcLength * i) * radius, MathF.Sin(arcLength * i) * radius);
            if (scaleX)
                vertex.X *= scale;
            else
                vertex.Y *= scale;

            vertices[i] = vertex;
        }

        vertices[ShieldChainVertices] = vertices[0];
        chain.CreateLoop(vertices);

        _fixtureSystem.TryCreateFixture(uid, chain, name,
            hard: false,
            collisionLayer: (int)CollisionGroup.BulletImpassable, // Mono - Only blocks bullets
            body: physics);

        return chain;
    }

    [ByRefEvent]
    public record struct ShieldDeflectedEvent(EntityUid Deflected, ProjectileComponent Projectile)
    {

    }
}
