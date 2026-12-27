using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._Crescent.ShipShields.Components;
using Content.Server._Mono.FireControl;
using Content.Server._Mono.Projectiles.TargetGuided;
using Content.Server._Mono.Projectiles.TargetSeeking;
using Content.Server._Mono.AmmoLoader;
using Content.Server.Weapons.Ranged.Systems;
using Content.Shared._Mono.AmmoLoader;
using Content.Shared._Mono.Weapons.Ranged.Components;
using Content.Shared.Weapons.Hitscan.Events;
using Content.Shared._Crescent.ShipShields;
using Content.Shared._Mono.FireControl;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Projectiles;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests.ADT.ShipWeapons;

/// <summary>
/// Checks the ship weapons ported from Monolith: a gunnery server picks up the turrets of its grid,
/// a gunnery console connects to it and fires them, a shield generator shields its grid.
/// </summary>
[TestFixture]
[TestOf(typeof(FireControlSystem))]
public sealed class FireControlTest : GameTest
{
    private const string ServerProto = "GunneryServerHigh";
    private const string ConsoleProto = "ComputerGunneryConsole";
    private const string TurretProto = "WeaponTurretAK570";
    private const string ShieldGeneratorProto = "ShieldGeneratorSmall";

    private Entity<MapGridComponent> _grid;

    private async Task CreateShip()
    {
        var map = await Pair.CreateTestMap();

        await Pair.Server.WaitPost(() =>
        {
            var mapSystem = SEntMan.System<SharedMapSystem>();
            _grid = map.Grid;

            var tiles = new List<(Vector2i, Tile)>();
            for (var x = -4; x <= 4; x++)
            {
                for (var y = -4; y <= 4; y++)
                {
                    tiles.Add((new Vector2i(x, y), map.Tile.Tile));
                }
            }

            mapSystem.SetTiles(_grid.Owner, _grid.Comp, tiles);
        });
    }

    private EntityUid SpawnPowered(string id, Vector2 position)
    {
        var uid = SSpawnAtPosition(id, new EntityCoordinates(_grid, position));
        SEntMan.System<SharedPowerReceiverSystem>().SetNeedsPower(uid, false);
        return uid;
    }

    [Test]
    public async Task ConsoleFiresServerWeapons()
    {
        await CreateShip();

        EntityUid server = default, console = default, turret = default;
        await Pair.Server.WaitPost(() =>
        {
            turret = SSpawnAtPosition(TurretProto, new EntityCoordinates(_grid, new Vector2(-3.5f, 3.5f)));
            server = SpawnPowered(ServerProto, new Vector2(0.5f, -3.5f));
            console = SpawnPowered(ConsoleProto, new Vector2(1.5f, -3.5f));
        });

        await RunTicksSync(10);

        var serverComp = SComp<FireControlServerComponent>(server);
        var fireControl = SEntMan.System<FireControlSystem>();
        Assert.Multiple(() =>
        {
            Assert.That(serverComp.Controlled, Does.Contain(turret), "The server didn't pick up the turret of its grid");
            Assert.That(serverComp.UsedProcessingPower, Is.EqualTo(fireControl.GetProcessingPowerCost(turret)));
            Assert.That(SComp<FireControlConsoleComponent>(console).ConnectedServer, Is.EqualTo(server));
        });

        await Pair.Server.WaitAssertion(() =>
        {
            var containers = SEntMan.System<SharedContainerSystem>();
            Assert.That(containers.TryGetContainer(turret, "gun_magazine", out var slot), "The turret has no magazine slot");
            var magazine = slot!.ContainedEntities.Single();
            Assert.That(SComp<BallisticAmmoProviderComponent>(magazine).InfiniteUnspawned, "Ship ammo loaders should never run dry");
        });

        await Pair.Server.WaitPost(() =>
        {
            // straight up from the turret, away from everything on the grid
            var target = SEntMan.GetNetCoordinates(new EntityCoordinates(_grid, new Vector2(-3.5f, 80f)));
            fireControl.FireWeapons(server, [SEntMan.GetNetEntity(turret)], target);
        });

        await RunTicksSync(5);

        Assert.Multiple(() =>
        {
            Assert.That(SComp<FireControllableComponent>(turret).LastShot, Is.GreaterThan(TimeSpan.Zero),
                "The turret didn't fire through the gunnery server");
            Assert.That(ShotsFiredBy(turret), Is.GreaterThan(0), "No shell left the turret");
        });
    }

