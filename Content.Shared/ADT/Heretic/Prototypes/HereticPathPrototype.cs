using Content.Shared.Store;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Heretic.Prototypes;

[Prototype("hereticPath")]
public sealed partial class HereticPathPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public ProtoId<StoreCategoryPrototype> Category;

    [DataField]
    public Color Color = Color.White;

    [DataField]
    public int Order;
}
