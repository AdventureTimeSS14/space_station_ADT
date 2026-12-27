using Content.Shared.ADT.Virology.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Virology.Components;

[RegisterComponent]
public sealed partial class ADTVirusImmuneComponent : Component
{
    [DataField]
    public bool Absolute;

    [DataField]
    public HashSet<ProtoId<ADTDiseasePrototype>> Exceptions = new();
}