    private int ShotsFiredBy(EntityUid gun)
    {
        var count = 0;
        var query = SEntMan.EntityQueryEnumerator<ProjectileComponent>();
        while (query.MoveNext(out var uid, out var projectile))
        {
            if (projectile.Weapon == gun)
            {
                Assert.That(SComp<ProjectileGridPhaseComponent>(uid).SourceGrid, Is.EqualTo(_grid.Owner));
                count++;
            }
        }

        return count;
    }

    [Test]
    public async Task ServerReleasesWeaponsWhenRemoved()
    {
        await CreateShip();

        EntityUid server = default, turret = default;
        await Pair.Server.WaitPost(() =>
        {
            turret = SSpawnAtPosition(TurretProto, new EntityCoordinates(_grid, new Vector2(-3.5f, 3.5f)));
            server = SpawnPowered(ServerProto, new Vector2(0.5f, -3.5f));
        });

        await RunTicksSync(10);
        Assert.That(SComp<FireControlServerComponent>(server).Controlled, Does.Contain(turret));

        // the server has a backup battery, so losing the power net isn't enough
        await Pair.Server.WaitPost(() =>
        {
            var target = SEntMan.GetNetCoordinates(new EntityCoordinates(_grid, new Vector2(-3.5f, 80f)));
            SEntMan.System<FireControlSystem>().FireWeapons(server, [SEntMan.GetNetEntity(turret)], target);
            SDeleteNow(server);
        });

        await RunTicksSync(10);

        Assert.That(SComp<FireControllableComponent>(turret).ControllingServer, Is.Null);
        Assert.That(ShotsFiredBy(turret), Is.Zero, "A pending burst fired after the server disconnected");
    }

