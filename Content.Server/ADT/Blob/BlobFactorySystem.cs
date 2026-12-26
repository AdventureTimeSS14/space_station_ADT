// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Server.ADT.Blob.Components;
using Content.Shared.ADT.Blob.Components;
using Content.Server.Popups;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Damage;
using Content.Shared.Destructible;
using Content.Shared.Explosion.Components;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs.Systems;
using Content.Shared.Trigger.Components.Effects;
using Content.Shared.Weapons.Melee;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Blob;

public sealed class BlobFactorySystem : EntitySystem
{
    [Dependency] private readonly BlobCoreSystem _blobCoreSystem = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private MobStateSystem _mobState = default!;


    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BlobFactoryComponent, BlobSpecialGetPulseEvent>(OnPulsed);
        SubscribeLocalEvent<BlobFactoryComponent, ProduceBlobbernautEvent>(OnProduceBlobbernaut);
        SubscribeLocalEvent<BlobFactoryComponent, DestructionEventArgs>(OnDestruction);

    }

    private void OnDestruction(EntityUid uid, BlobFactoryComponent component, DestructionEventArgs args)
    {
        if (TryComp<BlobbernautComponent>(component.Blobbernaut, out var blobbernautComponent))
        {
            blobbernautComponent.Factory = null;
        }
    }

    private void OnProduceBlobbernaut(EntityUid uid, BlobFactoryComponent component, ProduceBlobbernautEvent args)
    {
        if (component.Blobbernaut != null)
            return;

        if (!TryComp<BlobTileComponent>(uid, out var blobTileComponent) || blobTileComponent.Core == null)
            return;

        if (!TryComp<BlobCoreComponent>(blobTileComponent.Core, out var blobCoreComponent))
            return;

        var xform = Transform(uid);

        var blobbernaut = Spawn(component.BlobbernautId, xform.Coordinates);

        component.Blobbernaut = blobbernaut;
        if (TryComp<BlobbernautComponent>(blobbernaut, out var blobbernautComponent))
        {
            blobbernautComponent.Factory = uid;
            blobbernautComponent.Color = blobCoreComponent.ChemСolors[blobCoreComponent.CurrentChem];
            Dirty(blobbernaut, blobbernautComponent);
        }
        if (TryComp<MeleeWeaponComponent>(blobbernaut, out var meleeWeaponComponent))
        {
            var blobbernautDamage = new DamageSpecifier();
            foreach (var keyValuePair in blobCoreComponent.ChemDamageDict[blobCoreComponent.CurrentChem].DamageDict)
            {
                blobbernautDamage.DamageDict.Add(keyValuePair.Key, keyValuePair.Value * 0.8f);
            }
            meleeWeaponComponent.Damage = blobbernautDamage;
        }

        _blobCoreSystem.ChangeBlobEntChem(blobbernaut, blobCoreComponent.CurrentChem);
    }

    private const string Phlogiston = "Phlogiston";

    private const string TearGas = "TearGas";

    private const string UltraChloralHydrate = "ADTUltraChloralHydrate";

    private const string PolytrinicAcid = "PolytrinicAcid";

    private const string Ipecac = "Ipecac";

    private const string Razorium = "Razorium";

    private const string Fresium = "Fresium";

    private const string Lexorin = "Lexorin";

    private const string Mold = "Mold";

    private const string Bicaridine = "Bicaridine";

    private const string Aluminium = "Aluminium";
    private const string Iron = "Iron";
    private const string Uranium = "Uranium";
    private const string Toxin = "Toxin";
    private const string Histamine = "Histamine";
    private const string Water = "Water";
    private const string SpaceLube = "SpaceLube";
    private const string UnstableMutagen = "UnstableMutagen";
    private const string MindbreakerToxin = "MindbreakerToxin";
    private const string MuteToxin = "MuteToxin";
    private const string HeartbreakerToxin = "HeartbreakerToxin";

    public BlobPodComponent SetupBlobPod(EntityUid pod, EntityUid coreUid, BlobChemType currentChem)
    {
        var blobPod = EnsureComp<BlobPodComponent>(pod);
        blobPod.Core = coreUid;
        FillSmokeGas((pod, blobPod), currentChem);
        return blobPod;
    }

    private void FillSmokeGas(Entity<BlobPodComponent> ent, BlobChemType currentChem)
    {
        var blobGas = EnsureComp<SmokeOnTriggerComponent>(ent).Solution;
        switch (currentChem)
        {
            case BlobChemType.BlazingOil:
                blobGas.AddSolution(new Solution(Phlogiston, FixedPoint2.New(30))
                {
                    Temperature = 1000
                },_prototypeManager);
                break;
            case BlobChemType.ReactiveSpines:
                blobGas.AddSolution(new Solution(Mold, FixedPoint2.New(30)),_prototypeManager);
                break;
            case BlobChemType.RegenerativeMateria:
                blobGas.AddSolution(new Solution(Bicaridine, FixedPoint2.New(30)),_prototypeManager);
                break;
            case BlobChemType.ExplosiveLattice:
                blobGas.AddSolution(new Solution(Lexorin, FixedPoint2.New(30))
                {
                    Temperature = 1000
                },_prototypeManager);
                break;
            case BlobChemType.ElectromagneticWeb:
                blobGas.AddSolution(new Solution(Aluminium, FixedPoint2.New(10)){ CanReact = false },_prototypeManager);
                blobGas.AddSolution(new Solution(Iron, FixedPoint2.New(10)){ CanReact = false },_prototypeManager);
                blobGas.AddSolution(new Solution(Uranium, FixedPoint2.New(10)){ CanReact = false },_prototypeManager);
                break;
            case BlobChemType.ComatoseFiber:
                blobGas.AddSolution(new Solution(UltraChloralHydrate, FixedPoint2.New(30)), _prototypeManager);
                break;
            case BlobChemType.ChainCoating:
                blobGas.AddSolution(new Solution(Razorium, FixedPoint2.New(30)), _prototypeManager);
                break;
            case BlobChemType.SinewyTendons:
                blobGas.AddSolution(new Solution(Ipecac, FixedPoint2.New(30)), _prototypeManager);
                break;
            case BlobChemType.CorrosiveSlime:
                blobGas.AddSolution(new Solution(PolytrinicAcid, FixedPoint2.New(30)), _prototypeManager);
                break;
            case BlobChemType.CryogenicPoison:
                blobGas.AddSolution(new Solution(Fresium, FixedPoint2.New(30)), _prototypeManager);
                break;
            case BlobChemType.SynchronousMesh:
                blobGas.AddSolution(new Solution(Toxin, FixedPoint2.New(30)), _prototypeManager);
                break;
            case BlobChemType.NetworkedFibers:
                blobGas.AddSolution(new Solution(Histamine, FixedPoint2.New(30)), _prototypeManager);
                break;
            case BlobChemType.BlobSorium:
                blobGas.AddSolution(new Solution(Water, FixedPoint2.New(20)), _prototypeManager);
                blobGas.AddSolution(new Solution(SpaceLube, FixedPoint2.New(10)), _prototypeManager);
                break;
            case BlobChemType.EnergizedJelly:
                blobGas.AddSolution(new Solution(MuteToxin, FixedPoint2.New(30)), _prototypeManager);
                break;
            case BlobChemType.PressurizedSlime:
                blobGas.AddSolution(new Solution(Uranium, FixedPoint2.New(30)), _prototypeManager);
                break;
            case BlobChemType.RadioactiveGel:
                blobGas.AddSolution(new Solution(MindbreakerToxin, FixedPoint2.New(30)), _prototypeManager);
                break;
            case BlobChemType.ReplicatingFoam:
                blobGas.AddSolution(new Solution(UnstableMutagen, FixedPoint2.New(30)), _prototypeManager);
                break;
            case BlobChemType.ShiftingFragments:
                blobGas.AddSolution(new Solution(TearGas, FixedPoint2.New(15)), _prototypeManager);
                blobGas.AddSolution(new Solution(HeartbreakerToxin, FixedPoint2.New(15)), _prototypeManager);
                break;
            case BlobChemType.DistributedNeurons:
                blobGas.AddSolution(new Solution(TearGas, FixedPoint2.New(15)), _prototypeManager);
                blobGas.AddSolution(new Solution(HeartbreakerToxin, FixedPoint2.New(15)), _prototypeManager);
                break;
            default:
                blobGas.AddSolution(new Solution(TearGas, FixedPoint2.New(30)),_prototypeManager);
                break;
        }
    }

    private void OnPulsed(EntityUid uid, BlobFactoryComponent component, BlobSpecialGetPulseEvent args)
    {
        if (!TryComp<BlobTileComponent>(uid, out var blobTileComponent) || blobTileComponent.Core == null)
            return;

        if (!TryComp<BlobCoreComponent>(blobTileComponent.Core, out var blobCoreComponent))
            return;

        // forget dead pods
        component.BlobPods = component.BlobPods.Where(b => !TerminatingOrDeleted(b) && _mobState.IsAlive(b)).ToList();

        var maxPods = blobCoreComponent.CurrentChem == BlobChemType.SinewyTendons ? 5 : component.SpawnLimit;
        if (component.BlobPods.Count >= maxPods)
            return;

        if (component.Accumulator < component.AccumulateToSpawn)
        {
            component.Accumulator++;
            return;
        }

        var xform = Transform(uid);

        var pod = Spawn(component.Pod, xform.Coordinates);
        component.BlobPods.Add(pod);
        SetupBlobPod(pod, blobTileComponent.Core.Value, blobCoreComponent.CurrentChem);

        //smokeOnTrigger.SmokeColor = blobCoreComponent.ChemСolors[blobCoreComponent.CurrentChem];
        component.Accumulator = 0;
    }
}
