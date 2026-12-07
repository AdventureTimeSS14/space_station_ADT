using System.Linq;
using System.Numerics;
using Content.Shared.ADT.Telecommunications;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;

namespace Content.Client.ADT.Telecommunications;

/// <summary>Native SS14 core/relay interface; editable text survives periodic server refreshes.</summary>
public sealed class TelecomWindow : DefaultWindow
{
    public event Action<TelecomActionMessage>? OnAction;
    private TelecomUiState? _state;
    private bool _updating;
    private readonly Label _status = new();
    private readonly Label _feedback = new();
    private readonly Label _coverage = new();
    private readonly Label _languageMode = new();
    private readonly Label _linked = new();
    private readonly Label _address = new();
    private readonly CheckBox _power = new();
    private readonly CheckBox _showIcons = new();
    private readonly CheckBox _nameColor = new();
    private readonly CheckBox _bold = new();
    private readonly CheckBox _hidden = new();
    private readonly LineEdit _network = new() { HorizontalExpand = true };
    private readonly LineEdit _password = new() { HorizontalExpand = true };
    private readonly LineEdit _relayPassword = new() { HorizontalExpand = true };
    private readonly LineEdit _filter = new() { HorizontalExpand = true };
    private readonly LineEdit _import = new() { HorizontalExpand = true };
    private readonly LineEdit _export = new() { HorizontalExpand = true, Editable = false };
    private readonly OptionButton _iconPosition = new() { HorizontalExpand = true };
    private readonly OptionButton _language = new() { HorizontalExpand = true };
    private readonly BoxContainer _devices = Column();
    private readonly BoxContainer _filters = Column();
    private readonly BoxContainer _coreSettings = Column();
    private readonly BoxContainer _coreLinks = Column();
    private readonly BoxContainer _relayLinks = Column();
    private readonly Button _unlink = new();
    private readonly TabContainer _tabs = new() { HorizontalExpand = true, VerticalExpand = true };
    private readonly ScrollContainer _filterTab;
    private List<TelecomLanguageEntry> _languages = new();

    public TelecomWindow()
    {
        MinSize = new Vector2(650, 420);
        SetSize = new Vector2(700, 540);
        Title = L("title");
        _network.IsValid = text => text.Length <= 64;
        _password.IsValid = text => text.Length <= 64;
        _relayPassword.IsValid = text => text.Length <= 64;
        _filter.IsValid = text => text.Length <= 128;
        _import.IsValid = text => text.Length <= 8192;
        var root = Column();
        Contents.AddChild(root);
        root.AddChild(_status);
        root.AddChild(_address);
        root.AddChild(_power);
        _power.Text = L("power");
        _power.OnToggled += args => Send(TelecomAction.Power, args.Pressed.ToString());
        root.AddChild(_tabs);
        root.AddChild(_feedback);

        var config = Column();
        AddEdit(config, "network-id", _network, () => Send(TelecomAction.Rename, _network.Text));
        config.AddChild(_coreSettings);
        AddToggle(_coreSettings, _showIcons, "show-job-icons", TelecomAction.ShowJobIcons);
        AddToggle(_coreSettings, _nameColor, "name-color", TelecomAction.NameColor);
        AddToggle(_coreSettings, _bold, "command-bold", TelecomAction.CommandBold);
        _coreSettings.AddChild(new Label { Text = L("job-icon-position") });
        _iconPosition.AddItem(L("job-icon-first"), 0);
        _iconPosition.AddItem(L("job-icon-last"), 1);
        _iconPosition.OnItemSelected += args => Send(TelecomAction.JobIconAtEnd, (args.Id == 1).ToString());
        _coreSettings.AddChild(_iconPosition);
        _coreSettings.AddChild(new Label { Text = L("language") });
        _coreSettings.AddChild(_languageMode);
        _language.OnItemSelected += args => Send(TelecomAction.Language, args.Id == 0 ? "" : _languages[args.Id - 1].Id);
        _coreSettings.AddChild(_language);
        _coreSettings.AddChild(new Label { Text = L("export") });
        var exportRow = Row();
        exportRow.AddChild(_export);
        exportRow.AddChild(Button("export", () => _export.Text = _state?.ExportedSettings ?? ""));
        _coreSettings.AddChild(exportRow);
        AddEdit(_coreSettings, "import", _import, () => Send(TelecomAction.Import, _import.Text));
        AddTab(config, "configuration");

        var links = Column();
        links.AddChild(_coverage);
        links.AddChild(_coreLinks);
        AddEdit(_coreLinks, "link-password", _password, () => Send(TelecomAction.Password, _password.Text));
        links.AddChild(_relayLinks);
        _relayLinks.AddChild(_linked);
        _hidden.Text = L("hidden");
        _hidden.OnToggled += args => Send(TelecomAction.HideLink, args.Pressed.ToString());
        _relayLinks.AddChild(_hidden);
        _unlink.Text = L("unlink");
        _unlink.OnPressed += _ => Send(TelecomAction.Unlink);
        _relayLinks.AddChild(_unlink);
        _relayLinks.AddChild(new Label { Text = L("enter-password") });
        _relayLinks.AddChild(_relayPassword);
        links.AddChild(_devices);
        AddTab(links, "links");

        var filtering = Column();
        AddEdit(filtering, "add-filter", _filter, () => Send(TelecomAction.AddFilter, _filter.Text));
        filtering.AddChild(_filters);
        _filterTab = AddTab(filtering, "filtering");
    }

