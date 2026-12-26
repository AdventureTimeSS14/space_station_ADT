using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Training;

[Prototype]
public sealed partial class StrengthModifierPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField]
    public ProtoId<StrengthLevelPrototype>? MinLevel;

    [DataField]
    public ProtoId<StrengthLevelPrototype>? MaxLevel;

    [DataField]
    public ProtoId<StrengthLevelPrototype>? GrantLevel;
}
