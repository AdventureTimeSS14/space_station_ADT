// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Content.Shared.ADT.CCVar;
using Content.Shared.ADT.Blob;
using Content.Shared.ADT.Blob.Components;
using Content.Shared.Atmos.Components;
using Content.Server.Atmos.EntitySystems;
using Content.Server.ADT.Blob.NPC.BlobPod;
using Content.Server.Electrocution;
using Content.Server.Emp;
using Content.Server.Explosion.EntitySystems;
using Content.Server.Popups;
using Content.Shared.Damage.Systems;
using Content.Shared.Damage.Components;
using Content.Shared.Fluids.Components;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Item;
using Content.Shared.Popups;
using Content.Shared.SubFloor;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Components;
using Content.Shared.FixedPoint;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Robust.Server.Audio;
using Robust.Server.GameObjects;
using Robust.Shared.Audio;
using Robust.Shared.Configuration;
using Robust.Shared.CPUJob.JobQueues;
using Robust.Shared.CPUJob.JobQueues.Queues;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server.ADT.Blob;

public sealed class BlobCoreActionSystem : SharedBlobCoreActionSystem
{
    [Dependency] private readonly IPrototypeManager _prototypeManager = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private BlobCoreSystem _blobCoreSystem = default!;
    [Dependency] private ExplosionSystem _explosionSystem = default!;
    [Dependency] private FlammableSystem _flammable = default!;
    [Dependency] private EmpSystem _empSystem = default!;
    [Dependency] private AudioSystem _audioSystem = default!;
    [Dependency] private ITileDefinitionManager _tileDefinitionManager = default!;
    [Dependency] private IGameTiming _gameTiming = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private DamageableSystem _damageableSystem = default!;
    [Dependency] private MapSystem _mapSystem = default!;
    [Dependency] private BlobTileSystem _blobTileSystem = default!;
    [Dependency] private readonly BloodstreamSystem _bloodstream = default!;
    [Dependency] private EntityLookupSystem _entityLookup = default!;
    [Dependency] private SharedStaminaSystem _stamina = default!;
    [Dependency] private ElectrocutionSystem _electrocution = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private BlobPodSystem _blobPod = default!;
    [Dependency] private BlobFactorySystem _blobFactory = default!;
    [Dependency] private InventorySystem _inventory = default!;
    //[Dependency] private GridFixtureSystem _gridFixture = default!;

    private const double ActionJobTime = 0.005;
    private readonly JobQueue _actionJobQueue = new(ActionJobTime);

    private bool _canGrowInSpace = true;
    private EntityQuery<BlobTileComponent> _tileQuery;
    private EntityQuery<BlobCoreComponent> _blobCoreQuery;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BlobObserverControllerComponent, AfterInteractEvent>(OnInteractController);
        SubscribeLocalEvent<BlobObserverComponent, UserActivateInWorldEvent>(OnInteractTarget);

