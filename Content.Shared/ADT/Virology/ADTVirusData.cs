using System.Linq;
using Content.Shared.Chemistry.Reagent;
using Robust.Shared.Serialization;
using Robust.Shared.ViewVariables;

namespace Content.Shared.ADT.Virology;

[ImplicitDataDefinitionForInheritors, Serializable, NetSerializable]
public sealed partial class ADTVirusData : ReagentData
{
    private static int _lastKey;

    private int _key = ++_lastKey;

    [NonSerialized]
    private List<ADTDisease>? _diseases = new();

    [NonSerialized]
    private HashSet<string>? _resistances = new();

    [DataField]
    [ViewVariables(VVAccess.ReadWrite)]
    public List<ADTDisease> Diseases
    {
        get => _diseases ?? new List<ADTDisease>();
        set => _diseases = value;
    }

    [DataField]
    [ViewVariables(VVAccess.ReadWrite)]
    public HashSet<string> Resistances
    {
        get => _resistances ?? new HashSet<string>();
        set => _resistances = value;
    }

    [ViewVariables]
    public string DiseaseIds => string.Join(", ", Diseases.Select(d => d.GetId()));

    public override ReagentData Clone()
    {
        return new ADTVirusData
        {
            _key = _key,
            _diseases = _diseases?.Select(d => d.Copy()).ToList(),
            _resistances = _resistances == null ? null : new HashSet<string>(_resistances),
        };
    }

    public override bool Equals(ReagentData? other)
    {
        if (other is not ADTVirusData data)
            return false;

        if (_diseases == null || data._diseases == null)
            return _diseases == data._diseases || _key == data._key;

        if (!Resistances.SetEquals(data.Resistances))
            return false;

        if (Diseases.Count != data.Diseases.Count)
            return false;

        var ids = Diseases.Select(d => d.GetId()).OrderBy(i => i, StringComparer.Ordinal);
        var otherIds = data.Diseases.Select(d => d.GetId()).OrderBy(i => i, StringComparer.Ordinal);
        return ids.SequenceEqual(otherIds);
    }

    public override int GetHashCode()
    {
        return 17;
    }
}

[ImplicitDataDefinitionForInheritors, Serializable, NetSerializable]
public sealed partial class ADTVaccineData : ReagentData
{
    [DataField]
    [ViewVariables(VVAccess.ReadWrite)]
    public HashSet<string> Ids = new();

    [ViewVariables]
    public string VaccineIds => string.Join(", ", Ids);

    public override ReagentData Clone()
    {
        return new ADTVaccineData
        {
            Ids = new HashSet<string>(Ids),
        };
    }

    public override bool Equals(ReagentData? other)
    {
        return other is ADTVaccineData data && Ids.SetEquals(data.Ids);
    }

    public override int GetHashCode()
    {
        var hash = 19;
        foreach (var id in Ids.OrderBy(i => i, StringComparer.Ordinal))
        {
            hash = hash * 31 + id.GetHashCode();
        }

        return hash;
    }
}
