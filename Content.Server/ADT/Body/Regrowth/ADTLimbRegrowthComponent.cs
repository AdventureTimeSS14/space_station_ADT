using Content.Shared.Body;
using Content.Shared.Nutrition.Prototypes;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Body.Regrowth;

[RegisterComponent]
public sealed partial class ADTLimbRegrowthComponent : Component
{
    [DataField(required: true)]
    public EntProtoId Action;

    [DataField]
    public EntityUid? ActionEntity;

    [DataField]
    public ProtoId<OrganCategoryPrototype> AppearanceSource = "Torso";

    [DataField]
    public ProtoId<SatiationTypePrototype> Satiation = "Hunger";

    [DataField]
    public float MinSatiation = 110f;

    [DataField]
    public float SatiationCost = 22f;

    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(45);

    [DataField]
    public SoundSpecifier? Sound;
}
