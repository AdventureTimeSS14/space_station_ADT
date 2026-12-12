// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Collections;
using System.Diagnostics.Contracts;
using Content.Shared.ADT.Blob.Components;
using Content.Shared.Damage;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Blob;

#region BlobChemTypedStorage
[Serializable]
public abstract class BlobChemTypedStorage<T> : IEnumerable
{
    public abstract T BlazingOil { get; set; }
    public abstract T ReactiveSpines { get; set; }
    public abstract T RegenerativeMateria { get; set; }
    public abstract T ExplosiveLattice { get; set; }
    public abstract T ElectromagneticWeb { get; set; }
    public abstract T ComatoseFiber { get; set; }
    public abstract T ChainCoating { get; set; }
    public abstract T SinewyTendons { get; set; }
    public abstract T CorrosiveSlime { get; set; }
    public abstract T CryogenicPoison { get; set; }
    public abstract T SynchronousMesh { get; set; }
    public abstract T NetworkedFibers { get; set; }
    public abstract T BlobSorium { get; set; }
    public abstract T EnergizedJelly { get; set; }
    public abstract T PressurizedSlime { get; set; }
    public abstract T RadioactiveGel { get; set; }
    public abstract T ReplicatingFoam { get; set; }
    public abstract T ShiftingFragments { get; set; }
    public abstract T DistributedNeurons { get; set; }

