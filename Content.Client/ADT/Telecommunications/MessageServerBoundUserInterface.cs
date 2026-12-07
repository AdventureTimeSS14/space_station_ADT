using System.Linq;
using System.Numerics;
using Content.Client.ADT.CartridgeLoader.Cartridges;
using Content.Shared.ADT.Telecommunications;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;

namespace Content.Client.ADT.Telecommunications;

[UsedImplicitly]
public sealed class MessageServerBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private MessageServerWindow? _window;

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<MessageServerWindow>();
        if (State is MessageServerUiState logs) _window.UpdateState(logs);
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is MessageServerUiState logs) _window?.UpdateState(logs);
    }
}

public sealed class MessageServerWindow : DefaultWindow
{
    private readonly Label _status = new();
    private readonly LineEdit _filter = new() { HorizontalExpand = true };
    private readonly Label _participants = new() { ClipText = true, HorizontalExpand = true };
    private readonly BoxContainer _conversations = new() { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 4 };
    private readonly BoxContainer _entries = new() { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 4 };
    private readonly ScrollContainer _messageScroll = new() { HorizontalExpand = true, VerticalExpand = true, HScrollEnabled = false };
    private MessageServerUiState? _state;
    private Conversation[] _threads = [];
    private (uint First, uint Second)? _selected;

    internal sealed record Conversation((uint First, uint Second) Key, PdaMessageLogEntry[] Entries)
    {
        public string Title
        {
            get
            {
                var latest = Entries[^1];
                var first = latest.Sender == Key.First ? latest.SenderName : latest.RecipientName;
                var second = latest.Sender == Key.Second ? latest.SenderName : latest.RecipientName;
                return $"{Participant(first, Key.First)} ↔ {Participant(second, Key.Second)}";
            }
        }
    }

    public MessageServerWindow()
    {
        Title = Loc.GetString("adt-message-server-title");
        MinSize = new Vector2(820, 450);
        var column = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 6 };
        Contents.AddChild(column);
        column.AddChild(_status);
        _filter.PlaceHolder = Loc.GetString("adt-message-server-filter");
        column.AddChild(_filter);
        _filter.OnTextChanged += _ => RefreshList();

        var body = new BoxContainer { HorizontalExpand = true, VerticalExpand = true, SeparationOverride = 12 };
        var list = new ScrollContainer { MinWidth = 250, MaxWidth = 320, VerticalExpand = true, HorizontalExpand = true, HScrollEnabled = false };
        list.AddChild(_conversations);
        body.AddChild(list);

        var detail = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 6,
            HorizontalExpand = true, VerticalExpand = true, SizeFlagsStretchRatio = 2 };
        detail.AddChild(_participants);
        _messageScroll.AddChild(_entries);
        detail.AddChild(_messageScroll);
        body.AddChild(detail);
        column.AddChild(body);
    }

    public void UpdateState(MessageServerUiState state)
    {
        if (_state is { } previous && previous.Online == state.Online && previous.Revision == state.Revision) return;
        _state = state;
        _status.Text = Loc.GetString(state.Online ? "adt-message-server-online" : "adt-message-server-offline");
        _threads = state.Online ? GroupConversations(state.Messages) : [];
        if (state.Online && !_threads.Any(thread => thread.Key == _selected))
            _selected = null;
        RefreshList();
        RefreshConversation();
    }

    private static string Time(PdaMessageLogEntry entry) => entry.Time.ToString(@"hh\:mm\:ss");

    private static string Participant(string name, uint number) => $"{name} (#{number:D4})";

    private static string Direction(PdaMessageLogEntry entry) =>
        $"[{Time(entry)}] {Participant(entry.SenderName, entry.Sender)} → {Participant(entry.RecipientName, entry.Recipient)}";

    internal static Conversation[] GroupConversations(IEnumerable<PdaMessageLogEntry> messages) =>
        messages.GroupBy(entry => (First: Math.Min(entry.Sender, entry.Recipient), Second: Math.Max(entry.Sender, entry.Recipient)))
            .Select(group => new Conversation(group.Key, group.OrderBy(entry => entry.Time).ToArray()))
            .OrderByDescending(thread => thread.Entries[^1].Time).ToArray();

    internal static bool MatchesFilter(Conversation thread, string filter) =>
        string.IsNullOrWhiteSpace(filter) || thread.Entries.Any(entry =>
            Direction(entry).Contains(filter.Trim(), StringComparison.OrdinalIgnoreCase) ||
            entry.Content.Contains(filter.Trim(), StringComparison.OrdinalIgnoreCase));

    private void RefreshList()
    {
        _conversations.RemoveAllChildren();
        if (_state is not { Online: true })
            return;

        foreach (var thread in _threads)
        {
            if (!MatchesFilter(thread, _filter.Text))
                continue;
            var button = new Button { Text = thread.Title, ToolTip = thread.Title, ClipText = true,
                HorizontalExpand = true, ToggleMode = true, Pressed = _selected == thread.Key };
            button.OnPressed += _ => OpenConversation(thread.Key);
            _conversations.AddChild(button);
        }
        if (_conversations.ChildCount == 0)
            _conversations.AddChild(new Label { Text = Loc.GetString(_threads.Length == 0
                ? "adt-message-server-empty"
                : "adt-message-server-no-matches") });
    }

    internal bool OpenConversation((uint First, uint Second) key)
    {
        if (!_threads.Any(thread => thread.Key == key))
            return false;
        _selected = key;
        RefreshList();
        RefreshConversation();
        _messageScroll.SetScrollValue(Vector2.Zero);
        return true;
    }

    private void RefreshConversation()
    {
        _entries.RemoveAllChildren();
        _participants.Text = "";
        if (_state is not { Online: true })
            return;

        var thread = _threads.FirstOrDefault(thread => _selected == thread.Key);
        if (thread == null)
        {
            _participants.Text = Loc.GetString("adt-message-server-select-conversation");
            return;
        }

        _participants.Text = thread.Title;
        foreach (var entry in thread.Entries)
        {
            var right = entry.Sender == thread.Key.Second;
            _entries.AddChild(new Label { Text = Direction(entry), ClipText = true, ToolTip = Direction(entry),
                HorizontalAlignment = right ? HAlignment.Right : HAlignment.Left });
            var bubble = new NanoChatMessageBubble();
            bubble.SetLogMessage(entry.Content, right);
            _entries.AddChild(bubble);
        }
    }
}
