using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Vampire.Prototypes;

[DataDefinition]
public sealed partial class VampireImpact
{
    [DataField]
    public SoundSpecifier? Sound;

    [DataField]
    public EntProtoId? Effect;

    [DataField]
    public float Range = 5f;

    [DataField]
    public float CameraKick;
}
