using System.Linq;
using System.Numerics;
using Content.Client.Message;
using Content.Client.UserInterface.Controls;
using Content.Shared.ADT.Cult;
using Robust.Client.GameObjects;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;

namespace Content.Client.ADT.Cult;

public sealed partial class ADTCultAltarWindow : FancyWindow
{
    [Dependency] private IEntityManager _entMan = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    public event Action<ProtoId<ADTCultRitePrototype>>? OnRite;
    public event Action<ProtoId<ADTCultSectPrototype>, List<ProtoId<ADTCultAspectPrototype>>>? OnSect;

    private readonly SpriteSystem _sprite;
    private readonly RichTextLabel _resources;
    private readonly BoxContainer _aspects;
    private readonly BoxContainer _list;
    private readonly RichTextLabel _details;
    private readonly BoxContainer _custom;
    private readonly Button _confirm;
    private readonly LineEdit _search;

    private ADTCultAltarState? _state;
    private ProtoId<ADTCultRitePrototype>? _rite;
    private ProtoId<ADTCultSectPrototype>? _sect;
    private readonly List<ProtoId<ADTCultAspectPrototype>> _picked = new();

    public ADTCultAltarWindow()
    {
        IoCManager.InjectDependencies(this);
        _sprite = _entMan.System<SpriteSystem>();

        Title = Loc.GetString("adt-cult-altar-title");
        MinSize = new Vector2(760, 540);
        SetSize = new Vector2(820, 600);

        _resources = new RichTextLabel
        {
            Margin = new Thickness(8, 6),
        };
        _aspects = new BoxContainer
        {
            Margin = new Thickness(8, 0, 8, 6),
            SeparationOverride = 10,
        };
        _search = new LineEdit
        {
            PlaceHolder = Loc.GetString("adt-cult-altar-search"),
            Margin = new Thickness(4),
        };
        _list = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            HorizontalExpand = true,
            SeparationOverride = 2,
        };
        _details = new RichTextLabel
        {
            Margin = new Thickness(10),
            HorizontalExpand = true,
            VerticalAlignment = VAlignment.Top,
        };
        _custom = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            Margin = new Thickness(10, 0),
            Visible = false,
        };
        _confirm = new Button
        {
            Margin = new Thickness(8),
            Disabled = true,
        };

        _search.OnTextChanged += _ => RefreshList();
        _confirm.OnPressed += _ => Confirm();

        ContentsContainer.AddChild(new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            VerticalExpand = true,
            Children =
            {
                _resources,
                _aspects,
                new BoxContainer
                {
                    VerticalExpand = true,
                    Children =
                    {
                        new BoxContainer
                        {
                            Orientation = BoxContainer.LayoutOrientation.Vertical,
                            MinWidth = 320,
                            Children =
                            {
                                _search,
                                new ScrollContainer
                                {
                                    VerticalExpand = true,
                                    HScrollEnabled = false,
                                    Children =
                                    {
                                        _list,
                                    },
                                },
                            },
                        },
                        new BoxContainer
                        {
                            Orientation = BoxContainer.LayoutOrientation.Vertical,
                            HorizontalExpand = true,
                            Children =
                            {
                                new ScrollContainer
                                {
                                    VerticalExpand = true,
                                    HScrollEnabled = false,
                                    Children =
                                    {
                                        new BoxContainer
                                        {
                                            Orientation = BoxContainer.LayoutOrientation.Vertical,
                                            HorizontalExpand = true,
                                            Children =
                                            {
                                                _details,
                                                _custom,
                                            },
                                        },
                                    },
                                },
                                _confirm,
                            },
                        },
                    },
                },
            },
        });
    }

    public void Update(ADTCultAltarState state)
    {
        var rebuild = _state == null
            || _state.ChoosingSect != state.ChoosingSect
            || _state.Talisman != state.Talisman
            || _state.Rites.Count != state.Rites.Count
            || !_state.Aspects.OrderBy(pair => pair.Key.Id).SequenceEqual(state.Aspects.OrderBy(pair => pair.Key.Id));

        _state = state;

        _resources.SetMarkup(Loc.GetString("adt-cult-altar-resources",
            ("favor", (int) state.Favor),
            ("max", (int) state.MaxFavor),
            ("piety", (int) state.Piety),
            ("gain", state.PassiveGain.ToString("0.0")),
            ("members", state.Members)));

        if (rebuild)
        {
            RefreshAspects();
            RefreshList();
        }

        RefreshDetails();
    }

    private void RefreshAspects()
    {
        _aspects.RemoveAllChildren();

        if (_state == null)
            return;

        foreach (var (id, power) in _state.Aspects)
        {
            if (!_proto.Resolve(id, out var aspect))
                continue;

            _aspects.AddChild(CreateAspect(aspect, power));
        }
    }

    private BoxContainer CreateAspect(ADTCultAspectPrototype aspect, int power)
    {
        return new BoxContainer
        {
            SeparationOverride = 3,
            ToolTip = Loc.GetString(aspect.Description),
            MouseFilter = MouseFilterMode.Stop,
            Children =
            {
                new TextureRect
                {
                    Texture = _sprite.Frame0(aspect.Icon),
                    Stretch = TextureRect.StretchMode.KeepAspectCentered,
                    MinSize = new Vector2(24, 24),
                },
                new Label
                {
                    Text = $"{Loc.GetString(aspect.Name)} {power}",
                    FontColorOverride = Color.InterpolateBetween(aspect.Color, Color.White, 0.35f),
                },
            },
        };
    }

    private void RefreshList()
    {
        _list.RemoveAllChildren();

        if (_state == null)
            return;

        var filter = _search.Text.Trim();

        if (_state.ChoosingSect)
        {
            foreach (var sect in _proto.EnumeratePrototypes<ADTCultSectPrototype>().OrderBy(sect => sect.Order))
            {
                AddEntry(Loc.GetString(sect.Name), filter, true, () => SelectSect(sect.ID));
            }

            return;
        }

        foreach (var entry in _state.Rites.OrderByDescending(entry => entry.Available))
        {
            if (!_proto.Resolve(entry.Rite, out var rite))
                continue;

            AddEntry(Loc.GetString(rite.Name), filter, entry.Available, () => SelectRite(rite.ID));
        }
    }

    private void AddEntry(string name, string filter, bool available, Action onPressed)
    {
        if (filter.Length > 0 && !name.Contains(filter, StringComparison.CurrentCultureIgnoreCase))
            return;

        var button = new Button
        {
            Text = name,
            TextAlign = Label.AlignMode.Left,
            HorizontalExpand = true,
            ClipText = true,
            ModulateSelfOverride = available ? null : Color.FromHex("#666666"),
        };

        button.OnPressed += _ => onPressed();
        _list.AddChild(button);
    }

    private void SelectSect(ProtoId<ADTCultSectPrototype> sect)
    {
        _sect = sect;
        _picked.Clear();
        RefreshDetails();
    }

    private void SelectRite(ProtoId<ADTCultRitePrototype> rite)
    {
        _rite = rite;
        RefreshDetails();
    }

    private void RefreshDetails()
    {
        if (_state == null)
            return;

        _custom.Visible = false;

        if (_state.ChoosingSect)
        {
            RefreshSect();
            return;
        }

        _confirm.Text = Loc.GetString(_state.Talisman ? "adt-cult-altar-charge" : "adt-cult-altar-perform");

        if (_rite is not { } id || !_proto.TryIndex(id, out var rite) || _state.Rites.FirstOrDefault(entry => entry.Rite == id) is not { } selected)
        {
            _details.SetMarkup(Loc.GetString("adt-cult-altar-choose-rite"));
            _confirm.Disabled = true;
            return;
        }

        var lines = new List<string>
        {
            Loc.GetString("adt-cult-altar-rite-name", ("name", Loc.GetString(rite.Name))),
            Loc.GetString(rite.Description),
            Loc.GetString("adt-cult-altar-rite-cost", ("favor", selected.Favor), ("piety", selected.Piety)),
            Loc.GetString("adt-cult-altar-rite-time", ("seconds", (int) rite.Duration.TotalSeconds)),
        };

        if (rite.Aspects.Count > 0)
        {
            var aspects = rite.Aspects.Select(pair => $"{Loc.GetString(_proto.Index(pair.Key).Name)} {pair.Value}");
            lines.Add(Loc.GetString("adt-cult-altar-rite-aspects", ("aspects", string.Join(", ", aspects))));
        }

        if (selected.Available && rite.Aspects.Count > 0)
            lines.Add(Loc.GetString("adt-cult-altar-rite-power", ("power", selected.Power)));

        foreach (var rule in rite.Pedestals)
        {
            lines.Add(Loc.GetString("adt-cult-altar-rite-pedestal", ("name", Loc.GetString(rule.Name)), ("count", rule.Amount)));
        }

        if (!rite.CanTalisman)
            lines.Add(Loc.GetString("adt-cult-altar-rite-no-talisman"));

        _details.SetMarkup(string.Join("\n\n", lines));
        _confirm.Disabled = !selected.Available || _state.Busy || _state.Favor < selected.Favor || _state.Piety < selected.Piety;
    }

    private void RefreshSect()
    {
        _confirm.Text = Loc.GetString("adt-cult-altar-sect-choose");

        if (_sect is not { } id || !_proto.TryIndex(id, out var sect))
        {
            _details.SetMarkup(Loc.GetString("adt-cult-altar-sect-hint"));
            _confirm.Disabled = true;
            return;
        }

        var lines = new List<string>
        {
            Loc.GetString("adt-cult-altar-rite-name", ("name", Loc.GetString(sect.Name))),
            Loc.GetString(sect.Description),
        };

        foreach (var (aspectId, power) in sect.Aspects)
        {
            var aspect = _proto.Index(aspectId);
            lines.Add(Loc.GetString("adt-cult-altar-sect-aspect", ("name", Loc.GetString(aspect.Name)), ("power", power), ("description", Loc.GetString(aspect.Description))));
        }

        if (sect.CustomAspects > 0)
        {
            lines.Add(Loc.GetString("adt-cult-altar-sect-custom", ("count", sect.CustomAspects - _picked.Count)));
            RefreshCustom(sect);
        }

        _details.SetMarkup(string.Join("\n\n", lines));
        _confirm.Disabled = _picked.Count != sect.CustomAspects;
    }

    private void RefreshCustom(ADTCultSectPrototype sect)
    {
        _custom.Visible = true;
        _custom.RemoveAllChildren();

        foreach (var aspect in _proto.EnumeratePrototypes<ADTCultAspectPrototype>().OrderBy(aspect => Loc.GetString(aspect.Name)))
        {
            var count = _picked.Count(id => id == aspect.ID);
            var label = CreateAspect(aspect, count);
            label.HorizontalExpand = true;

            var minus = new Button
            {
                Text = "-",
                MinWidth = 32,
                Disabled = count == 0,
            };
            var plus = new Button
            {
                Text = "+",
                MinWidth = 32,
                Disabled = _picked.Count >= sect.CustomAspects,
            };

            minus.OnPressed += _ =>
            {
                _picked.Remove(aspect.ID);
                RefreshDetails();
            };
            plus.OnPressed += _ =>
            {
                _picked.Add(aspect.ID);
                RefreshDetails();
            };

            _custom.AddChild(new BoxContainer
            {
                Children =
                {
                    label,
                    minus,
                    plus,
                },
            });
        }
    }

    private void Confirm()
    {
        if (_state == null)
            return;

        if (_state.ChoosingSect)
        {
            if (_sect is { } sect)
                OnSect?.Invoke(sect, _picked.ToList());

            return;
        }

        if (_rite is { } rite)
            OnRite?.Invoke(rite);
    }
}