    // Indexer to access fields via BlobChemType enumeration
    [Pure]
    public T this[BlobChemType type]
    {
        get => type switch
        {
            BlobChemType.BlazingOil => BlazingOil,
            BlobChemType.ReactiveSpines => ReactiveSpines,
            BlobChemType.RegenerativeMateria => RegenerativeMateria,
            BlobChemType.ExplosiveLattice => ExplosiveLattice,
            BlobChemType.ElectromagneticWeb => ElectromagneticWeb,
            BlobChemType.ComatoseFiber => ComatoseFiber,
            BlobChemType.ChainCoating => ChainCoating,
            BlobChemType.SinewyTendons => SinewyTendons,
            BlobChemType.CorrosiveSlime => CorrosiveSlime,
            BlobChemType.CryogenicPoison => CryogenicPoison,
            BlobChemType.SynchronousMesh => SynchronousMesh,
            BlobChemType.NetworkedFibers => NetworkedFibers,
            BlobChemType.BlobSorium => BlobSorium,
            BlobChemType.EnergizedJelly => EnergizedJelly,
            BlobChemType.PressurizedSlime => PressurizedSlime,
            BlobChemType.RadioactiveGel => RadioactiveGel,
            BlobChemType.ReplicatingFoam => ReplicatingFoam,
            BlobChemType.ShiftingFragments => ShiftingFragments,
            BlobChemType.DistributedNeurons => DistributedNeurons,
            _ => throw new ArgumentOutOfRangeException(nameof(type), $"Unknown chemical type: {type}")
        };
        set
        {
            switch (type)
            {
                case BlobChemType.BlazingOil:
                    BlazingOil = value;
                    break;
                case BlobChemType.ReactiveSpines:
                    ReactiveSpines = value;
                    break;
                case BlobChemType.RegenerativeMateria:
                    RegenerativeMateria = value;
                    break;
                case BlobChemType.ExplosiveLattice:
                    ExplosiveLattice = value;
                    break;
                case BlobChemType.ElectromagneticWeb:
                    ElectromagneticWeb = value;
                    break;
                case BlobChemType.ComatoseFiber:
                    ComatoseFiber = value;
                    break;
                case BlobChemType.ChainCoating:
                    ChainCoating = value;
                    break;
                case BlobChemType.SinewyTendons:
                    SinewyTendons = value;
                    break;
                case BlobChemType.CorrosiveSlime:
                    CorrosiveSlime = value;
                    break;
                case BlobChemType.CryogenicPoison:
                    CryogenicPoison = value;
                    break;
                case BlobChemType.SynchronousMesh:
                    SynchronousMesh = value;
                    break;
                case BlobChemType.NetworkedFibers:
                    NetworkedFibers = value;
                    break;
                case BlobChemType.BlobSorium:
                    BlobSorium = value;
                    break;
                case BlobChemType.EnergizedJelly:
                    EnergizedJelly = value;
                    break;
                case BlobChemType.PressurizedSlime:
                    PressurizedSlime = value;
                    break;
                case BlobChemType.RadioactiveGel:
                    RadioactiveGel = value;
                    break;
                case BlobChemType.ReplicatingFoam:
                    ReplicatingFoam = value;
                    break;
                case BlobChemType.ShiftingFragments:
                    ShiftingFragments = value;
                    break;
                case BlobChemType.DistributedNeurons:
                    DistributedNeurons = value;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(type), $"Unknown chemical type: {type}");
            }
        }
    }

    // Method for adding a value
    public void Add(BlobChemType key, T value)
    {
        this[key] = value;
    }

    // Realization IEnumerable
    public IEnumerator<KeyValuePair<BlobChemType, T>> GetEnumerator()
    {
        yield return new KeyValuePair<BlobChemType, T>(BlobChemType.BlazingOil, BlazingOil);
        yield return new KeyValuePair<BlobChemType, T>(BlobChemType.ReactiveSpines, ReactiveSpines);
        yield return new KeyValuePair<BlobChemType, T>(BlobChemType.RegenerativeMateria, RegenerativeMateria);
        yield return new KeyValuePair<BlobChemType, T>(BlobChemType.ExplosiveLattice, ExplosiveLattice);
        yield return new KeyValuePair<BlobChemType, T>(BlobChemType.ElectromagneticWeb, ElectromagneticWeb);
        yield return new KeyValuePair<BlobChemType, T>(BlobChemType.ComatoseFiber, ComatoseFiber);
        yield return new KeyValuePair<BlobChemType, T>(BlobChemType.ChainCoating, ChainCoating);
        yield return new KeyValuePair<BlobChemType, T>(BlobChemType.SinewyTendons, SinewyTendons);
        yield return new KeyValuePair<BlobChemType, T>(BlobChemType.CorrosiveSlime, CorrosiveSlime);
        yield return new KeyValuePair<BlobChemType, T>(BlobChemType.CryogenicPoison, CryogenicPoison);
        yield return new KeyValuePair<BlobChemType, T>(BlobChemType.SynchronousMesh, SynchronousMesh);
        yield return new KeyValuePair<BlobChemType, T>(BlobChemType.NetworkedFibers, NetworkedFibers);
        yield return new KeyValuePair<BlobChemType, T>(BlobChemType.BlobSorium, BlobSorium);
        yield return new KeyValuePair<BlobChemType, T>(BlobChemType.EnergizedJelly, EnergizedJelly);
        yield return new KeyValuePair<BlobChemType, T>(BlobChemType.PressurizedSlime, PressurizedSlime);
        yield return new KeyValuePair<BlobChemType, T>(BlobChemType.RadioactiveGel, RadioactiveGel);
        yield return new KeyValuePair<BlobChemType, T>(BlobChemType.ReplicatingFoam, ReplicatingFoam);
        yield return new KeyValuePair<BlobChemType, T>(BlobChemType.ShiftingFragments, ShiftingFragments);
        yield return new KeyValuePair<BlobChemType, T>(BlobChemType.DistributedNeurons, DistributedNeurons);
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
#endregion

[DataDefinition, Serializable, NetSerializable]
public sealed partial class BlobChemColors : BlobChemTypedStorage<Color>
{
    [DataField]
    public override Color BlazingOil { get; set; } = default!;
    [DataField]
    public override Color ReactiveSpines { get; set; } = default!;
    [DataField]
    public override Color RegenerativeMateria { get; set; } = default!;
    [DataField]
    public override Color ExplosiveLattice { get; set; } = default!;
    [DataField]
    public override Color ElectromagneticWeb { get; set; } = default!;
    [DataField]
    public override Color ComatoseFiber { get; set; } = default!;
    [DataField]
    public override Color ChainCoating { get; set; } = default!;
    [DataField]
    public override Color SinewyTendons { get; set; } = default!;
    [DataField]
    public override Color CorrosiveSlime { get; set; } = default!;
    [DataField]
    public override Color CryogenicPoison { get; set; } = default!;
    [DataField]
    public override Color SynchronousMesh { get; set; } = default!;
    [DataField]
    public override Color NetworkedFibers { get; set; } = default!;
    [DataField]
    public override Color BlobSorium { get; set; } = default!;
    [DataField]
    public override Color EnergizedJelly { get; set; } = default!;
    [DataField]
    public override Color PressurizedSlime { get; set; } = default!;
    [DataField]
    public override Color RadioactiveGel { get; set; } = default!;
    [DataField]
    public override Color ReplicatingFoam { get; set; } = default!;
    [DataField]
    public override Color ShiftingFragments { get; set; } = default!;
    [DataField]
    public override Color DistributedNeurons { get; set; } = default!;
}

[DataDefinition, Serializable, NetSerializable]
public sealed partial class BlobChemDamage : BlobChemTypedStorage<DamageSpecifier>
{
    [DataField]
    public override DamageSpecifier BlazingOil { get; set; } = default!;
    [DataField]
    public override DamageSpecifier ReactiveSpines { get; set; } = default!;
    [DataField]
    public override DamageSpecifier RegenerativeMateria { get; set; } = default!;
    [DataField]
    public override DamageSpecifier ExplosiveLattice { get; set; } = default!;
    [DataField]
    public override DamageSpecifier ElectromagneticWeb { get; set; } = default!;
    [DataField]
    public override DamageSpecifier ComatoseFiber { get; set; } = default!;
    [DataField]
    public override DamageSpecifier ChainCoating { get; set; } = default!;
    [DataField]
    public override DamageSpecifier SinewyTendons { get; set; } = default!;
    [DataField]
    public override DamageSpecifier CorrosiveSlime { get; set; } = default!;
    [DataField]
    public override DamageSpecifier CryogenicPoison { get; set; } = default!;
    [DataField]
    public override DamageSpecifier SynchronousMesh { get; set; } = default!;
    [DataField]
    public override DamageSpecifier NetworkedFibers { get; set; } = default!;
    [DataField]
    public override DamageSpecifier BlobSorium { get; set; } = default!;
    [DataField]
    public override DamageSpecifier EnergizedJelly { get; set; } = default!;
    [DataField]
    public override DamageSpecifier PressurizedSlime { get; set; } = default!;
    [DataField]
    public override DamageSpecifier RadioactiveGel { get; set; } = default!;
    [DataField]
    public override DamageSpecifier ReplicatingFoam { get; set; } = default!;
    [DataField]
    public override DamageSpecifier ShiftingFragments { get; set; } = default!;
    [DataField]
    public override DamageSpecifier DistributedNeurons { get; set; } = default!;
}