using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.BloodTypes;

[Prototype("adtBloodType")]
public sealed partial class ADTBloodTypePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public string Name = string.Empty;

    [DataField(required: true)]
    public string Label = string.Empty;

    [DataField(required: true)]
    public float Weight;

    [DataField(required: true)]
    public int Order;

    [DataField(required: true)]
    public HashSet<ProtoId<ADTBloodTypePrototype>> Accepts = new();
}
