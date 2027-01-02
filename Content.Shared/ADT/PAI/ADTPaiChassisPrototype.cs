using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared.ADT.PAI;

[Prototype("adtPaiChassis")]
public sealed partial class ADTPaiChassisPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public LocId Category;

    [DataField]
    public ResPath Sprite = new("ADT/Mobs/Silicon/pai_hologram.rsi");

    [DataField(required: true)]
    public string State = string.Empty;

    [DataField]
    public string? MovingState;

    [DataField(required: true)]
    public string RestState = string.Empty;

    [DataField]
    public string? HeldPrefix;
}
