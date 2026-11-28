using Content.Client.UserInterface.Systems.Chat.Widgets;
using Content.Shared.Chat;
using Robust.Client.UserInterface.Controllers;
using Robust.Shared.Timing;

namespace Content.Client.ADT.UI.Chat;

public sealed class ChatSearchController : UIController
{
    private const int MaxDisplayMessages = 1000;

    public void SetSearch(ChatBox chatBox, string query)
    {
        chatBox.SetSearchFilter(query);
    }

    public void ClearSearch(ChatBox chatBox)
    {
        chatBox.SetSearchFilter(string.Empty);
    }

    public bool SkipMessage(string query, ChatMessage msg)
    {
        return !MatchesQuery(msg, query);
    }

    public bool MatchesQuery(ChatMessage msg, string query)
    {
        if (query.Length == 0)
            return true;

        return msg.Message.Contains(query, StringComparison.CurrentCultureIgnoreCase)
            || msg.WrappedMessage.Contains(query, StringComparison.CurrentCultureIgnoreCase);
    }

    public IEnumerable<ChatMessage> GetDisplayHistory(ChatBox chatBox, List<(GameTick Tick, ChatMessage Msg)> history, string query)
    {
        var display = new List<ChatMessage>(MaxDisplayMessages);
        for (var i = history.Count - 1; i >= 0; i--)
        {
            var msg = history[i].Msg;
            if (!chatBox.ChatInput.FilterButton.Popup.IsActive(msg.Channel) || !MatchesQuery(msg, query))
                continue;

            display.Add(msg);
            if (display.Count >= MaxDisplayMessages)
                break;
        }

        for (var i = display.Count - 1; i >= 0; i--)
            yield return display[i];
    }
}
