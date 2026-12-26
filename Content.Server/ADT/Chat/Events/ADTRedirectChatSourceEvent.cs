namespace Content.Server.ADT.Chat;

[ByRefEvent]
public record struct ADTRedirectChatSourceEvent(EntityUid? Source = null);
