using Content.Shared.Damage.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Wendigo.Loot;

[RegisterComponent]
public sealed partial class ADTPolarBearFormComponent : Component
{
    [DataField]
    public ProtoId<DamageGroupPrototype> ConvertGroup = "Brute";
}
