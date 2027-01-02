using Content.Shared.Actions;

namespace Content.Shared.ADT.Actions.Events;

/// <summary>
/// Raised when an emote quick-bind action is performed. Triggers the bound emote on the performer.
/// </summary>
public sealed partial class PlayEmoteActionEvent : InstantActionEvent
{
    [DataField] public string Key = string.Empty;
    [DataField] public bool Hidden;
}
