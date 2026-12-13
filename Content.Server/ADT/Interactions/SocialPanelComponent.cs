using Content.Shared.ADT.Interactions;

namespace Content.Server.ADT.Interactions;

[RegisterComponent, Access(typeof(SocialInteractionSystem))]
public sealed partial class SocialPanelComponent : Component
{
    public readonly Dictionary<EntityUid, SocialPanelEui> Panels = new();
    public Dictionary<string, CustomInteraction> Actions = new();
    public bool Loaded;
    public bool AllowCustom;
    public bool AllowRanged;
    public readonly Dictionary<SocialReaction, (CustomInteraction Action, bool Hidden)> Reactions = new();
    public TimeSpan NextReaction;
    public TimeSpan NextAction;
    public readonly Dictionary<string, SocialActionOverride> Overrides = new();
    public readonly Dictionary<string, SocialActionOverride> EmoteOverrides = new();
    public readonly Dictionary<string, EntityUid> QuickActions = new();
}

[RegisterComponent, Access(typeof(SocialInteractionSystem))]
public sealed partial class SocialPanelParticipantComponent : Component
{
    public readonly HashSet<SocialPanelEui> Panels = new();
}
