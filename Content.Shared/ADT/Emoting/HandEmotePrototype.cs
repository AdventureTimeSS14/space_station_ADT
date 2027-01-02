using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Whitelist;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom.Prototype.Array;

namespace Content.Shared.ADT.Emoting;

[Prototype]
public sealed partial class HandEmotePrototype : IPrototype, IInheritingPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [ParentDataField(typeof(AbstractPrototypeIdArraySerializer<HandEmotePrototype>))]
    public string[]? Parents { get; private set; }

    [AbstractDataField, NeverPushInheritance]
    public bool Abstract { get; private set; }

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

    [DataField, NeverPushInheritance]
    public Dictionary<ProtoId<SpeciesPrototype>, ProtoId<HandEmotePrototype>> Variants = new();

    [DataField]
    public EntityWhitelist? TargetWhitelist;
}
