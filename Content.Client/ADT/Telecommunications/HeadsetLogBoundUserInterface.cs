using System.Linq;
using System.Numerics;
using Content.Shared.ADT.Telecommunications;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Utility;

namespace Content.Client.ADT.Telecommunications;

[UsedImplicitly]
public sealed class HeadsetLogBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private HeadsetLogWindow? _window;

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<HeadsetLogWindow>();
        _window.OnSelect += server => SendMessage(new HeadsetLogSelectMessage(server));
        if (State is HeadsetLogUiState state)
            _window.UpdateState(state);
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is HeadsetLogUiState logs)
            _window?.UpdateState(logs);
    }
}

public sealed class HeadsetLogWindow : DefaultWindow
{
    public event Action<NetEntity>? OnSelect;

    private readonly Label _status = new() { HorizontalExpand = true };
    private readonly OptionButton _servers = new() { MinWidth = 180, HorizontalAlignment = HAlignment.Right };
    private readonly LineEdit _filter = new() { HorizontalExpand = true };
    private readonly BoxContainer _entries = new() { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 4 };
    private HeadsetLogServerEntry[] _choices = [];
    private HeadsetLogUiState? _state;

    public HeadsetLogWindow()
    {
        Title = Loc.GetString("adt-headset-log-title");
        MinSize = new Vector2(640, 380);
        var root = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 6 };
        var header = new BoxContainer { HorizontalExpand = true, SeparationOverride = 10 };
        header.AddChild(_status);
        header.AddChild(_servers);
        root.AddChild(header);
        _filter.PlaceHolder = Loc.GetString("adt-headset-log-filter");
        _filter.OnTextChanged += _ => RefreshEntries();
        root.AddChild(_filter);
        var scroll = new ScrollContainer { HorizontalExpand = true, VerticalExpand = true, HScrollEnabled = false };
        scroll.AddChild(_entries);
        root.AddChild(scroll);
        Contents.AddChild(root);
        _servers.OnItemSelected += args =>
            OnSelect?.Invoke(args.Id == 0 ? NetEntity.Invalid : _choices[args.Id - 1].Address);
        _servers.AddItem(Loc.GetString("adt-headset-log-select"), 0);
    }

    public void UpdateState(HeadsetLogUiState state)
    {
        _state = state;
        if (!_choices.SequenceEqual(state.Servers))
        {
            _choices = state.Servers;
            _servers.Clear();
            _servers.AddItem(Loc.GetString("adt-headset-log-select"), 0);
            for (var i = 0; i < _choices.Length; i++)
                _servers.AddItem($"{_choices[i].Name} ({_choices[i].Address})", i + 1);
        }

        _servers.SelectId(Array.FindIndex(_choices, s => s.Address == state.Selected) + 1);
        _status.Text = Loc.GetString(state.Connected ? "adt-headset-log-connected" :
            state.Selected != NetEntity.Invalid ? "adt-headset-log-offline" :
            _choices.Length == 0 ? "adt-headset-log-none" : "adt-headset-log-unselected");
        RefreshEntries();
    }

    internal static string EntryText(HeadsetLogEntry entry) =>
        $"[{entry.Time:hh\\:mm\\:ss}] [{entry.Channel}] {entry.Speaker}: {entry.Text}";

    internal static bool MatchesFilter(HeadsetLogEntry entry, string filter) =>
        EntryText(entry).Contains(filter.Trim(), StringComparison.OrdinalIgnoreCase);

    internal static FormattedMessage FormatEntry(HeadsetLogEntry entry)
    {
        var message = new FormattedMessage();
        message.PushColor(entry.ChannelColor);
        message.AddText(EntryText(entry));
        message.Pop();
        return message;
    }

    private void RefreshEntries()
    {
        _entries.RemoveAllChildren();
        if (_state is not { Connected: true } state)
            return;

        foreach (var entry in state.Entries)
        {
            if (!MatchesFilter(entry, _filter.Text))
                continue;
            var label = new RichTextLabel { HorizontalExpand = true };
            label.SetMessage(FormatEntry(entry));
            _entries.AddChild(label);
        }
        if (_entries.ChildCount == 0)
            _entries.AddChild(new Label { Text = Loc.GetString(state.Entries.Length == 0
                ? "adt-headset-log-empty"
                : "adt-headset-log-no-matches") });
    }
}