    public void UpdateState(TelecomUiState state)
    {
        _updating = true;
        var previous = _state;
        _state = state;
        _status.Text = L(state.IsCore ? "core" : "relay") + ": " + L(state.Online ? "online-state" : "offline-state");
        _feedback.Text = state.Feedback;
        _address.Text = L("address") + ": " + state.Address;
        _power.Pressed = state.Enabled;
        if (previous?.NetworkId != state.NetworkId) _network.Text = state.NetworkId;
        if (previous?.LinkPassword != state.LinkPassword) _password.Text = state.LinkPassword;
        _coreSettings.Visible = state.IsCore;
        _languageMode.Text = L(state.UnrestrictedLanguages ? "languages-unlocked" : "languages-basic");
        _coreLinks.Visible = state.IsCore;
        _relayLinks.Visible = !state.IsCore;
        TabContainer.SetTabVisible(_filterTab, state.IsCore);
        if (!state.IsCore && _tabs.CurrentTab == 2) _tabs.CurrentTab = 0;
        _showIcons.Pressed = state.Settings.ShowJobIcons;
        _nameColor.Pressed = state.Settings.NameColor;
        _bold.Pressed = state.Settings.CommandBold;
        _hidden.Pressed = state.HiddenLink;
        _iconPosition.SelectId(state.Settings.JobIconAtEnd ? 1 : 0);
        _iconPosition.Disabled = !state.Settings.ShowJobIcons;
        if (!_languages.SequenceEqual(state.Languages))
        {
            _languages = state.Languages;
            _language.Clear();
            _language.AddItem(L("disabled"), 0);
            for (var i = 0; i < _languages.Count; i++) _language.AddItem(_languages[i].Name, i + 1);
        }
        // An empty initial language list still needs the disabled option.
        if (previous == null && _languages.Count == 0) _language.AddItem(L("disabled"), 0);
        _language.SelectId(Math.Max(0, _languages.FindIndex(l => l.Id == state.Settings.Language) + 1));
        _coverage.Text = state.IsCore ? L("maps") + ": " + string.Join(", ", state.Maps) : "";
        var linked = state.LinkedCore != NetEntity.Invalid;
        _linked.Text = linked ? $"{L("connected")}: {state.CoreNetworkId} / {state.LinkedCore}" : L("disconnected");
        _hidden.Disabled = !linked;
        _unlink.Disabled = !linked;
        _relayPassword.Visible = !linked;
        if (previous == null || previous.IsCore != state.IsCore || !previous.Devices.SequenceEqual(state.Devices))
        {
            _devices.RemoveAllChildren();
            foreach (var device in state.Devices)
            {
                var row = Row();
                var card = Column();
                card.HorizontalExpand = true;
                card.AddChild(new Label { HorizontalExpand = true, ClipText = true, Text = device.NetworkId });
                card.AddChild(new Label { Text = $"{device.Address} / {L("map")} {device.Map} / {L(device.Online ? "online-state" : "offline-state")}" });
                row.AddChild(card);
                var target = device.Address;
                row.AddChild(Button(state.IsCore ? "unlink" : "link", () =>
                    Send(state.IsCore ? TelecomAction.Unlink : TelecomAction.Link, _relayPassword.Text, target)));
                _devices.AddChild(row);
            }
        }
        if (previous == null || !previous.BlockedSenders.SequenceEqual(state.BlockedSenders))
        {
            _filters.RemoveAllChildren();
            foreach (var sender in state.BlockedSenders)
            {
                var row = Row();
                row.AddChild(new Label { Text = sender, HorizontalExpand = true, ClipText = true });
                row.AddChild(Button("remove", () => Send(TelecomAction.RemoveFilter, sender)));
                _filters.AddChild(row);
            }
        }
        _updating = false;
    }

    private ScrollContainer AddTab(Control content, string title)
    {
        var scroll = new ScrollContainer { HorizontalExpand = true, VerticalExpand = true, HScrollEnabled = false, MaxHeight = 460 };
        scroll.AddChild(content);
        _tabs.AddChild(scroll);
        TabContainer.SetTabTitle(scroll, L(title));
        return scroll;
    }

    private void AddToggle(BoxContainer parent, CheckBox check, string label, TelecomAction action)
    {
        check.Text = L(label);
        check.OnToggled += args => Send(action, args.Pressed.ToString());
        parent.AddChild(check);
    }

    private void AddEdit(BoxContainer parent, string label, LineEdit edit, Action save)
    {
        parent.AddChild(new Label { Text = L(label) });
        var row = Row();
        row.AddChild(edit);
        row.AddChild(Button("apply", save));
        parent.AddChild(row);
    }

    private static BoxContainer Column() => new() { Orientation = BoxContainer.LayoutOrientation.Vertical, HorizontalExpand = true, SeparationOverride = 6 };
    private static BoxContainer Row() => new() { Orientation = BoxContainer.LayoutOrientation.Horizontal, HorizontalExpand = true, SeparationOverride = 6 };
    private static string L(string key) => Loc.GetString("adt-telecom-" + key);
    private static Button Button(string key, Action pressed)
    {
        var button = new Button { Text = L(key) };
        button.OnPressed += _ => pressed();
        return button;
    }
    private void Send(TelecomAction action, string value = "", NetEntity? target = null)
    {
        if (!_updating) OnAction?.Invoke(new TelecomActionMessage(action, value, target));
    }
}
