using Content.Shared.Humanoid.Markings;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Humanoid.Prototypes;

[Prototype]
public sealed partial class MarkingRandomFilterPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField]
    public List<string> Sprites = new();

    [DataField]
    public List<ProtoId<MarkingPrototype>> Markings = new();
}
