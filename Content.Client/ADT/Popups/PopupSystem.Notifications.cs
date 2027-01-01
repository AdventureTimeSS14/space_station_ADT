using Content.Client.ADT.Popups;
using Content.Shared.Popups;

namespace Content.Client.Popups;

public sealed partial class PopupSystem
{
    private bool TryHandlePopupMessage(string message, PopupType type, EntityUid? entity, bool cursor)
    {
        var notification = new PopupMessageEvent(message, type, entity, cursor);
        RaiseLocalEvent(ref notification);
        return notification.Handled;
    }
}
