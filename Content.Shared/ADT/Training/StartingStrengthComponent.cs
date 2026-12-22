using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Training;

[RegisterComponent]
public sealed partial class StartingStrengthComponent : Component
{
    [DataField]
    public ProtoId<StrengthLevelPrototype> Level = "ADTStrengthStrong";
}