        Subs.CVar(_cfg, ADTCCVars.BlobCanGrowInSpace, value => _canGrowInSpace = value, true);
        _tileQuery = GetEntityQuery<BlobTileComponent>();
        _blobCoreQuery = GetEntityQuery<BlobCoreComponent>();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        _actionJobQueue.Process();
    }

    public sealed class BlobMouseActionProcess(
        Entity<BlobObserverComponent> ent,
        Entity<BlobCoreComponent> core,
        BlobCoreActionSystem system,
        InteractEvent args,
        bool spendPoints,
        double maxTime,
        CancellationToken cancellation = default)
        : Job<object>(maxTime, cancellation)
    {
        protected override async Task<object?> Process()
        {
            system.BlobInteract(ent, core, args, spendPoints);
            return null;
        }
    }

    private void BlobInteract(Entity<BlobObserverComponent> observer, Entity<BlobCoreComponent> core, InteractEvent args, bool spendPoints)
    {
        if (TerminatingOrDeleted(observer)
            || TerminatingOrDeleted(core)
            || !args.ClickLocation.IsValid(EntityManager))
            return;

        var location = args.ClickLocation.AlignWithClosestGridTile(entityManager: EntityManager);
        var gridUid = _transform.GetGrid(location);

        if (!TryComp<MapGridComponent>(gridUid, out var grid))
            return;

        var fromTile = FindNearBlobTile(location, (gridUid.Value, grid), core.Owner);
        if (fromTile == null)
            return;

        var targetTile = _mapSystem.GetTileRef(gridUid.Value, grid, location);

        var node = _blobCoreSystem.GetNearNode(location, core.Comp.TilesRadiusLimit);

        if (node == null)
        {
            _popup.PopupCoordinates(Loc.GetString("blob-target-nearby-not-node"),
                location,
                args.User,
                PopupType.Large);
            return;
        }

        bool growTile = true;
        EntityUid? ownBlobTile = null;

        // First we try to attack some structure on that tile.
        var anchored = _mapSystem.GetAnchoredEntities(gridUid.Value, grid, targetTile.GridIndices);
        EntityUid? anchoredTarget = null;
        foreach (var targetEntity in anchored)
        {
            if (TryComp<PhysicsComponent>(targetEntity, out var physics)
                && physics is { Hard: true, CanCollide: true }
                && HasComp<DamageableComponent>(targetEntity)
                && !HasComp<SubFloorHideComponent>(targetEntity)
                && !HasComp<PuddleComponent>(targetEntity)
                && !_tileQuery.HasComp(targetEntity))
                anchoredTarget = targetEntity;

            // If there's a blob tile here, we can't grow new tiles on top
            if (_tileQuery.TryComp(targetEntity, out var anchoredTile))
            {
                growTile = false;
                if (anchoredTile.Core?.Owner == core.Owner)
                    ownBlobTile = targetEntity;
            }
        }

        if (anchoredTarget != null)
        {
            BlobTargetAttack(core, fromTile.Value, anchoredTarget.Value, spendPoints);
            return;
        }

        // Handle target attack on an entity.
        // Only hard objects should be attacked. Everything we cannot attack falls through to the grow logic below
        // instead of aborting: puddles and dropped items are hard but not damageable, and used to block growth.
        if (args.Target != null
            && TryComp<PhysicsComponent>(args.Target, out var physicsTarget)
            && physicsTarget is { Hard: true, CanCollide: true }
            // Things that we can't attack, including our own tiles.
            && HasComp<DamageableComponent>(args.Target)
            && !HasComp<ItemComponent>(args.Target)
            && !HasComp<PuddleComponent>(args.Target)
            && !HasComp<BlobMobComponent>(args.Target)
            && !(core.Comp.CurrentChem == BlobChemType.SynchronousMesh && _mobState.IsDead(args.Target.Value))
            && !(_tileQuery.TryComp(args.Target, out var targetComp) && targetComp.Core != null))
        {
            BlobTargetAttack(core, fromTile.Value, args.Target.Value, spendPoints);
            return;
        }

        if (!growTile)
        {
            if (spendPoints &&
                core.Comp.CurrentChem == BlobChemType.NetworkedFibers &&
                ownBlobTile != null &&
                _tileQuery.TryComp(ownBlobTile.Value, out var ownTileComp) &&
                ownTileComp.BlobTileType is BlobTileType.Normal or BlobTileType.Strong or BlobTileType.Reflective)
            {
                if (!Transform(ownBlobTile.Value).Coordinates.TryDistance(EntityManager, _transform, Transform(core.Owner).Coordinates, out var dist) || dist > 1.5f)
                {
                    _popup.PopupCoordinates(Loc.GetString("blob-networkedfibers-move-adjacent"),
                        location,
                        args.User,
                        PopupType.Large);
                    return;
                }

                if (!_blobCoreSystem.TryUseAbility(core, 5, location))
                    return;

                _blobTileSystem.SwapBlobTiles(core.Owner, ownBlobTile.Value);
                core.Comp.NextAction = _gameTiming.CurTime + GCd + TimeSpan.FromSeconds(Math.Abs(core.Comp.GrowRate));
            }
            return;
        }

        if (core.Comp.CurrentChem == BlobChemType.NetworkedFibers && !spendPoints)
            return;

        var targetTileEmpty = false;
        if (targetTile.Tile.IsEmpty)
        {
            if (!_canGrowInSpace)
                return;

            targetTileEmpty = true;
        }

        var cost = core.Comp.BlobTileCosts[BlobTileType.Normal];

        switch (core.Comp.CurrentChem)
        {
            case BlobChemType.ChainCoating:
                cost *= 1.5f;
                break;
        }

        if (targetTileEmpty)
        {
            switch (core.Comp.CurrentChem)
            {
                case BlobChemType.ComatoseFiber:
                    cost *= 1f;
                    break;
                default:
                    cost *= 2.5f;
                    break;
            }
        }

        if (core.Comp.CurrentChem == BlobChemType.NetworkedFibers)
        {
            var expander = FindNearExpander(location, core);
            if (expander == null)
            {
                _popup.PopupCoordinates(Loc.GetString("blob-networkedfibers-cant-expand"),
                    location,
                    args.User,
                    PopupType.Large);
                return;
            }

            if (spendPoints && !_blobCoreSystem.TryUseAbility(core, cost, location))
                return;

            if (targetTileEmpty)
            {
                var plating = _tileDefinitionManager["Plating"];
                var platingTile = new Tile(plating.TileId);
                _mapSystem.SetTile(gridUid.Value, grid, location, platingTile);
            }

            var oldCoords = Transform(expander.Value).Coordinates;
            _transform.SetCoordinates(expander.Value, location);
            var expanderXform = Transform(expander.Value);
            if (!expanderXform.Anchored)
                _transform.AnchorEntity(expander.Value, expanderXform);

            _blobCoreSystem.TransformBlobTile(null,
                core,
                node,
                BlobTileType.Normal,
                oldCoords);

            if (spendPoints)
                core.Comp.NextAction = _gameTiming.CurTime + GCd + TimeSpan.FromSeconds(Math.Abs(core.Comp.GrowRate));
            return;
        }

        if (spendPoints)
        {
            if (!_blobCoreSystem.TryUseAbility(core, cost, location))
                return;
        }

        if (targetTileEmpty)
        {
            var plating = _tileDefinitionManager["Plating"];
            var platingTile = new Tile(plating.TileId);
            _mapSystem.SetTile(gridUid.Value, grid, location, platingTile);
        }

        if (core.Comp.CurrentChem == BlobChemType.ShiftingFragments &&
            _tileQuery.TryComp(fromTile.Value, out var fromTileComp) &&
            fromTileComp.BlobTileType is BlobTileType.Normal or BlobTileType.Strong)
        {
            var oldCoords = Transform(fromTile.Value).Coordinates;
            _transform.SetCoordinates(fromTile.Value, location);
            var fromXform = Transform(fromTile.Value);
            if (!fromXform.Anchored)
                _transform.AnchorEntity(fromTile.Value, fromXform);

            _blobCoreSystem.TransformBlobTile(null,
                core,
                node,
                BlobTileType.Normal,
                oldCoords);
        }
        else
        {
            _blobCoreSystem.TransformBlobTile(null,
                core,
                node,
                BlobTileType.Normal,
                location);

            if (core.Comp.CurrentChem == BlobChemType.ReplicatingFoam && _random.Prob(0.3f))
            {
                foreach (var spawned in _mapSystem.GetAnchoredEntities(gridUid.Value, grid, targetTile.GridIndices))
                {
                    if (_tileQuery.TryComp(spawned, out var spawnedComp))
                    {
                        _blobTileSystem.TryExpandFreeFromTile((spawned, spawnedComp), core);
                        break;
                    }
                }
            }
        }

        if (spendPoints)
            core.Comp.NextAction = _gameTiming.CurTime + GCd + TimeSpan.FromSeconds(Math.Abs(core.Comp.GrowRate));
    }

    private EntityUid? FindNearExpander(EntityCoordinates coords, Entity<BlobCoreComponent> core)
    {
        foreach (var tile in _entityLookup.GetEntitiesInRange<BlobTileComponent>(coords, 1.5f))
        {
            if (tile.Comp.Core?.Owner != core.Owner)
                continue;

            if (HasComp<BlobCoreComponent>(tile.Owner) || HasComp<BlobNodeComponent>(tile.Owner))
                return tile.Owner;
        }

        return null;
    }

    private EntityUid? FindNearBlobTile(EntityCoordinates coords, Entity<MapGridComponent> grid, EntityUid coreOwner)
    {
        var mobTile = _mapSystem.GetTileRef(grid, grid, coords);

        var adjacentTiles = new[]
        {
            mobTile.GridIndices.Offset(Direction.East),
            mobTile.GridIndices.Offset(Direction.West),
            mobTile.GridIndices.Offset(Direction.North),
            mobTile.GridIndices.Offset(Direction.South),
        };

        foreach (var indices in adjacentTiles)
        {
            var uid = _mapSystem.GetAnchoredEntities(grid, grid, indices)
                .Where(_tileQuery.HasComponent)
                .FirstOrNull();

            // Don't count dead tiles or foreign cores
            if (uid == null || _tileQuery.Comp(uid.Value).Core?.Owner != coreOwner)
                continue;

            return uid;
        }

        return null;
    }

    private void BlobTargetAttack(Entity<BlobCoreComponent> ent, Entity<BlobTileComponent?> from, EntityUid target, bool spendPoints)
    {
        if (ent.Comp.CurrentChem == BlobChemType.SynchronousMesh && _mobState.IsDead(target))
            return;

        if (ent.Comp.Observer == null
            || spendPoints
            && !_blobCoreSystem.TryUseAbility(ent, ent.Comp.AttackCost, Transform(target).Coordinates))
            return;

        _blobTileSystem.DoLunge(from, target);

        var damage = new DamageSpecifier(ent.Comp.ChemDamageDict[ent.Comp.CurrentChem]);
        if (!HasComp<MobStateComponent>(target) && damage.DamageDict.TryGetValue("Structural", out var structDmg))
        {
            if (TryComp<InjurableComponent>(target, out var injurable) && injurable.DamageContainer is { } containerId)
            {
                if (_prototypeManager.TryIndex<DamageContainerPrototype>(containerId, out var container) &&
                    !container.SupportedTypes.Contains("Structural"))
                {
                    damage.DamageDict["Blunt"] = damage.DamageDict.GetValueOrDefault("Blunt") + structDmg;
                }
            }
        }

        var targetCoords = _transform.GetMapCoordinates(target);
        _damageableSystem.TryChangeDamage(target, damage);

        switch (ent.Comp.CurrentChem)
        {
            case BlobChemType.ExplosiveLattice:
                if (TerminatingOrDeleted(target))
                    _explosionSystem.QueueExplosion(targetCoords, ent.Comp.BlobExplosive, 4, 1, 6, from.Owner, maxTileBreak: 0);
                else
                    _explosionSystem.QueueExplosion(target, ent.Comp.BlobExplosive, 4, 1, 6, maxTileBreak: 0);
                break;
            case BlobChemType.ElectromagneticWeb:
            {
                if (_random.Prob(0.2f))
                    _empSystem.EmpPulse(targetCoords, 3f, 50f, TimeSpan.FromSeconds(3f));
                break;
            }
            case BlobChemType.BlazingOil:
            {
                if (TryComp<FlammableComponent>(target, out var flammable))
                {
                    flammable.FireStacks += 2;
                    _flammable.Ignite(target, from, flammable);
                }

                break;
            }
            case BlobChemType.RegenerativeMateria:
            {
                if (TryComp<BloodstreamComponent>(target, out var bloodstream))
                {
                    var sol = new Solution("Lexorin", FixedPoint2.New(2.5f));
                    _bloodstream.TryAddToBloodstream((target, bloodstream), sol);
                }
                break;
            }
            case BlobChemType.SynchronousMesh:
            {
                if (!HasComp<MobStateComponent>(target) || _mobState.IsDead(target))
                    break;

                var bonusDamage = new DamageSpecifier
                {
                    DamageDict = new Dictionary<ProtoId<DamageTypePrototype>, FixedPoint2>
                    {
                        { "Blunt", 6 }
                    }
                };

                foreach (var nearbyTile in _entityLookup.GetEntitiesInRange<BlobTileComponent>(Transform(target).Coordinates, 1.5f))
                {
                    if (nearbyTile.Comp.Core?.Owner != ent.Owner)
                        continue;

                    if (TerminatingOrDeleted(target))
                        break;

                    _blobTileSystem.DoLunge(nearbyTile.Owner, target);
                    _damageableSystem.TryChangeDamage(target, new DamageSpecifier(bonusDamage));
                }
                break;
            }
            case BlobChemType.BlobSorium:
            {
                if (_random.Prob(0.3f))
                    _blobTileSystem.TriggerSoriumVortex(Transform(target).Coordinates);
                break;
            }
            case BlobChemType.EnergizedJelly:
            {
                _stamina.TakeStaminaDamage(target, 28f);
                if (_random.Prob(0.25f))
                    _electrocution.TryDoElectrocution(target, from.Owner, 10, TimeSpan.FromSeconds(1.5), true);
                break;
            }
            case BlobChemType.PressurizedSlime:
            {
                _stamina.TakeStaminaDamage(target, 20f);
                if (TryComp<FlammableComponent>(target, out var targetFlammable))
                    _flammable.Extinguish(target, targetFlammable);
                if (_random.Prob(0.5f))
                    _blobTileSystem.ExtinguishAndSplash(Transform(target).Coordinates, 15f, 5f);
                break;
            }
            case BlobChemType.RadioactiveGel:
            {
                if (TryComp<BloodstreamComponent>(target, out var radBlood))
                {
                    var sol = new Solution("Uranium", FixedPoint2.New(4f));
                    _bloodstream.TryAddToBloodstream((target, radBlood), sol);
                }
                break;
            }
            case BlobChemType.DistributedNeurons:
            {
                if (!HasComp<HumanoidProfileComponent>(target) || HasComp<ZombieBlobComponent>(target))
                    break;

                if (_inventory.TryGetSlotEntity(target, "head", out var headItem) && HasComp<BlobMobComponent>(headItem))
                    break;

                if (_mobState.IsCritical(target))
                {
                    var finishDmg = new DamageSpecifier
                    {
                        DamageDict = new Dictionary<ProtoId<DamageTypePrototype>, FixedPoint2>
                        {
                            { "Poison", 200 }
                        }
                    };
                    _damageableSystem.TryChangeDamage(target, finishDmg);
                }

                if (_mobState.IsDead(target) &&
                    !HasComp<ZombieBlobComponent>(target) &&
                    _blobCoreSystem.TryUseAbility(ent, 5, Transform(target).Coordinates))
                {
                    var pod = Spawn("ADTMobBlobPod", Transform(target).Coordinates);
                    var podComp = _blobFactory.SetupBlobPod(pod, ent.Owner, ent.Comp.CurrentChem);
                    if (!_blobPod.Zombify((pod, podComp), target))
                        QueueDel(pod);
                }
                break;
            }
        }

        if (spendPoints)
            ent.Comp.NextAction = _gameTiming.CurTime + GCd + TimeSpan.FromSeconds(Math.Abs(ent.Comp.AttackRate));
        _audioSystem.PlayPvs(ent.Comp.AttackSound, from, AudioParams.Default);
    }

    private static readonly TimeSpan GCd = TimeSpan.FromMilliseconds(333); // GCD?

    public void OnInteract(EntityUid uid, BlobObserverComponent observerComponent, AfterInteractEvent args, bool spendPoints = true)
    {
        if (args.Target == args.User)
            return;

        if (observerComponent.Core == null ||
            !_blobCoreQuery.TryComp(observerComponent.Core.Value, out var blobCoreComponent))
            return;

        if (spendPoints && _gameTiming.CurTime < blobCoreComponent.NextAction)
            return;

        var location = args.ClickLocation;
        if (!location.IsValid(EntityManager))
            return;

        args.Handled = true;
        if (spendPoints)
            blobCoreComponent.NextAction = _gameTiming.CurTime + GCd;

        _actionJobQueue.EnqueueJob(new BlobMouseActionProcess(
            (uid,observerComponent),
            (observerComponent.Core.Value, blobCoreComponent),
            this,
            args,
            spendPoints,
            ActionJobTime
        ));
    }
    private void OnInteractTarget(Entity<BlobObserverComponent> ent, ref UserActivateInWorldEvent args)
    {
        var ev = new AfterInteractEvent(args.User, EntityUid.Invalid, args.Target, Transform(args.Target).Coordinates, true);
        OnInteract(ent, ent, ev); // proxy?
        args.Handled = ev.Handled;
    }
    private void OnInteractController(Entity<BlobObserverControllerComponent> ent, ref AfterInteractEvent args)
    {
        var ev = new AfterInteractEvent(args.User, EntityUid.Invalid, args.Target, args.ClickLocation, true);
        OnInteract(ent.Comp.Blob, ent.Comp.Blob, ev); // proxy?
        args.Handled = ev.Handled;
    }
}
