using System.Linq;
using System.Numerics;
using Content.Client.ADT.Silicons.StationAiOverhaul.UI;
using Content.Client.Stylesheets;
using Content.Client.UserInterface.Controls;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Silicons.StationAi;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Utility;

namespace Content.Client.ADT.Silicons.StationAiOverhaul;

public sealed class StationAiExtensionBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private StationAiExtensionWindow? _window;

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<StationAiExtensionWindow>();
        _window.OnCommand += SendMessage;
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is StationAiExtensionState data)
            _window?.ShowState(data);
    }
}

public sealed class StationAiExtensionWindow : FancyWindow
{
    private readonly TabContainer _pages = new() { VerticalExpand = true, HorizontalExpand = true };
    private readonly Label _reserve = new();
    private readonly ProgressBar _reserveBar = new() { MinValue = 0, MaxValue = AiProjects.ReserveCapacity, SetHeight = 5 };
    private readonly Label _botCount = new();
    private readonly Label _empty = new() { Text = Loc.GetString("adt-ai-systems-empty"), Visible = false };
    private readonly Label _noBots = new() { Text = Loc.GetString("adt-ai-bot-none"), Visible = false };
    private readonly RichTextLabel _noJobs = Hint("adt-ai-bank-no-jobs");
    private readonly OptionButton _jobs = new() { HorizontalExpand = true };
    private readonly BoxContainer _bots = new() { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 4 };
    private readonly ScrollContainer _botScroll = new() { HScrollEnabled = false, MinHeight = 100, MaxHeight = 230 };
    private NetEntity? _selectedBot;
    private readonly Button _spend = new() { Text = Loc.GetString("adt-ai-bank-spend") };
    private readonly Button _dispatch = new() { Text = Loc.GetString("adt-ai-bot-send") };
    private readonly Button _speak = new() { Text = Loc.GetString("adt-ai-camera-speak"), Disabled = true };
    private readonly Button _wake = new() { Text = Loc.GetString("adt-ai-wake"), Visible = false };
    private readonly LineEdit _input = new()
    {
        HorizontalExpand = true,
        IsValid = StationAiProgramInputMessage.IsValidInput,
        PlaceHolder = Loc.GetString("adt-ai-camera-speech-hint"),
    };
    private readonly RichTextLabel _laws = new() { HorizontalExpand = true };
    private AiProjectId[]? _shownJobs;
    private Dictionary<NetEntity, string>? _shownBots;
    private string[]? _lawLines;
    private int? _uiRevision;

    public event Action<StationAiExtensionMessage>? OnCommand;

    public StationAiExtensionWindow()
    {
        ((Control) this).Stylesheet = AiProjectsStyle.Create(UserInterfaceManager);
        HeaderClass = StyleClass.PanelDark;
        HelpGuidebookIds = new() { "ADTStationAi" };
        Title = Loc.GetString("adt-ai-systems-title");
        MinSize = new Vector2(560, 360);
        SetSize = new Vector2(680, 500);
        var contents = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 8,
            Children = { _empty, _pages, _wake },
        };
        ContentsContainer.AddChild(contents);

        var bank = AddPage(AiProjectId.ComputeBank, static state => state.CanBank,
            "adt-ai-tab-bank", "adt-ai-project-computebank", "adt-ai-bank-help");
        _reserve.AddStyleClass(StyleClass.LabelHeading);
        bank.AddChild(_reserve);
        bank.AddChild(_reserveBar);
        bank.AddChild(_noJobs);
        bank.AddChild(new Label { Text = Loc.GetString("adt-ai-bank-job") });
        bank.AddChild(_jobs);
        bank.AddChild(_spend);

        var speech = AddPage(AiProjectId.CameraSpeech, static state => state.CanSpeak,
            "adt-ai-tab-speech", "adt-ai-camera-speech-title", "adt-ai-camera-speech-help");
        speech.AddChild(new Label { Text = Loc.GetString("adt-ai-camera-message") });
        speech.AddChild(_input);
        speech.AddChild(_speak);

        var bots = AddPage(AiProjectId.DispatchBot, static state => state.SelectingBot,
            "adt-ai-tab-bots", "adt-ai-bot-select", "adt-ai-bot-help");
        _botCount.AddStyleClass(StyleClass.LabelKeyText);
        bots.AddChild(_botCount);
        bots.AddChild(_noBots);
        _botScroll.AddChild(_bots);
        bots.AddChild(_botScroll);
        bots.AddChild(_dispatch);

