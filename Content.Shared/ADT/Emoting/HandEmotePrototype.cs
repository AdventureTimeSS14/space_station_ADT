using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Whitelist;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared.ADT.Emoting;

[Prototype("handEmote")]
public sealed partial class HandEmotePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public SpriteSpecifier Icon = default!;

    [DataField]
    public int Priority;

    [DataField]
    public EntProtoId? Effect;

    [DataField]
    public EntProtoId? PerformEffect;

    [DataField]
    public EntProtoId? InitiatorPerformEffect;

    [DataField]
    public SoundSpecifier? Sound;

    [DataField]
    public LocId? AttemptSelfMessage;

    [DataField]
    public LocId? AttemptOthersMessage;

    [DataField(required: true)]
    public LocId InitiatorMessage;

    [DataField(required: true)]
    public LocId ResponderMessage;

    [DataField(required: true)]
    public LocId OthersMessage;

    [DataField]
    public bool ResponderLunge = true;

    [DataField]
    public bool RequiresConsent = true;

    [DataField]
    public bool Fallback;

    [DataField]
    public EntityWhitelist? TargetWhitelist;

    [DataField]
    public List<ProtoId<SpeciesPrototype>>? TargetSpecies;
}
