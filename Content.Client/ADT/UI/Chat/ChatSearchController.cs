using Content.Client.UserInterface.Systems.Chat.Widgets;
using Content.Shared.Chat;
using Robust.Client.UserInterface.Controllers;
using Robust.Shared.Timing;

namespace Content.Client.ADT.UI.Chat;

public sealed class ChatSearchController : UIController
{
    private const int MaxDisplayMessages = 1000;

    private string _appliedQuery = string.Empty;

    public void SetSearch(ChatBox chatBox, string query)
    {
        query = query.Trim();
        if (_appliedQuery == query)
            return;

        _appliedQuery = query;
        chatBox.Repopulate();
    }

    public void ClearSearch(ChatBox chatBox)
    {
        SetSearch(chatBox, string.Empty);
    }

    public bool SkipMessage(ChatMessage msg)
    {
        return !MatchesQuery(msg);
    }

    public bool MatchesQuery(ChatMessage msg)
    {
        if (_appliedQuery.Length == 0)
            return true;

        return msg.Message.Contains(_appliedQuery, StringComparison.CurrentCultureIgnoreCase)
            || msg.WrappedMessage.Contains(_appliedQuery, StringComparison.CurrentCultureIgnoreCase);
    }

    public IEnumerable<ChatMessage> GetDisplayHistory(ChatBox chatBox, List<(GameTick Tick, ChatMessage Msg)> history)
    {
        var display = new List<ChatMessage>(MaxDisplayMessages);
        for (var i = history.Count - 1; i >= 0; i--)
        {
            var msg = history[i].Msg;
            if (!chatBox.ChatInput.FilterButton.Popup.IsActive(msg.Channel) || !MatchesQuery(msg))
                continue;

            display.Add(msg);
            if (display.Count >= MaxDisplayMessages)
                break;
        }

        for (var i = display.Count - 1; i >= 0; i--)
            yield return display[i];
    }
}
