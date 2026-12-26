// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Numerics;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Construction.Components;
using Content.Server.Destructible;
using Content.Server.Emp;
using Content.Server.Fluids.EntitySystems;
using Content.Shared.ADT.Blob;
using Content.Shared.ADT.Blob.Components;
using Content.Shared.ADT.Blob.Events;
using Content.Shared.Atmos.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Destructible;
using Content.Shared.Emp;
using Content.Shared.Explosion;
using Content.Shared.FixedPoint;
using Content.Shared.Fluids.Components;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Components;
using Content.Shared.NPC.Components;
using Content.Shared.NPC.Prototypes;
using Content.Shared.NPC.Systems;
using Content.Shared.SubFloor;
using Content.Shared.Throwing;
using Robust.Server.Audio;
using Robust.Server.GameObjects;
using Robust.Shared.Audio;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.ADT.Blob;

public sealed class BlobTileSystem : SharedBlobTileSystem
{
    [Dependency] private DamageableSystem _damageableSystem = default!;
    [Dependency] private BlobCoreSystem _blobCoreSystem = default!;
    [Dependency] private BlobCoreActionSystem _blobCoreActionSystem = default!;
    [Dependency] private AudioSystem _audioSystem = default!;
    [Dependency] private EmpSystem _empSystem = default!;
    [Dependency] private MapSystem _mapSystem = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private NpcFactionSystem _npcFactionSystem = default!;
    [Dependency] private readonly BlobNukeSystem _blobNuke = default!;
    [Dependency] private EntityLookupSystem _entityLookup = default!;
    [Dependency] private ThrowingSystem _throwing = default!;
    [Dependency] private PuddleSystem _puddle = default!;
    [Dependency] private FlammableSystem _flammable = default!;
    [Dependency] private BlobFactorySystem _blobFactory = default!;

    private EntityQuery<BlobCoreComponent> _blobCoreQuery;
    private EntityQuery<BlobTileComponent> _tileQuery;
    private EntityQuery<BlobObserverComponent> _observerQuery;
    private bool _isSplittingDamage;

    private const string BlobFaction = "ADTBlob";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BlobTileComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<BlobTileComponent, DestructionEventArgs>(OnDestruction);
        SubscribeLocalEvent<BlobTileComponent, BlobTileGetPulseEvent>(OnPulsed);
        SubscribeLocalEvent<BlobTileComponent, EntityTerminatingEvent>(OnTerminate);
        SubscribeLocalEvent<BlobTileComponent, DamageModifyEvent>(OnDamageModify);
        SubscribeLocalEvent<BlobTileComponent, DamageDealtEvent>(OnDamageDealt);
        SubscribeLocalEvent<BlobTileComponent, GetExplosionResistanceEvent>(OnGetExplosionResistance);
        SubscribeLocalEvent<BlobTileComponent, EmpPulseEvent>(OnEmpPulse);