        var laws = AddPage(AiProjectId.LawHistory, static state => state.CanReadLaws,
            "adt-ai-tab-laws", "adt-ai-project-lawhistory", "adt-ai-laws-help");
        laws.AddChild(new ScrollContainer
        {
            HScrollEnabled = false, ReserveScrollbarSpace = true, MinHeight = 180, VerticalExpand = true, Children = { _laws },
        });
        foreach (var button in new[] { _spend, _dispatch, _speak, _wake })
        {
            button.AddStyleClass("Primary");
            button.MinHeight = 34;
        }
        _input.OnTextChanged += _ => _speak.Disabled = string.IsNullOrWhiteSpace(_input.Text);
        _input.OnTextEntered += _ => Speak();
        _speak.OnPressed += _ => Speak();
        _jobs.OnItemSelected += args => _jobs.SelectId(args.Id);
        _spend.OnPressed += _ =>
        {
            if (_jobs.ItemCount > 0)
                OnCommand?.Invoke(new StationAiExtensionMessage(StationAiExtensionCommand.Spend, (AiProjectId) _jobs.SelectedId));
        };
        _dispatch.OnPressed += _ =>
        {
            if (_selectedBot is { } bot)
                OnCommand?.Invoke(new StationAiExtensionMessage(StationAiExtensionCommand.Dispatch, target: bot));
        };
        _wake.OnPressed += _ => OnCommand?.Invoke(new StationAiExtensionMessage(StationAiExtensionCommand.Wake));
    }

    internal sealed class ProjectPage(AiProjectId project, Func<StationAiExtensionState, bool> available) : PanelContainer
    {
        public AiProjectId Project { get; } = project;
        public bool IsAvailable(StationAiExtensionState state) => available(state);
    }

    private BoxContainer AddPage(AiProjectId project, Func<StationAiExtensionState, bool> available,
        LocId tab, LocId title, LocId help)
    {
        var body = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 10,
            Margin = new Thickness(16, 14, 16, 16),
        };
        var heading = new Label { Text = Loc.GetString(title) };
        heading.AddStyleClass(StyleClass.LabelHeading);
        var divider = new PanelContainer();
        divider.AddStyleClass(StyleClass.LowDivider);
        body.AddChild(heading);
        body.AddChild(Hint(help));
        body.AddChild(divider);
        var panel = new ProjectPage(project, available) { Children = { body } };
        panel.AddStyleClass(StyleClass.PanelDark);
        TabContainer.SetTabTitle(panel, Loc.GetString(tab));
        _pages.AddChild(panel);
        return body;
    }

    private static RichTextLabel Hint(string key)
    {
        var label = new RichTextLabel { HorizontalExpand = true };
        label.AddStyleClass(StyleClass.LabelSubText);
        label.SetMessage(Loc.GetString(key));
        return label;
    }

    private void Speak()
    {
        if (_speak.Disabled || !_input.VisibleInTree || string.IsNullOrWhiteSpace(_input.Text))
            return;
        OnCommand?.Invoke(new StationAiExtensionMessage(StationAiExtensionCommand.Speak, text: _input.Text.Trim()));
        _input.Clear();
        _speak.Disabled = true;
    }

    private void UpdateTabs(StationAiExtensionState state)
    {
        int? first = null;
        int? requested = null;
        for (var i = 0; i < _pages.ChildCount; i++)
        {
            var page = (ProjectPage) _pages.GetChild(i);
            var visible = page.IsAvailable(state);
            if (TabContainer.GetTabVisible(page) != visible)
                TabContainer.SetTabVisible(page, visible);
            if (!visible)
                continue;

            first ??= i;
            if (page.Project == state.RequestedPage)
                requested = i;
        }

        _pages.Visible = first != null;
        if (_uiRevision != state.UiRevision && requested is { } selected)
            _pages.CurrentTab = selected;
        else if (first is { } fallback && !_pages.GetTabVisible(_pages.CurrentTab))
            _pages.CurrentTab = fallback;
    }

    public void ShowState(StationAiExtensionState state)
    {
        UpdateTabs(state);
        UpdateBank(state);
        UpdateBots(state.Bots);
        _uiRevision = state.UiRevision;
        _wake.Visible = state.Dormant;
        _empty.Visible = !_pages.Visible && !state.Dormant;
        if (_lawLines == null || !_lawLines.SequenceEqual(state.Laws))
        {
            _lawLines = state.Laws.ToArray();
            _laws.SetMessage(state.Laws.Count == 0 ? Loc.GetString("adt-ai-laws-empty") : string.Join("\n\n", state.Laws));
        }
    }

    private void UpdateBank(StationAiExtensionState state)
    {
        var amount = MathF.Floor(state.Reserve);
        if (_uiRevision == null || MathF.Floor(_reserveBar.Value) != amount)
            _reserve.Text = Loc.GetString("adt-ai-bank-reserve", ("amount", amount), ("capacity", AiProjects.ReserveCapacity));

        _reserveBar.Value = state.Reserve;
        _spend.Disabled = state.Reserve <= 0 || state.Jobs.Length == 0;
        if (_shownJobs != null && _shownJobs.SequenceEqual(state.Jobs))
            return;

        _shownJobs = state.Jobs;
        _noJobs.Visible = state.Jobs.Length == 0;
        _jobs.Visible = state.Jobs.Length > 0;
        var selected = _jobs.SelectedId;
        _jobs.Clear();
        if (state.Jobs.Length == 0)
            return;

        var catalog = IoCManager.Resolve<IEntityManager>().System<SharedStationAiSystem>().ProjectCatalog;
        foreach (var id in state.Jobs)
            _jobs.AddItem(Loc.GetString(catalog[id].Name), (int) id);
        _jobs.TrySelectId(selected);
    }

    private void UpdateBots(Dictionary<NetEntity, string> bots)
    {
        if (_shownBots != null && _shownBots.DictionaryEquals(bots))
            return;

        _shownBots = new(bots);
        _botCount.Text = Loc.GetString("adt-ai-bot-count", ("count", bots.Count));
        _noBots.Visible = bots.Count == 0;
        _botScroll.Visible = bots.Count > 0;
        _dispatch.Disabled = bots.Count == 0;
        _bots.RemoveAllChildren();
        if (bots.Count == 0)
        {
            _selectedBot = null;
            return;
        }

        if (_selectedBot is not { } selected || !bots.ContainsKey(selected))
            _selectedBot = bots.Keys.First();
        var group = new ButtonGroup(isNoneSetAllowed: false);
        foreach (var (id, name) in bots)
        {
            var button = new Button
            {
                Text = name, ToolTip = name, Group = group, ClipText = true, MinHeight = _dispatch.MinHeight,
            };
            if (id == _selectedBot)
                button.Pressed = true;
            button.AddStyleClass("Link");
            button.OnPressed += _ => _selectedBot = id;
            _bots.AddChild(button);
        }
    }
}
