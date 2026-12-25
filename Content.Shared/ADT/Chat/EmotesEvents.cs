using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Chat;

/// <summary>
/// Toggles a quick action when the player right-clicks an emote in their social panel.
/// </summary>
[Serializable, NetSerializable]
public sealed class RequestBindEmoteMessage(string key, bool hidden = false, bool visibilityOnly = false) : EntityEventArgs
{
    public readonly string Key = key;
    public readonly bool Hidden = hidden;
    public readonly bool VisibilityOnly = visibilityOnly;
}

[Serializable, NetSerializable]
public sealed class UnbindEmoteMessage(NetEntity action) : EntityEventArgs
{
    public readonly NetEntity Action = action;
}

[ByRefEvent]
public record struct GetEmoteTemplateEvent(string EmoteId)
{
    public string? Template;
}

[ByRefEvent]
public record struct ManualEmoteAttemptEvent
{
    public bool Cancelled;
}