        _blobCoreQuery = GetEntityQuery<BlobCoreComponent>();
        _tileQuery = GetEntityQuery<BlobTileComponent>();
        _observerQuery = GetEntityQuery<BlobObserverComponent>();
    }

    private void OnMapInit(Entity<BlobTileComponent> ent, ref MapInitEvent args)
    {
        var faction = EnsureComp<NpcFactionMemberComponent>(ent);
        Entity<NpcFactionMemberComponent?> factionEnt = (ent, faction);

        _npcFactionSystem.ClearFactions(factionEnt, false);
        _npcFactionSystem.AddFaction(factionEnt, BlobFaction, true);

        // make alive - true for npc combat
        EnsureComp<MobStateComponent>(ent);

        _blobNuke.CheckTileForNukes(ent.Owner);
    }

    private void OnTerminate(EntityUid uid, BlobTileComponent component, EntityTerminatingEvent args)
    {
        if (component.Core != null && !TerminatingOrDeleted(component.Core))
            component.Core.Value.Comp.BlobTiles.Remove(uid);

        if (TryComp<TransformComponent>(uid, out var xform) &&
            xform.GridUid is { } gridUid && !TerminatingOrDeleted(gridUid) &&
            xform.MapUid is { } mapUid && !TerminatingOrDeleted(mapUid))
        {
            _blobNuke.CheckTileForNukes(uid, terminating: true);
        }
    }

    private void OnDestruction(EntityUid uid, BlobTileComponent component, DestructionEventArgs args)
    {
        if (
            TerminatingOrDeleted(component.Core) ||
            !_blobCoreQuery.TryComp(component.Core, out var blobCoreComponent)
            )
            return;

        switch (blobCoreComponent.CurrentChem)
        {
            case BlobChemType.ElectromagneticWeb:
                _empSystem.EmpPulse(_transform.GetMapCoordinates(uid), 3f, 50f, TimeSpan.FromSeconds(3f));
                break;
            case BlobChemType.EnergizedJelly:
                if (_random.Prob(0.3f))
                    Spawn("EffectSparks", Transform(uid).Coordinates);
                break;
            case BlobChemType.PressurizedSlime:
                ExtinguishAndSplash(Transform(uid).Coordinates, 25f, 5f);
                break;
            case BlobChemType.DistributedNeurons:
                if (_random.Prob(0.15f))
                {
                    var pod = Spawn("ADTMobBlobPod", Transform(uid).Coordinates);
                    _blobFactory.SetupBlobPod(pod, component.Core!.Value.Owner, blobCoreComponent.CurrentChem);
                }
                break;
        }
    }

    private void OnEmpPulse(Entity<BlobTileComponent> ent, ref EmpPulseEvent args)
    {
        if (ent.Comp.Core == null ||
            !_blobCoreQuery.TryComp(ent.Comp.Core, out var core) ||
            core.CurrentChem != BlobChemType.EnergizedJelly)
            return;

        args.Affected = true;
        var damage = new DamageSpecifier
        {
            DamageDict = new Dictionary<ProtoId<DamageTypePrototype>, FixedPoint2>
            {
                { "Heat", 35 }
            }
        };
        _damageableSystem.TryChangeDamage(ent.Owner, damage);
    }

    private void OnDamageModify(Entity<BlobTileComponent> ent, ref DamageModifyEvent args)
    {
        if (_isSplittingDamage || args.Damage.Empty || !args.Damage.AnyPositive())
            return;

        if (ent.Comp.Core == null || !_blobCoreQuery.TryComp(ent.Comp.Core, out var core))
            return;

        if (core.CurrentChem == BlobChemType.SynchronousMesh)
            HandleSynchronousMeshDamage(ent, ref args);
    }

    private void OnGetExplosionResistance(Entity<BlobTileComponent> ent, ref GetExplosionResistanceEvent args)
    {
        if (ent.Comp.Core == null || !_blobCoreQuery.TryComp(ent.Comp.Core, out var core))
            return;

        if (core.CurrentChem == BlobChemType.SynchronousMesh)
            args.DamageCoefficient *= 1.25f;
    }

    private void OnDamageDealt(Entity<BlobTileComponent> ent, ref DamageDealtEvent args)
    {
        if (_isSplittingDamage || args.Damage.Empty || !args.Damage.AnyPositive())
            return;

        if (ent.Comp.Core == null || !_blobCoreQuery.TryComp(ent.Comp.Core, out var core))
            return;

        switch (core.CurrentChem)
        {
            case BlobChemType.BlobSorium:
                if (_random.Prob(Math.Clamp(args.Damage.GetTotal().Float() / 100f, 0.05f, 0.5f)))
                    TriggerSoriumVortex(Transform(ent.Owner).Coordinates);
                break;
            case BlobChemType.PressurizedSlime:
                if (_random.Prob(0.3f))
                    ExtinguishAndSplash(Transform(ent.Owner).Coordinates, 15f, 3f);
                break;
            case BlobChemType.RadioactiveGel:
                if ((args.Damage.DamageDict.GetValueOrDefault("Heat") > 0 || args.Damage.DamageDict.GetValueOrDefault("Shock") > 0) &&
                    _random.Prob(0.4f))
                {
                    Spawn("RadiationPulse", Transform(ent.Owner).Coordinates);
                }
                break;
            case BlobChemType.ReplicatingFoam:
                if (args.Damage.DamageDict.GetValueOrDefault("Heat") > 0 && _random.Prob(0.5f))
                    TryExpandFreeFromTile(ent, (ent.Comp.Core.Value, core));
                break;
            case BlobChemType.ShiftingFragments:
                if (ent.Comp.BlobTileType is BlobTileType.Normal or BlobTileType.Strong &&
                    _random.Prob(0.35f))
                {
                    TryShiftOnDamage(ent);
                }
                break;
        }
    }

    private void HandleSynchronousMeshDamage(Entity<BlobTileComponent> ent, ref DamageModifyEvent args)
    {
        if (HasComp<BlobCoreComponent>(ent.Owner) || HasComp<BlobNodeComponent>(ent.Owner))
            return;

        var neighbors = new List<EntityUid>();
        foreach (var tile in _entityLookup.GetEntitiesInRange<BlobTileComponent>(Transform(ent.Owner).Coordinates, 1.5f))
        {
            if (tile.Owner == ent.Owner || tile.Comp.Core?.Owner != ent.Comp.Core?.Owner)
                continue;

            if (HasComp<BlobCoreComponent>(tile.Owner) || HasComp<BlobNodeComponent>(tile.Owner))
                continue;

            neighbors.Add(tile.Owner);
        }

        if (neighbors.Count == 0)
            return;

        var splitDamage = args.Damage * (1f / (neighbors.Count + 1));
        args.Damage = splitDamage;

        try
        {
            _isSplittingDamage = true;
            foreach (var neighbor in neighbors)
            {
                _damageableSystem.TryChangeDamage(neighbor, new DamageSpecifier(splitDamage), ignoreResistances: true);
            }
        }
        finally
        {
            _isSplittingDamage = false;
        }
    }

    public void TriggerSoriumVortex(EntityCoordinates center, float range = 3.5f, float throwSpeed = 8f)
    {
        var centerPos = _transform.ToMapCoordinates(center).Position;

        foreach (var ent in _entityLookup.GetEntitiesInRange(center, range))
        {
            if (HasComp<BlobTileComponent>(ent) || HasComp<BlobMobComponent>(ent) || HasComp<BlobObserverComponent>(ent))
                continue;

            var xform = Transform(ent);
            if (xform.Anchored)
                continue;

            if (!TryComp<PhysicsComponent>(ent, out var physics) || physics.BodyType == BodyType.Static)
                continue;

            var dir = _transform.GetWorldPosition(ent) - centerPos;
            if (dir.LengthSquared() < 0.001f)
                dir = _random.NextAngle().ToVec();

            _throwing.TryThrow(ent, dir.Normalized() * range, throwSpeed);
        }
    }

    public void ExtinguishAndSplash(EntityCoordinates coords, float waterAmount, float lubeAmount)
    {
        var sol = new Solution();
        sol.AddReagent("Water", FixedPoint2.New(waterAmount));
        sol.AddReagent("SpaceLube", FixedPoint2.New(lubeAmount));
        _puddle.TrySpillAt(coords, sol, out _);

        foreach (var flammable in _entityLookup.GetEntitiesInRange<FlammableComponent>(coords, 1.5f))
        {
            _flammable.Extinguish(flammable.Owner, flammable.Comp);
        }
    }

    public bool TryExpandFreeFromTile(Entity<BlobTileComponent> sourceTile, Entity<BlobCoreComponent> core)
    {
        var xform = Transform(sourceTile.Owner);
        if (!TryComp<MapGridComponent>(xform.GridUid, out var grid))
            return false;

        var curTile = _mapSystem.CoordinatesToTile(xform.GridUid.Value, grid, xform.Coordinates);
        _random.Shuffle(_directions);

        foreach (var dir in _directions)
        {
            if (!CheckTile((xform.GridUid.Value, grid), curTile + dir, out var targetCoords))
                continue;

            if (HasBlockingAnchoredEntity((xform.GridUid.Value, grid), targetCoords.Value))
                continue;

            return _blobCoreSystem.TransformBlobTile(null, core, null, BlobTileType.Normal, targetCoords.Value);
        }

        return false;
    }

    private bool HasBlockingAnchoredEntity(Entity<MapGridComponent> grid, EntityCoordinates coords)
    {
        foreach (var uid in _mapSystem.GetAnchoredEntities(grid, grid, coords))
        {
            if (TryComp<PhysicsComponent>(uid, out var physics) &&
                physics is { Hard: true, CanCollide: true } &&
                !HasComp<SubFloorHideComponent>(uid) &&
                !HasComp<PuddleComponent>(uid))
            {
                return true;
            }
        }

        return false;
    }

    private void TryShiftOnDamage(Entity<BlobTileComponent> ent)
    {
        var candidates = new List<EntityUid>();
        foreach (var tile in _entityLookup.GetEntitiesInRange<BlobTileComponent>(Transform(ent.Owner).Coordinates, 1.5f))
        {
            if (tile.Owner == ent.Owner || tile.Comp.Core?.Owner != ent.Comp.Core?.Owner)
                continue;

            if (tile.Comp.BlobTileType == BlobTileType.Normal ||
                (tile.Comp.BlobTileType == BlobTileType.Strong && _random.Prob(0.25f)))
            {
                candidates.Add(tile.Owner);
            }
        }

        if (candidates.Count == 0)
            return;

        var target = _random.Pick(candidates);
        SwapBlobTiles(ent.Owner, target);
    }

    public void SwapBlobTiles(EntityUid first, EntityUid second)
    {
        var firstCoords = Transform(first).Coordinates;
        var secondCoords = Transform(second).Coordinates;

        _transform.SetCoordinates(first, secondCoords);
        _transform.SetCoordinates(second, firstCoords);

        var firstXform = Transform(first);
        if (!firstXform.Anchored)
            _transform.AnchorEntity(first, firstXform);

        var secondXform = Transform(second);
        if (!secondXform.Anchored)
            _transform.AnchorEntity(second, secondXform);
    }

    private readonly List<Vector2i> _directions = new()
    {
        Vector2i.Up,
        Vector2i.Down,
        Vector2i.Left,
        Vector2i.Right,
    };

    private void OnPulsed(EntityUid uid, BlobTileComponent component, BlobTileGetPulseEvent args)
    {
        if (args.Handled
            || !CoreQuery.TryComp(component.Core, out var coreComp))
            return;

        HealTile((uid, component));

        if (!_random.Prob(0.35f))
            return;

        // Automatically grow/attack somewhere by simulating an interaction.
        var xform = Transform(uid);
        if (!TryComp<MapGridComponent>(xform.GridUid, out var grid))
            return;

        var curTile = _mapSystem.CoordinatesToTile(xform.GridUid.Value, grid, xform.Coordinates);
        EntityCoordinates? clickLocation = null;

        _random.Shuffle(_directions);
        foreach (var dir in _directions)
        {
            if (CheckTile((xform.GridUid.Value, grid), curTile + dir, out clickLocation))
                break;
        }

        if (clickLocation == null
            || !_observerQuery.TryComp(coreComp.Observer, out var observerComp))
            return;

        var ev = new AfterInteractEvent(coreComp.Observer.Value, EntityUid.Invalid, null, clickLocation.Value, true);
        _blobCoreActionSystem.OnInteract(coreComp.Observer.Value, observerComp, ev, false);
        args.Handled = true;
    }

    private void HealTile(Entity<BlobTileComponent> ent)
    {
        var healCore = new DamageSpecifier();
        var multiplier = 5f;

        if (HasComp<BlobCoreComponent>(ent.Owner) &&
            CoreQuery.TryComp(ent.Comp.Core, out var coreComp) &&
            coreComp.CurrentChem == BlobChemType.NetworkedFibers)
        {
            multiplier = 6.25f;
        }

        foreach (var keyValuePair in ent.Comp.HealthOfPulse.DamageDict)
        {
            healCore.DamageDict.TryAdd(keyValuePair.Key, keyValuePair.Value * multiplier);
        }

        _damageableSystem.TryChangeDamage(ent.Owner, healCore);
    }

    private bool CheckTile(
        Entity<MapGridComponent> grid,
        Vector2i tile,
        [NotNullWhen(true)] out EntityCoordinates? position)
    {
        position = null;
        var picked = _mapSystem.GridTileToLocal(grid, grid, tile);

        // Check it for other blob tiles
        var anchored = _mapSystem.GetAnchoredEntities(grid, grid, picked);
        foreach (var uid in anchored)
        {
            if (_tileQuery.HasComp(uid))
                return false;
        }

        // Don't automatically grow in space
        var targetTile = _mapSystem.GetTileRef(grid, grid, picked);
        if (targetTile.Tile.IsEmpty)
            return false;

        position = picked;
        return true;
    }

    protected override void TryUpgrade(Entity<BlobTileComponent> target, Entity<BlobCoreComponent> core, EntityUid observer)
    {
        var coords = Transform(target).Coordinates;

        if (target.Comp.BlobTileType == BlobTileType.Reflective)
            return;

        var nearNode = _blobCoreSystem.GetNearNode(coords, core.Comp.TilesRadiusLimit);
        if (nearNode == null)
            return;

        var ev = new BlobTransformTileActionEvent(
            performer: observer,
            target: coords,
            transformFrom: target.Comp.BlobTileType,
            tileType: BlobTileType.Invalid,
            requireNode: false);

        ev.TileType = ev.TransformFrom switch
        {
            BlobTileType.Normal => BlobTileType.Strong,
            BlobTileType.Strong => BlobTileType.Reflective,
            _ => BlobTileType.Invalid
        };

        RaiseLocalEvent(core, ev);
    }

    public void SwapSpecials(Entity<BlobNodeComponent> from, Entity<BlobNodeComponent> to)
    {
        (from.Comp.BlobFactory, to.Comp.BlobFactory) = (to.Comp.BlobFactory, from.Comp.BlobFactory);
        (from.Comp.BlobResource, to.Comp.BlobResource) = (to.Comp.BlobResource, from.Comp.BlobResource);
        Dirty(from);
        Dirty(to);
    }

    public bool IsEmptySpecial(Entity<BlobNodeComponent> node, BlobTileType tile)
    {
        return tile switch
        {
            BlobTileType.Factory => node.Comp.BlobFactory == null || TerminatingOrDeleted(node.Comp.BlobFactory),
            BlobTileType.Resource => node.Comp.BlobResource == null || TerminatingOrDeleted(node.Comp.BlobResource),
            _ => false
        };
    }

    public void DoLunge(EntityUid from, EntityUid target)
    {
        if(!TransformQuery.TryComp(from, out var userXform))
            return;

        var targetPos = _transform.GetWorldPosition(target);
        var localPos = Vector2.Transform(targetPos, _transform.GetInvWorldMatrix(userXform));
        localPos = userXform.LocalRotation.RotateVec(localPos);

        RaiseNetworkEvent(new BlobAttackEvent(GetNetEntity(from), GetNetEntity(target), localPos), Filter.Pvs(from));
    }
}
