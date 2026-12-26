using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared.ADT.FlamingDrinks;

[Prototype("adtFlamingDrinkVisuals")]
public sealed partial class ADTFlamingDrinkVisualsPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public ResPath Sprite;

    [DataField(required: true)]
    public string DefaultState = string.Empty;

    [DataField]
    public List<ADTFlamingDrinkFit> Fits = new();
}

[DataDefinition]
public sealed partial class ADTFlamingDrinkFit
{
    [DataField(required: true)]
    public string State = string.Empty;

    [DataField]
    public Vector2i Offset;

    [DataField(required: true)]
    public List<ResPath> Glasses = new();
}
