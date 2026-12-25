using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.AutoImplanter;

[RegisterComponent]
public sealed partial class AutoImplanterComponent : Component
{
    [DataField(required: true)]
    public List<EntProtoId> Implants = new();

    [DataField]
    public SoundSpecifier? Sound = new SoundPathSpecifier("/Audio/ADT/Medical/Surgery/saw.ogg");

    [DataField]
    public EntProtoId? Remains = "Ash";
}
