using Content.Shared.ADT.Interactions;

namespace Content.Client.ADT.Interactions;

[DataDefinition]
public sealed partial class SocialPanelSettings
{
    [DataField] public HashSet<string> Favorites = new();
    [DataField] public HashSet<string> Hidden = new();
    [DataField] public bool ShowInteractions = true;
    [DataField] public bool ShowCustom = true;
    [DataField] public bool Compact;
    [DataField] public bool DynamicSize = true;
    [DataField] public bool AllowCustom = true;
    [DataField] public bool AllowRanged;
    [DataField] public Dictionary<int, List<CustomInteraction>> Slots = new();
    [DataField] public Dictionary<int, Dictionary<string, SocialActionOverride>> Overrides = new();
    [DataField] public Dictionary<int, string> HugReactions = new();
    [DataField] public Dictionary<int, string> PetReactions = new();
    [DataField] public Dictionary<int, string> PetTailReactions = new();
    [DataField] public Dictionary<int, string> PetWingsReactions = new();

    public IEnumerable<(SocialReaction Kind, Dictionary<int, string> Slots)> ReactionSlots()
    {
        yield return (SocialReaction.Hug, HugReactions);
        yield return (SocialReaction.Pet, PetReactions);
        yield return (SocialReaction.PetTail, PetTailReactions);
        yield return (SocialReaction.PetWings, PetWingsReactions);
    }
}
