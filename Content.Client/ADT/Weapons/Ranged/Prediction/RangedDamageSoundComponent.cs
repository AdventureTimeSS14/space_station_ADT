using Content.Shared.Damage.Prototypes;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Client.ADT.Weapons.Ranged.Prediction;

[RegisterComponent]
public sealed partial class RangedDamageSoundComponent : Component
{
    [DataField]
    public Dictionary<ProtoId<DamageGroupPrototype>, SoundSpecifier>? SoundGroups;

    [DataField]
    public Dictionary<ProtoId<DamageTypePrototype>, SoundSpecifier>? SoundTypes;
}
