using Content.Shared.Popups;

namespace Content.Client.ADT.Popups;

[ByRefEvent]
public record struct PopupMessageEvent(string Message, PopupType Type, EntityUid? Entity, bool Cursor)
{
    public bool Handled;
}