    // LuaM Start
    [Test]
    public async Task UnmountReleasesCapacityAndCancelsPendingShot()
    {
        await CreateShip();
        EntityUid server = default, first = default, second = default;
        await Server.WaitPost(() => server = SpawnPowered(ServerProto, new Vector2(0.5f, -3.5f)));
        await RunTicksSync(10);

        var control = SComp<FireControlServerComponent>(server);
        var fire = SEntMan.System<FireControlSystem>();
        await Server.WaitPost(() =>
        {
            first = SSpawnAtPosition(TurretProto, new EntityCoordinates(_grid, new Vector2(-1.5f, 3.5f)));
            control.ProcessingPower = fire.GetProcessingPowerCost(first);
            second = SSpawnAtPosition(TurretProto, new EntityCoordinates(_grid, new Vector2(1.5f, 3.5f)));
        });
        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(control.Controlled, Is.EquivalentTo(new[] { first }));
            Assert.That(SComp<FireControllableComponent>(second).ControllingServer, Is.Null);
            var target = SEntMan.GetNetCoordinates(new EntityCoordinates(_grid, new Vector2(-1.5f, 80f)));
            fire.FireWeapons(server, [SEntMan.GetNetEntity(first)], target);
            SEntMan.System<SharedTransformSystem>().Unanchor(first);
        });
        await RunTicksSync(10);

        Assert.That(ShotsFiredBy(first), Is.Zero);
        Assert.That(SComp<FireControllableComponent>(first).ControllingServer, Is.Null);
        Assert.That(SComp<FireControllableComponent>(second).ControllingServer, Is.EqualTo(server));
        Assert.That(control.Controlled, Is.EquivalentTo(new[] { second }));
        Assert.That(control.UsedProcessingPower, Is.EqualTo(control.ProcessingPower));
        await Server.WaitPost(() => SDeleteNow(second));
        Assert.That(control.Controlled, Is.Empty);
        Assert.That(control.UsedProcessingPower, Is.Zero);
    }
    // LuaM End

    [Test]
    public async Task ShieldGeneratorShieldsGrid()
    {
        await CreateShip();

        EntityUid generator = default;
        await Pair.Server.WaitPost(() => generator = SpawnPowered(ShieldGeneratorProto, new Vector2(0.5f, 0.5f)));

        // the emitter updates every 1.5 seconds
        await RunSeconds(2);

        var emitter = SComp<ShipShieldEmitterComponent>(generator);
        Assert.Multiple(() =>
        {
            Assert.That(emitter.Shield, Is.Not.Null, "The generator didn't raise a shield");
            Assert.That(SEntMan.HasComponent<ShipShieldedComponent>(_grid), "The grid isn't marked as shielded");
        });

        // overload it
        await Pair.Server.WaitPost(() => emitter.Damage = emitter.DamageLimit * 2);
        await RunSeconds(2);

        Assert.Multiple(() =>
        {
            Assert.That(emitter.Shield, Is.Null, "An overloaded generator kept its shield up");
            Assert.That(SEntMan.HasComponent<ShipShieldedComponent>(_grid), Is.False);
        });
    }

    // LuaM Start
    [Test]
    public async Task SpareGeneratorDoesNotRemoveActiveShield()
    {
        await CreateShip();
        EntityUid first = default, second = default;
        await Pair.Server.WaitPost(() =>
        {
            first = SpawnPowered(ShieldGeneratorProto, new Vector2(0.5f, 0.5f));
            second = SpawnPowered(ShieldGeneratorProto, new Vector2(2.5f, 0.5f));
        });
        await RunSeconds(2);

        var field = SComp<ShipShieldedComponent>(_grid);
        var owner = field.Source!.Value;
        var spare = owner == first ? second : first;
        var shield = field.Shield;
        Assert.That(SComp<ShipShieldEmitterComponent>(spare).Shield, Is.Null);
        await Pair.Server.WaitPost(() => SDeleteNow(spare));
        await RunTicksSync(3);
        Assert.That(SComp<ShipShieldedComponent>(_grid).Shield, Is.EqualTo(shield));

        await Pair.Server.WaitPost(() => SDeleteNow(shield));
        await RunSeconds(2);
        Assert.That(SComp<ShipShieldedComponent>(_grid).Shield, Is.Not.EqualTo(shield));
    }

    [Test]
    public async Task DisabledGridDropsShieldAndCanRecover()
    {
        await CreateShip();
        EntityUid generator = default;
        await Pair.Server.WaitPost(() => generator = SpawnPowered(ShieldGeneratorProto, new Vector2(0.5f, 0.5f)));
        await RunSeconds(2);
        var emitter = SComp<ShipShieldEmitterComponent>(generator);
        var shield = emitter.Shield!.Value;

        await Pair.Server.WaitPost(() => SEntMan.AddComponent<ShipShieldDisabledGridComponent>(_grid));
        await RunTicksSync(2);
        Assert.That(emitter.Shield, Is.Null);
        Assert.That(SComp<ShipShieldVisualsComponent>(shield).ShatterStart, Is.Not.Null);
        Assert.That(SComp<Robust.Shared.Physics.Components.PhysicsComponent>(shield).CanCollide, Is.False);
        await RunSeconds(2);
        Assert.That(emitter.Shield, Is.Null);
        Assert.That(SEntMan.EntityExists(shield), Is.False);

        await Pair.Server.WaitPost(() => SEntMan.RemoveComponent<ShipShieldDisabledGridComponent>(_grid));
        await RunSeconds(2);
        Assert.That(emitter.Shield, Is.Not.Null);
    }

    [Test]
    public async Task ShieldInterceptsIncomingShellsAndLasersOnly()
    {
        await CreateShip();
        EntityUid generator = default, turret = default, incoming = default;
        await Pair.Server.WaitPost(() =>
        {
            generator = SpawnPowered(ShieldGeneratorProto, new Vector2(0.5f, 0.5f));
            turret = SSpawnAtPosition(TurretProto, new EntityCoordinates(_grid, new Vector2(-3.5f, 3.5f)));
        });
        await RunSeconds(2);

        var emitter = SComp<ShipShieldEmitterComponent>(generator);
        Assert.That(emitter.Shield, Is.Not.Null);
        await Pair.Server.WaitAssertion(() =>
        {
            var gun = SEntMan.System<GunSystem>();
            var transform = SEntMan.System<SharedTransformSystem>();
            var centre = transform.GetMapCoordinates(_grid.Owner);
            var map = SComp<TransformComponent>(_grid).MapUid!.Value;
            var outside = new EntityCoordinates(map, centre.Position + new Vector2(55f, 0.5f));
            var beam = SSpawnAtPosition("PhalanxLaser", outside);
            var trace = new HitscanTraceEvent
            {
                Gun = turret,
                FromCoordinates = SComp<TransformComponent>(turret).Coordinates,
                ShotDirection = Vector2.UnitY,
            };
            SEntMan.EventBus.RaiseLocalEvent(beam, ref trace);
            Assert.That(emitter.Damage, Is.Zero);

            // LuaM Start
            // A wall on the outermost tile can stop the ray just outside the grid bounds.
            SSpawnAtPosition("WallSolid", new EntityCoordinates(_grid, new Vector2(4.5f, 0.5f)));
            var obstacle = SSpawnAtPosition("WallSolid", outside.Offset(new Vector2(-5.5f, 0f)));
            trace.Gun = beam;
            trace.FromCoordinates = outside;
            trace.ShotDirection = -Vector2.UnitX;
            SEntMan.EventBus.RaiseLocalEvent(beam, ref trace);
            Assert.That(emitter.Damage, Is.Zero, "A laser hit the shield through an intervening wall");
            SDeleteNow(obstacle);
            // LuaM End

            SEntMan.EventBus.RaiseLocalEvent(beam, ref trace);
            Assert.That(emitter.Damage, Is.GreaterThan(0), "An incoming ship laser bypassed the shield");
            emitter.Damage = 0;
            SDeleteNow(beam);

            incoming = SSpawnAtPosition("57mmBulletHE", outside);
            gun.ShootProjectile(incoming, -Vector2.UnitX, Vector2.Zero, null, speed: 320);
        });

        await RunTicksSync(10);
        Assert.That(SEntMan.EntityExists(incoming), Is.False);
        Assert.That(emitter.Damage, Is.GreaterThanOrEqualTo(140));
    }

    [Test]
    public async Task LoaderExchangesMagazinesWithoutLosingAmmunition()
    {
        await CreateShip();
        EntityUid loader = default, turret = default;
        var position = new EntityCoordinates(_grid, new Vector2(2.5f, 0.5f));
        await Pair.Server.WaitPost(() =>
        {
            loader = SpawnPowered("AmmoLoaderSmall", new Vector2(0.5f, 0.5f));
            turret = SSpawnAtPosition(TurretProto, position);
        });
        await RunTicksSync(10);

        await Pair.Server.WaitAssertion(() =>
        {
            var system = SEntMan.System<AmmoLoaderSystem>();
            var component = SComp<AmmoLoaderComponent>(loader);
            var containers = SEntMan.System<SharedContainerSystem>();
            Assert.That(containers.TryGetContainer(turret, "gun_magazine", out var slot), Is.True);
            Assert.That(SEntMan.System<SharedPowerReceiverSystem>().IsPowered(loader), Is.True);
            Assert.That(system.GetLinkedArtillery((loader, component)).Select(t => t.Turret),
                Does.Contain(SEntMan.GetNetEntity(turret)));
            var original = slot!.ContainedEntities.Single();
            var replacement = SSpawnAtPosition("Magazine57mmSmart", position);
            Assert.That(containers.Insert(replacement, component.Container), Is.True);
            Assert.That(containers.CanRemove(replacement, component.Container), Is.True);
            Assert.That(system.TryLoadAmmoToTurret((loader, component), turret, "Magazine57mmSmart"), Is.True);
            Assert.That(slot.ContainedEntities.Single(), Is.EqualTo(replacement));
            Assert.That(component.Container.ContainedEntities.Single(), Is.EqualTo(original));

            var round = SSpawnAtPosition("150mmEmpShell", position);
            Assert.That(containers.Insert(round, component.Container), Is.True);
            Assert.That(system.TryLoadAmmoToTurret((loader, component), turret, "150mmEmpShell"), Is.False);
            Assert.That(slot.ContainedEntities.Single(), Is.EqualTo(replacement));
            Assert.That(component.Container.ContainedEntities, Does.Contain(round));

            component.MaxCapacity = 2;
            Assert.That(system.TryUnloadTurretToLoader((loader, component), turret), Is.False);
            Assert.That(slot.ContainedEntities.Single(), Is.EqualTo(replacement));

            component.MaxCapacity = 1000;
            Assert.That(system.TryUnloadTurretToLoader((loader, component), turret), Is.True);
            Assert.That(slot.ContainedEntities, Is.Empty);
            Assert.That(component.Container.ContainedEntities, Is.EquivalentTo(new[] { original, replacement, round }));
            Assert.That(system.TryLoadAmmoToTurret((loader, component), turret, "Magazine57mmHE"), Is.True);
            Assert.That(slot.ContainedEntities.Single(), Is.EqualTo(original));
        });
    }

    [Test]
    public async Task FastShellHitsSingleTileWall()
    {
        await CreateShip();
        EntityUid shell = default;
        await Pair.Server.WaitPost(() =>
        {
            SSpawnAtPosition("WallSolid", new EntityCoordinates(_grid, new Vector2(0.5f, 0.5f)));
            shell = SSpawnAtPosition("57mmBulletHE", new EntityCoordinates(_grid, new Vector2(-2f, 0.5f)));
            SEntMan.System<GunSystem>().ShootProjectile(shell, Vector2.UnitX, Vector2.Zero, null, speed: 320);
        });

        await RunTicksSync(3);
        Assert.That(SEntMan.EntityExists(shell), Is.False, "The shell crossed a solid wall between physics steps");
    }

    [Test]
    public async Task BurstFinishesAfterTriggerReleaseAndIgnoresOwnShield()
    {
        await CreateShip();
        EntityUid turret = default, generator = default;
        await Pair.Server.WaitPost(() =>
        {
            turret = SSpawnAtPosition(TurretProto, new EntityCoordinates(_grid, new Vector2(0.5f, 3.5f)));
            generator = SpawnPowered(ShieldGeneratorProto, new Vector2(0.5f, -2.5f));
        });
        await RunSeconds(2);
        await Pair.Server.WaitPost(() =>
        {
            var gun = SComp<GunComponent>(turret);
            var target = new EntityCoordinates(_grid, new Vector2(0.5f, 100f));
            SEntMan.System<GunSystem>().AttemptShots(turret, (turret, gun), target, TimeSpan.FromMilliseconds(10));
        });
        await RunTicksSync(10);
        Assert.That(ShotsFiredBy(turret), Is.EqualTo(2));
        Assert.That(SComp<GunComponent>(turret).BurstActivated, Is.False);
        Assert.That(SComp<ShipShieldEmitterComponent>(generator).Damage, Is.Zero);
    }

    [Test]
    public async Task GuidanceFollowsOnlyTheFiringConsole()
    {
        await CreateShip();
        EntityUid first = default, second = default, turret = default, server = default, loader = default;
        await Pair.Server.WaitPost(() =>
        {
            turret = SSpawnAtPosition(TurretProto, new EntityCoordinates(_grid, new Vector2(0.5f, 3.5f)));
            server = SpawnPowered(ServerProto, new Vector2(0.5f, -3.5f));
            first = SpawnPowered(ConsoleProto, new Vector2(1.5f, -3.5f));
            second = SpawnPowered(ConsoleProto, new Vector2(2.5f, -3.5f));
            loader = SpawnPowered("AmmoLoader", new Vector2(-2.5f, -3.5f));
        });
        await RunTicksSync(10);

        var initial = new EntityCoordinates(_grid, new Vector2(0.5f, 140f));
        await Pair.Server.WaitAssertion(() =>
        {
            var ammo = SSpawnAtPosition("Magazine57mmSACLOS", SComp<TransformComponent>(loader).Coordinates);
            var machine = SComp<AmmoLoaderComponent>(loader);
            Assert.That(SEntMan.System<SharedContainerSystem>().Insert(ammo, machine.Container), Is.True);
            Assert.That(SEntMan.System<AmmoLoaderSystem>().TryLoadAmmoToTurret((loader, machine), turret, "Magazine57mmSACLOS"), Is.True);
            SEntMan.System<FireControlSystem>().FireWeapons(server, [SEntMan.GetNetEntity(turret)],
                SEntMan.GetNetCoordinates(initial), console: second);
        });
        await RunTicksSync(3);

        await Pair.Server.WaitAssertion(() =>
        {
            var query = SEntMan.EntityQueryEnumerator<TargetGuidedComponent>();
            Assert.That(query.MoveNext(out _, out var missile), Is.True);
            Assert.That(missile!.ControllingConsole, Is.EqualTo(second));
            var moved = new EntityCoordinates(_grid, new Vector2(40, 120));
            var update = new FireControlConsoleFireEvent(SEntMan.GetNetCoordinates(moved), []);
            SEntMan.EventBus.RaiseLocalEvent(first, update);
            Assert.That(missile.TargetPosition, Is.EqualTo(initial));
            SEntMan.EventBus.RaiseLocalEvent(second, update);
            Assert.That(missile.TargetPosition, Is.EqualTo(moved));
            SDeleteNow(second);
        });
        await RunTicksSync(2);
        var missiles = SEntMan.EntityQueryEnumerator<TargetGuidedComponent>();
        Assert.That(missiles.MoveNext(out _, out var guided), Is.True);
        Assert.That(guided!.ControlPermanentlyLost, Is.True);
    }

    [Test]
    public async Task SeekerHandlesZeroClosingSpeed()
    {
        await Pair.Server.WaitAssertion(() =>
        {
            var seeking = SEntMan.System<TargetSeekingSystem>();
            Assert.That(seeking.CalculateAdvancedTrackingTime(Vector2.Zero, Vector2.Zero, 10), Is.Zero);
            Assert.That(seeking.CalculateAdvancedTrackingTime(Vector2.UnitY, Vector2.UnitX, 0), Is.Zero);
        });
    }

    [Test]
    public async Task LoaderTransfersOnlyPhysicalRoundsOnItsOwnGrid()
    {
        await CreateShip();
        var other = await Pair.CreateTestMap();
        EntityUid loader = default, turret = default, foreign = default;
        await Pair.Server.WaitPost(() =>
        {
            loader = SpawnPowered("AmmoLoader", new Vector2(0.5f, 0.5f));
            turret = SSpawnAtPosition("WeaponTurretCyrexa", new EntityCoordinates(_grid, new Vector2(3.5f, 0.5f)));
            foreign = SSpawnAtPosition("WeaponTurretCyrexa", new EntityCoordinates(other.Grid, new Vector2(0.5f, 0.5f)));
        });
        await RunTicksSync(10);

        await Pair.Server.WaitAssertion(() =>
        {
            var system = SEntMan.System<AmmoLoaderSystem>();
            var machine = SComp<AmmoLoaderComponent>(loader);
            var box = SSpawnAtPosition("Box220mmAPHE", SComp<TransformComponent>(loader).Coordinates);
            var storage = machine.Container;
            var gunAmmo = SComp<BallisticAmmoProviderComponent>(turret);
            var boxAmmo = SComp<BallisticAmmoProviderComponent>(box);
            var rounds = boxAmmo.Count;
            Assert.That(rounds, Is.GreaterThan(0));
            Assert.That(SEntMan.System<SharedContainerSystem>().Insert(box, storage), Is.True);
            Assert.That(system.TryLoadAmmoToTurret((loader, machine), foreign, "Box220mmAPHE"), Is.False);
            Assert.That(system.TryUnloadTurretToLoader((loader, machine), turret), Is.False);
            Assert.That(system.TryLoadAmmoToTurret((loader, machine), turret, "Box220mmAPHE"), Is.True);
            Assert.That(boxAmmo.Count, Is.Zero);
            Assert.That(storage.ContainedEntities, Is.Empty);
            Assert.That(gunAmmo.Count, Is.EqualTo(rounds));
            var loaded = gunAmmo.Container.ContainedEntities.ToArray();
            Assert.That(system.TryUnloadTurretToLoader((loader, machine), turret), Is.True);
            Assert.That(gunAmmo.Count, Is.Zero);
            Assert.That(storage.ContainedEntities, Is.EquivalentTo(loaded));
            Assert.That(system.TryUnloadTurretToLoader((loader, machine), turret), Is.False);
            Assert.That(storage.ContainedEntities.Count, Is.EqualTo(rounds));
        });
    }
    // LuaM End
}
