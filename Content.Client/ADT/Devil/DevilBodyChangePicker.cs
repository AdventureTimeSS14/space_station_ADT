using System.Globalization;
using System.Linq;
using System.Numerics;
using Content.Shared.ADT.Devil;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;

namespace Content.Client.ADT.Devil;

public sealed class DevilBodyChangePicker : DefaultWindow
{
    private readonly BoxContainer _entries = new() { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 4 };
    private readonly BoxContainer _details = new() { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 6 };
    private readonly OptionButton _category = new();
    private readonly LineEdit _search = new() { HorizontalExpand = true };
    private readonly Action<DevilBodyChange> _selected;
    private static readonly string[] Groups = ["all", "breathing", "movement", "organs", "temperature", "stamina", "metabolism", "blood", "environment", "senses", "resistance"];

    public DevilBodyChangePicker(Action<DevilBodyChange> selected)
    {
        _selected = selected;
        Title = Loc.GetString("adt-devil-body-title");
        MinSize = new Vector2(640, 430);
        _search.PlaceHolder = Loc.GetString("adt-devil-contract-catalog-search");
        for (var i = 0; i < Groups.Length; i++)
            _category.AddItem(Loc.GetString($"adt-devil-body-group-{Groups[i]}"), i);
        _category.SelectId(0);
        _category.OnItemSelected += args =>
        {
            _category.SelectId(args.Id);
            Refresh();
        };
        _search.OnTextChanged += _ => Refresh();

        var toolbar = new BoxContainer { SeparationOverride = 6 };
        toolbar.AddChild(_category);
        toolbar.AddChild(_search);
        var scroll = new ScrollContainer { VerticalExpand = true, HorizontalExpand = true, MinWidth = 210 };
        scroll.AddChild(_entries);
        var details = new ScrollContainer { VerticalExpand = true, HorizontalExpand = true, MinWidth = 300 };
        details.AddChild(_details);
        var split = new BoxContainer { SeparationOverride = 14, VerticalExpand = true };
        split.AddChild(scroll);
        split.AddChild(details);
        var layout = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 8 };
        layout.AddChild(toolbar);
        layout.AddChild(split);
        Contents.AddChild(DevilWindowLayout.Scroll(layout));
        _details.AddChild(new Label { Text = Loc.GetString("adt-devil-body-select") });
        Refresh();
    }

    private void Refresh()
    {
        _entries.DisposeAllChildren();
        var group = Groups[_category.SelectedId];
        var search = _search.Text.Trim();
        foreach (var kind in Enum.GetValues<DevilBodyChangeKind>())
        {
            if (group != "all" && group != DevilBodyChanges.Group(kind))
                continue;

            if (kind == DevilBodyChangeKind.RestoreOrgan)
            {
                foreach (var organ in DevilBodyChanges.Organs)
                    AddEntry(kind, DevilBodyChanges.OrganName(organ.Id), organ.Id);
            }
            else
            {
                AddEntry(kind, DevilBodyChanges.CardName(kind), null);
            }
        }

        if (_entries.ChildCount == 0)
            _entries.AddChild(new Label { Text = Loc.GetString("adt-devil-contract-catalog-empty") });

        void AddEntry(DevilBodyChangeKind kind, string name, string? organ)
        {
            if (!name.Contains(search, StringComparison.CurrentCultureIgnoreCase))
                return;
            var button = new Button { Text = name, HorizontalExpand = true };
            button.OnPressed += _ => Configure(kind, name, organ);
            _entries.AddChild(button);
        }
    }

    private static string DurationLabel(int minutes) => minutes == 0
        ? Loc.GetString("adt-devil-body-permanent")
        : Loc.GetString("adt-devil-body-duration", ("minutes", minutes));

    private void AddScale(Slider slider, string left, string right, Label readout)
    {
        _details.AddChild(readout);
        _details.AddChild(slider);
        var bounds = new BoxContainer { SeparationOverride = 8 };
        bounds.AddChild(new Label { Text = left, HorizontalExpand = true });
        bounds.AddChild(new Label { Text = right, Align = Label.AlignMode.Right });
        _details.AddChild(bounds);
    }

    private void Configure(DevilBodyChangeKind kind, string name, string? organ)
    {
        _details.DisposeAllChildren();
        _details.AddChild(new Label { Text = name, FontColorOverride = Color.FromHex("#F7BD83") });
        var steps = DevilBodyChanges.Steps(kind);
        var amount = kind == DevilBodyChangeKind.Cold ? -5 : steps.FirstOrDefault(value => value > 0);
        var minutes = organ == null ? 20 : 0;
        var body = new RichTextLabel { MaxWidth = 300 };
        var price = new Label { FontColorOverride = Color.FromHex("#F7BD83") };

        var confirm = new Button { Text = Loc.GetString("adt-devil-contract-catalog-confirm") };

        if (steps.Length > 0)
        {
            var limit = steps[^1];
            var strength = new Slider
            {
                MinValue = -limit / 5,
                MaxValue = limit / 5,
                Value = amount / 5,
                Rounded = true,
                HorizontalExpand = true,
            };
            var readout = new Label { Align = Label.AlignMode.Center };
            readout.Text = DevilBodyChanges.FormatAmount(kind, amount);
            strength.OnValueChanged += slider =>
            {
                amount = (int) slider.Value * 5;
                readout.Text = DevilBodyChanges.FormatAmount(kind, amount);
                Render();
            };
            AddScale(strength, DevilBodyChanges.FormatAmount(kind, -limit),
                DevilBodyChanges.FormatAmount(kind, limit), readout);
        }

        if (organ == null)
        {
            var durations = DevilBodyChanges.Durations;
            var duration = new Slider
            {
                MinValue = 0,
                MaxValue = durations.Length - 1,
                Value = Array.IndexOf(durations, minutes),
                Rounded = true,
                HorizontalExpand = true,
            };
            var readout = new Label { Align = Label.AlignMode.Center, Text = DurationLabel(minutes) };
            duration.OnValueChanged += slider =>
            {
                minutes = durations[(int) slider.Value];
                readout.Text = DurationLabel(minutes);
                Render();
            };
            AddScale(duration, DurationLabel(durations[0]), DurationLabel(0), readout);
        }

        _details.AddChild(body);
        _details.AddChild(price);
        confirm.OnPressed += _ =>
        {
            _selected(new DevilBodyChange(kind, amount, minutes, organ));
            Close();
        };
        _details.AddChild(confirm);
        Render();

        void Render()
        {
            var change = new DevilBodyChange(kind, amount, minutes, organ);
            confirm.Disabled = !DevilBodyChanges.IsValid(change);
            body.SetMessage(Robust.Shared.Utility.FormattedMessage.EscapeText(DevilBodyChanges.Describe(change)));
            price.Text = Loc.GetString("adt-devil-contract-catalog-row-price",
                ("price", DevilBodyChanges.Price(change).ToString("0.##", CultureInfo.CurrentCulture)));
        }
    }
}
