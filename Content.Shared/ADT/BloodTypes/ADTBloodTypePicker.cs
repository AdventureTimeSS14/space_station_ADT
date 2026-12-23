using System.Linq;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.BloodTypes;

public static class ADTBloodTypePicker
{
    private const uint HashOffset = 2166136261;
    private const uint HashPrime = 16777619;
    private const uint HashSteps = 10000;

    public static List<ADTBloodTypePrototype> GetOrdered(IPrototypeManager prototypes)
    {
        return prototypes.EnumeratePrototypes<ADTBloodTypePrototype>()
            .OrderBy(type => type.Order)
            .ToList();
    }

    public static ProtoId<ADTBloodTypePrototype>? Pick(IPrototypeManager prototypes, float roll)
    {
        var types = GetOrdered(prototypes);
        if (types.Count == 0)
            return null;

        var left = roll * types.Sum(type => type.Weight);
        foreach (var type in types)
        {
            left -= type.Weight;
            if (left <= 0f)
                return new ProtoId<ADTBloodTypePrototype>(type.ID);
        }

        return new ProtoId<ADTBloodTypePrototype>(types[^1].ID);
    }

    public static ProtoId<ADTBloodTypePrototype>? PickForName(IPrototypeManager prototypes, string name)
    {
        var hash = HashOffset;
        foreach (var symbol in name)
        {
            hash = unchecked((hash ^ symbol) * HashPrime);
        }

        return Pick(prototypes, hash % HashSteps / (float) HashSteps);
    }
}
