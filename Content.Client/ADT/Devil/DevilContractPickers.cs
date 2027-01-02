using System.Globalization;
using System.Linq;
using System.Numerics;
using Content.Shared.ADT.Devil;
using Robust.Client.GameObjects;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client.ADT.Devil;

public sealed partial class DevilCardPickerWindow : DefaultWindow
{
    [Dependency] private IEntityManager _entities = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IResourceCache _resources = default!;

    public event Action<DevilContractEffect>? OnSelected;

    private readonly List<(Control Row, string Id, string Name)> _rows = new();

    public DevilCardPickerWindow(DevilContractEffectType type, int multiplier, string reason)
    {
        IoCManager.InjectDependencies(this);

        Title = Loc.GetString(type == DevilContractEffectType.Effect ? "adt-devil-contract-effect-catalog" : "adt-devil-contract-punishment-catalog");
        MinSize = new Vector2(510, 360);

        var sprites = _entities.System<SpriteSystem>();
        var list = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 4,
        };

        foreach (var card in _prototypes.EnumeratePrototypes<DevilContractCardPrototype>().Where(card => card.Section == type).OrderBy(card => card.Cost))
        {
            if (!Enum.TryParse<DevilContractEffect>(card.ID, out var effect))
                continue;

            var row = CreateRow(card, effect, sprites, multiplier, reason);
            list.AddChild(row);
            _rows.Add((row, card.ID, DevilContractRules.EffectName(effect)));
        }

        var search = new LineEdit
        {
            PlaceHolder = Loc.GetString("adt-devil-contract-catalog-search"),
        };
        search.OnTextChanged += args => Filter(args.Text.Trim());

        var scroll = new ScrollContainer
        {
            HorizontalExpand = true,
            VerticalExpand = true,
        };
        scroll.AddChild(list);

        var content = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 6,
        };
        content.AddChild(search);
        content.AddChild(scroll);

        var frame = new PanelContainer
        {
            PanelOverride = DevilContractWindow.CreateScrollFrame(_resources),
        };
        frame.AddChild(content);
        Contents.AddChild(frame);
    }

    private Control CreateRow(DevilContractCardPrototype card, DevilContractEffect effect, SpriteSystem sprites, int multiplier, string reason)
    {
        var icon = card.Icon != null
            ? sprites.Frame0(card.Icon)
            : card.Visual is { } visual ? sprites.GetPrototypeIcon(visual.Id).Default : null;

        var row = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 8,
        };

        row.AddChild(new TextureRect
        {
            Texture = icon,
            MinSize = new Vector2(32, 32),
            Stretch = TextureRect.StretchMode.KeepAspectCentered,
        });

        var button = new Button
        {
            Text = DevilContractRules.EffectName(effect),
            HorizontalExpand = true,
        };
        button.OnPressed += _ =>
        {
            OnSelected?.Invoke(effect);
            Close();
        };
        row.AddChild(button);

        var duration = card.Duration is { } seconds
            ? Loc.GetString("adt-devil-contract-card-duration", ("time", seconds.ToString("0.##", CultureInfo.CurrentCulture)))
            : Loc.GetString("adt-devil-contract-card-once");

        row.AddChild(new Label
        {
            Text = duration,
            MinWidth = 65,
            VerticalAlignment = VAlignment.Center,
        });

        row.AddChild(new Label
        {
            Text = DevilContractWindow.FormatPrice(card.Cost, multiplier),
            ToolTip = multiplier > 1 ? reason : null,
            MinWidth = 62,
            VerticalAlignment = VAlignment.Center,
            FontColorOverride = Color.FromHex("#F7BD83"),
        });

        return row;
    }

    private void Filter(string search)
    {
        foreach (var (row, id, name) in _rows)
        {
            row.Visible = name.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                || id.Contains(search, StringComparison.OrdinalIgnoreCase);
        }
    }
}

public sealed partial class DevilBodyPickerWindow : DefaultWindow
{
    [Dependency] private IResourceCache _resources = default!;

    public event Action<DevilBodyChange>? OnSelected;

    private readonly BoxContainer _entries = new()
    {
        Orientation = BoxContainer.LayoutOrientation.Vertical,
        SeparationOverride = 4,
    };

    private readonly BoxContainer _details = new()
    {
        Orientation = BoxContainer.LayoutOrientation.Vertical,
        SeparationOverride = 6,
    };

    private readonly OptionButton _group = new();

    private readonly LineEdit _search = new()
    {
        HorizontalExpand = true,
    };

    public DevilBodyPickerWindow()
    {
        IoCManager.InjectDependencies(this);

        Title = Loc.GetString("adt-devil-body-title");
        MinSize = new Vector2(640, 430);
        _search.PlaceHolder = Loc.GetString("adt-devil-contract-catalog-search");

        for (var i = 0; i < DevilBodyChanges.Groups.Length; i++)
        {
            _group.AddItem(Loc.GetString($"adt-devil-body-group-{DevilBodyChanges.Groups[i]}"), i);
        }

        _group.SelectId(0);
        _group.OnItemSelected += args =>
        {
            _group.SelectId(args.Id);
            Refresh();
        };
        _search.OnTextChanged += _ => Refresh();

        var toolbar = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 6,
        };
        toolbar.AddChild(_group);
        toolbar.AddChild(_search);

        var entries = new ScrollContainer
        {
            VerticalExpand = true,
            HorizontalExpand = true,
            MinWidth = 210,
        };
        entries.AddChild(_entries);

