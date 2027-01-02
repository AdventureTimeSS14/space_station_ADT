using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Interactions;

[Serializable, NetSerializable, DataDefinition]
public sealed partial class SocialActionOverride
{
    [DataField] public string Message = string.Empty;
    [DataField] public List<string> Sounds = new();

    [NonSerialized] private string[]? _variants;
    public string[] Variants() => _variants ??= CustomInteraction.SplitVariants(Message);

    public static bool ValidVariants(string[] variants, bool requiresTarget)
    {
        foreach (var variant in variants)
        {
            if (!CustomInteraction.HasUser(variant) || CustomInteraction.HasTarget(variant) != requiresTarget)
                return false;
        }

        return variants.Length > 0;
    }

    public bool Sanitize(bool requiresTarget, SocialSoundSystem catalogue)
    {
        if (Message == null || Message.Length > CustomInteraction.MaxMessageLength)
            return false;

        Message = CustomInteraction.Clean(Message, CustomInteraction.MaxMessageLength);
        _variants = null;
        Sounds = CustomInteraction.CleanSounds(Sounds, catalogue);
        return Message.Length == 0 ? Sounds.Count > 0 : ValidVariants(Variants(), requiresTarget);
    }
}
