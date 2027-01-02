using System.IO;
using Content.Shared.ADT.Emoting;
using Content.Shared.Chat.Prototypes;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Interactions;

[Flags, Serializable, NetSerializable]
public enum SocialRequirement : byte
{
    None = 0,
    Hands = 1,
    Mouth = 2,
    Tail = 4,
    Telekinesis = 8,
    Wings = 16,
}

[Serializable, NetSerializable]
public enum SocialScope : byte
{
    Others,
    Self,
    Both,
}

[Serializable, NetSerializable]
public enum SocialReaction : byte
{
    None,
    Hug,
    Pet,
    PetTail,
    PetWings,
}

[DataDefinition]
public sealed partial class SocialCarry
{
    [DataField] public int Hands = 1;
    [DataField] public bool FaceToFace;
}

[Prototype("adtSocialInteraction")]
public sealed partial class SocialInteractionPrototype : IPrototype
{
    [IdDataField] public string ID { get; private set; } = default!;
    [DataField(required: true)] public LocId Name;
    [DataField(required: true)] public List<LocId> Messages = new();
    [DataField] public string Icon = "hand";
    [DataField] public SoundSpecifier? Sound;
    [DataField] public ProtoId<SocialSoundPrototype>? SoundId;
    [DataField] public SocialRequirement User;
    [DataField] public SocialRequirement Target;
    [DataField] public SocialScope Scope;
    [DataField] public int? Range;
    [DataField] public SocialCarry? Carry;
    [DataField] public ProtoId<HandEmotePrototype>? HandEmote;
    [DataField] public SocialReaction Reaction;

    public bool RequiresConsent(IPrototypeManager prototypes) =>
        HandEmote is { } gesture && prototypes.Index(gesture).RequiresConsent;

    public bool RequiresTarget => Scope == SocialScope.Others || Carry != null || HandEmote != null;
}

[Prototype("adtSocialPanel")]
public sealed partial class SocialPanelPrototype : IPrototype, ISerializationHooks
{
    public static readonly ProtoId<SocialPanelPrototype> Default = "Default";

    [IdDataField] public string ID { get; private set; } = default!;
    [DataField] public HashSet<EntProtoId> ExcludedNpcs = new();
    [DataField(required: true)] public float MessageRange;
    [DataField(required: true)] public TimeSpan CheckInterval;
    [DataField(required: true)] public TimeSpan ActionCooldown;
    [DataField(required: true)] public TimeSpan ReactionCooldown;
    [DataField(required: true)] public List<LocId> HiddenPrefixes = new();
    [DataField] public HashSet<ProtoId<EmoteSoundsPrototype>> PreferredVoices = new();
    [DataField] public List<SocialSoundCategory> SoundCategories = new();

    void ISerializationHooks.AfterDeserialization()
    {
        if (CheckInterval <= TimeSpan.Zero || ActionCooldown <= TimeSpan.Zero || ReactionCooldown < TimeSpan.Zero ||
            MessageRange <= 0)
            throw new InvalidDataException($"Invalid ranges or cooldowns on social panel {ID}.");
    }
}

[DataDefinition]
public sealed partial class SocialSoundCategory
{
    [DataField(required: true)] public LocId Name;
    [DataField] public HashSet<ProtoId<EmoteSoundsPrototype>> Voices = new();
    [DataField] public HashSet<ProtoId<EmotePrototype>> Emotes = new();
}

[Prototype("adtSocialSound")]
public sealed partial class SocialSoundPrototype : IPrototype
{
    [IdDataField] public string ID { get; private set; } = default!;
    [DataField(required: true)] public LocId Name;
    [DataField(required: true)] public SoundSpecifier Sound = default!;
}
