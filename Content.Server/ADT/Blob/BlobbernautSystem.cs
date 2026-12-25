// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Electrocution;
using Content.Server.Emp;
using Content.Server.Explosion.EntitySystems;
using Content.Shared.ADT.Blob;
using Content.Shared.ADT.Blob.Components;
using Content.Shared.Atmos.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Humanoid;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.FixedPoint;
using Robust.Server.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.ADT.Blob;

public sealed class BlobbernautSystem : SharedBlobbernautSystem
{
    [Dependency] private EntityLookupSystem _entityLookupSystem = default!;
    [Dependency] private DamageableSystem _damageableSystem = default!;
    [Dependency] private readonly BloodstreamSystem _bloodstream = default!;

    [Dependency] private ExplosionSystem _explosionSystem = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private EmpSystem _empSystem = default!;
    [Dependency] private MobStateSystem _mobStateSystem = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private BlobTileSystem _blobTileSystem = default!;
    [Dependency] private SharedStaminaSystem _stamina = default!;
    [Dependency] private ElectrocutionSystem _electrocution = default!;
    [Dependency] private FlammableSystem _flammable = default!;
    //private EntityQuery<MapGridComponent> _mapGridQuery;
    private EntityQuery<BlobTileComponent> _tileQuery;
    private EntityQuery<BlobCoreComponent> _coreQuery;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<BlobbernautComponent, MeleeHitEvent>(OnMeleeHit);

        //_mapGridQuery = GetEntityQuery<MapGridComponent>();
        _tileQuery = GetEntityQuery<BlobTileComponent>();
        _coreQuery = GetEntityQuery<BlobCoreComponent>();
    }


    private readonly HashSet<Entity<BlobTileComponent>> _entitySet = new();


    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var blobFactoryQuery = EntityQueryEnumerator<BlobbernautComponent, MobStateComponent>();
        while (blobFactoryQuery.MoveNext(out var ent, out var comp, out var mobStateComponent))
        {
            if (_mobStateSystem.IsDead(ent,mobStateComponent))
                continue;

            comp.NextDamage += frameTime;

            if (comp.DamageFrequency > comp.NextDamage)
                continue;

            comp.NextDamage -= comp.DamageFrequency;

            if (TerminatingOrDeleted(comp.Factory))
            {
                TryChangeDamage("blobberaut-factory-destroy", ent, comp.Damage);
                continue;
            }

            var xform = Transform(ent);

            if (xform.GridUid == null)
                continue;

            var mapPos = _transform.ToMapCoordinates(xform.Coordinates);

            _entitySet.Clear();
            _entityLookupSystem.GetEntitiesInRange(mapPos.MapId, mapPos.Position, 1f, _entitySet);

            if(_entitySet.Count != 0)
                continue;

            TryChangeDamage("blobberaut-not-on-blob-tile", ent, comp.Damage);
        }
    }

    private void OnMeleeHit(EntityUid uid, BlobbernautComponent component, MeleeHitEvent args)
    {
        if (args.HitEntities.Count < 1)
            return;
        if (!_tileQuery.TryComp(component.Factory, out var blobTileComponent))
            return;
        if (!_coreQuery.TryComp(blobTileComponent.Core, out var blobCoreComponent))
            return;

        switch (blobCoreComponent.CurrentChem)
        {
            case BlobChemType.ExplosiveLattice:
                _explosionSystem.QueueExplosion(args.HitEntities.FirstOrDefault(), blobCoreComponent.BlobExplosive, 4, 1, 2, maxTileBreak: 0);
                break;
            case BlobChemType.ElectromagneticWeb:
            {
                var xform = Transform(args.HitEntities.FirstOrDefault());
                if (_random.Prob(0.2f))
                    _empSystem.EmpPulse(_transform.GetMapCoordinates(xform), 3f, 50f, TimeSpan.FromSeconds(3f));
                break;
            }
            case BlobChemType.RegenerativeMateria:
            {
                foreach (var hit in args.HitEntities)
                {
                    if (TryComp<BloodstreamComponent>(hit, out var bloodstream))
                    {
                        var sol = new Solution("Lexorin", FixedPoint2.New(2.5f));
                        _bloodstream.TryAddToBloodstream((hit, bloodstream), sol);
                    }
                }
                break;
            }
            case BlobChemType.SynchronousMesh:
            {
                var bonusDamage = new DamageSpecifier
                {
                    DamageDict = new Dictionary<ProtoId<DamageTypePrototype>, FixedPoint2>
                    {
                        { "Blunt", 5 }
                    }
                };

                foreach (var hit in args.HitEntities)
                {
                    if (!HasComp<MobStateComponent>(hit) || _mobStateSystem.IsDead(hit))
                        continue;

                    foreach (var nearbyTile in _entityLookupSystem.GetEntitiesInRange<BlobTileComponent>(Transform(hit).Coordinates, 1.5f))
                    {
                        if (nearbyTile.Comp.Core?.Owner != blobTileComponent.Core?.Owner)
                            continue;

                        if (TerminatingOrDeleted(hit))
                            break;

                        _blobTileSystem.DoLunge(nearbyTile.Owner, hit);
                        _damageableSystem.TryChangeDamage(hit, new DamageSpecifier(bonusDamage));
                    }
                }
                break;
            }
            case BlobChemType.BlobSorium:
            {
                if (_random.Prob(0.3f))
                    _blobTileSystem.TriggerSoriumVortex(Transform(args.HitEntities.FirstOrDefault()).Coordinates);
                break;
            }
            case BlobChemType.EnergizedJelly:
            {
                foreach (var hit in args.HitEntities)
                {
                    _stamina.TakeStaminaDamage(hit, 22f);
                    if (_random.Prob(0.25f))
                        _electrocution.TryDoElectrocution(hit, uid, 10, TimeSpan.FromSeconds(1.5), true);
                }
                break;
            }
            case BlobChemType.PressurizedSlime:
            {
                foreach (var hit in args.HitEntities)
                {
                    _stamina.TakeStaminaDamage(hit, 16f);
                    if (TryComp<FlammableComponent>(hit, out var targetFlammable))
                        _flammable.Extinguish(hit, targetFlammable);
                    if (_random.Prob(0.5f))
                        _blobTileSystem.ExtinguishAndSplash(Transform(hit).Coordinates, 15f, 5f);
                }
                break;
            }
            case BlobChemType.RadioactiveGel:
            {
                foreach (var hit in args.HitEntities)
                {
                    if (TryComp<BloodstreamComponent>(hit, out var radBlood))
                    {
                        var sol = new Solution("Uranium", FixedPoint2.New(3.5f));
                        _bloodstream.TryAddToBloodstream((hit, radBlood), sol);
                    }
                }
                break;
            }
            case BlobChemType.DistributedNeurons:
            {
                foreach (var hit in args.HitEntities)
                {
                    if (!HasComp<HumanoidProfileComponent>(hit))
                        continue;

                    if (_mobStateSystem.IsCritical(hit))
                    {
                        var finishDmg = new DamageSpecifier
                        {
                            DamageDict = new Dictionary<ProtoId<DamageTypePrototype>, FixedPoint2>
                            {
                                { "Poison", 200 }
                            }
                        };
                        _damageableSystem.TryChangeDamage(hit, finishDmg);
                    }
                }
                break;
            }
        }
    }

    private bool TryChangeDamage(string msg, EntityUid ent, DamageSpecifier dmg)
    {
        _popup.PopupEntity(Loc.GetString(msg), ent, ent, PopupType.LargeCaution);
        return _damageableSystem.TryChangeDamage(ent, dmg);
    }
}