        var details = new ScrollContainer
        {
            VerticalExpand = true,
            HorizontalExpand = true,
            MinWidth = 300,
        };
        details.AddChild(_details);

        var split = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 14,
            VerticalExpand = true,
        };
        split.AddChild(entries);
        split.AddChild(details);

        var layout = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 8,
        };
        layout.AddChild(toolbar);
        layout.AddChild(split);

        var frame = new PanelContainer
        {
            PanelOverride = DevilContractWindow.CreateScrollFrame(_resources),
        };
        frame.AddChild(layout);
        Contents.AddChild(frame);

        _details.AddChild(new Label
        {
            Text = Loc.GetString("adt-devil-body-select"),
        });

        Refresh();
    }

    private void Refresh()
    {
        _entries.RemoveAllChildren();
        var group = DevilBodyChanges.Groups[_group.SelectedId];
        var search = _search.Text.Trim();

        foreach (var kind in Enum.GetValues<DevilBodyChangeKind>())
        {
            if (group != "all" && group != DevilBodyChanges.Group(kind))
                continue;

            if (kind != DevilBodyChangeKind.RestoreOrgan)
            {
                AddEntry(kind, DevilBodyChanges.CardName(kind), null, search);
                continue;
            }

            foreach (var organ in DevilBodyChanges.Organs)
            {
                AddEntry(kind, DevilBodyChanges.OrganName(organ.Id), organ.Id, search);
            }
        }

        if (_entries.ChildCount == 0)
        {
            _entries.AddChild(new Label
            {
                Text = Loc.GetString("adt-devil-contract-catalog-empty"),
            });
        }
    }

    private void AddEntry(DevilBodyChangeKind kind, string name, string? organ, string search)
    {
        if (!name.Contains(search, StringComparison.CurrentCultureIgnoreCase))
            return;

        var button = new Button
        {
            Text = name,
            HorizontalExpand = true,
        };
        button.OnPressed += _ => Configure(kind, name, organ);
        _entries.AddChild(button);
    }

    private void Configure(DevilBodyChangeKind kind, string name, string? organ)
    {
        _details.RemoveAllChildren();
        _details.AddChild(new Label
        {
            Text = name,
            FontColorOverride = Color.FromHex("#F7BD83"),
        });

        var amount = DevilBodyChanges.HasAmount(kind) ? 5 : 0;
        var minutes = organ == null ? 20 : 0;
        var description = new RichTextLabel
        {
            MaxWidth = 300,
        };
        var price = new Label
        {
            FontColorOverride = Color.FromHex("#F7BD83"),
        };
        var confirm = new Button
        {
            Text = Loc.GetString("adt-devil-contract-catalog-confirm"),
        };

        if (DevilBodyChanges.HasAmount(kind))
        {
            var limit = DevilBodyChanges.Steps[^1];
            var readout = new Label
            {
                Align = Label.AlignMode.Center,
                Text = DevilBodyChanges.FormatAmount(amount),
            };
            var slider = new Slider
            {
                MinValue = -limit / 5,
                MaxValue = limit / 5,
                Value = amount / 5,
                Rounded = true,
                HorizontalExpand = true,
            };
            slider.OnValueChanged += value =>
            {
                amount = (int) value.Value * 5;
                readout.Text = DevilBodyChanges.FormatAmount(amount);
                Render();
            };

            AddScale(slider, readout, DevilBodyChanges.FormatAmount(-limit), DevilBodyChanges.FormatAmount(limit));
        }

        if (organ == null)
        {
            var durations = DevilBodyChanges.Durations;
            var readout = new Label
            {
                Align = Label.AlignMode.Center,
                Text = DevilBodyChanges.FormatDuration(minutes),
            };
            var slider = new Slider
            {
                MinValue = 0,
                MaxValue = durations.Length - 1,
                Value = Array.IndexOf(durations, minutes),
                Rounded = true,
                HorizontalExpand = true,
            };
            slider.OnValueChanged += value =>
            {
                minutes = durations[(int) value.Value];
                readout.Text = DevilBodyChanges.FormatDuration(minutes);
                Render();
            };

            AddScale(slider, readout, DevilBodyChanges.FormatDuration(durations[0]), DevilBodyChanges.FormatDuration(0));
        }

        confirm.OnPressed += _ =>
        {
            OnSelected?.Invoke(new DevilBodyChange(kind, amount, minutes, organ));
            Close();
        };

        _details.AddChild(description);
        _details.AddChild(price);
        _details.AddChild(confirm);
        Render();

        void Render()
        {
            var change = new DevilBodyChange(kind, amount, minutes, organ);
            confirm.Disabled = !DevilBodyChanges.IsValid(change);
            description.SetMessage(FormattedMessage.EscapeText(DevilBodyChanges.Describe(change)));
            price.Text = Loc.GetString("adt-devil-contract-catalog-row-price",
                ("price", DevilBodyChanges.Price(change).ToString("0.##", CultureInfo.CurrentCulture)));
        }
    }

    private void AddScale(Slider slider, Label readout, string left, string right)
    {
        var bounds = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 8,
        };
        bounds.AddChild(new Label
        {
            Text = left,
            HorizontalExpand = true,
        });
        bounds.AddChild(new Label
        {
            Text = right,
            Align = Label.AlignMode.Right,
        });

        _details.AddChild(readout);
        _details.AddChild(slider);
        _details.AddChild(bounds);
    }
}
