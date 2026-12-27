using System.Numerics;
using System.Linq;
using Robust.Shared.Graphics.RSI;
using Content.Client.Resources;
using Content.Client.UserInterface.Controls;
using Content.Shared.ADT.Casino;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Input;
using Robust.Shared.Maths;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Client.ADT.Casino;

public sealed class SlotMachineCasinoMenu : FancyWindow
{
    private readonly SlotMachineCasinoBoundUserInterface _bui;
    private readonly IResourceCache _resCache;
    private readonly SlotMachineFonts _fonts;

    private const float AgreementWidth = 400f;
    private const float SectionSeparation = 8f;

    private readonly ReelsControl _reels = new();
    private readonly Label _jackpotAmount = new();
    private readonly RichTextLabel _bonusBanner = new();
    private readonly RichTextLabel _streakBanner = new();
    private readonly RichTextLabel _nearMissBanner = new();
    private readonly RichTextLabel _freeSpinsBanner = new();
    private readonly RichTextLabel _hotBanner = new();
    private PanelContainer _bonusBannerPanel = null!;
    private PanelContainer _streakBannerPanel = null!;
    private PanelContainer _nearMissBannerPanel = null!;
    private PanelContainer _freeSpinsBannerPanel = null!;
    private PanelContainer _hotBannerPanel = null!;
    private readonly Label _balanceLabel = new();
    private readonly Label _sessionLabel = new();
    private readonly Button _spinButton = new();
    private readonly Button _cashOutButton = new();
    private readonly Button _stopAutoButton = new();
    private readonly BoxContainer _autoRow = new() { Orientation = BoxContainer.LayoutOrientation.Horizontal };
    private readonly Label _statsPlays = new();
    private readonly Label _statsJackpots = new();
    private readonly Label _statsStreak = new();
    private readonly Button[] _betButtons = new Button[5];
    private readonly PanelContainer _gamblePanel = new() { Visible = false };
    private readonly Label _gambleTitle = new();
    private readonly Control _mainContent;
    private int _lastBet = -1;
    private readonly ResultOverlayControl _resultOverlay = new();
    private SlotMachineCasinoBoundUserInterfaceState? _state;
    private int _lastSpinCount = -1;
    private (string Text, Color Color, int Size)? _pendingResult;

    private readonly PanelContainer _agreementPanel;
    private readonly BoxContainer _oddsList = new() { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 1 };
    private readonly Dictionary<string, Label> _oddsLabels = new();
    private readonly TextureButton _rulesButton = new();
    private Dictionary<string, int>? _lastWeights;
    private bool _agreementOpen;
    private readonly Dictionary<Label, (string Text, int Size, int Width, bool Bold)> _fitCache = new();
    private readonly Dictionary<Label, int> _fitLines = new();

    private const string SymbolsRsiPath = "/Textures/ADT/Structures/Machines/slotmachines/casino_symbols.rsi";

    private static readonly (string Id, string State, Color TextColor)[] SymbolData =
    {
        ("seven", "seven", SlotMachineUiColors.Gold),
        ("cherry", "cherry", SlotMachineUiColors.LineRed),
        ("banana", "banana", Color.FromHex("#ffe066")),
        ("strawberry", "strawberry", Color.FromHex("#ff8899")),
        ("grape", "grape", Color.FromHex("#c090ff")),
        ("watermelon", "watermelon", SlotMachineUiColors.LineGreen),
        ("diamond", "diamond", SlotMachineUiColors.BlueText),
        ("star", "star", SlotMachineUiColors.OrangeHot),
        ("wild", "wild", SlotMachineUiColors.GreenWin),
        ("scatter", "scatter", SlotMachineUiColors.PinkBonus),
    };

    public SlotMachineCasinoMenu(SlotMachineCasinoBoundUserInterface bui)
    {
        _bui = bui;
        IoCManager.InjectDependencies(this);
        _resCache = IoCManager.Resolve<IResourceCache>();
        _fonts = new SlotMachineFonts(_resCache);

        Title = Loc.GetString("slotmachine-casino-title");
        MinSize = new Vector2(460, 500);
        SetSize = new Vector2(500, 640);

        foreach (var (id, state, _) in SymbolData)
        {
            if (GetRsiTexture(SymbolsRsiPath, state) is { } tex)
                _reels.Symbols[id] = tex;
        }

        AddRulesButton();

        _mainContent = BuildMainUi();
        _agreementPanel = BuildAgreement();

        var root = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            VerticalExpand = true,
            SeparationOverride = (int) SectionSeparation,
            Margin = new Thickness(4),
        };
        root.AddChild(_mainContent);
        root.AddChild(_agreementPanel);
        ContentsContainer.AddChild(root);

        var intro = BuildIntro();
        _intro = intro;
        ContentsContainer.AddChild(_intro);

        var confetti = new ConfettiControl { Visible = false };
        ContentsContainer.AddChild(confetti);
        _confetti = confetti;
    }

    private readonly ConfettiControl _confetti;
    private IntroControl _intro;

    // ============================ UI construction ============================

    private Control BuildMainUi()
    {
        var scroll = new ScrollContainer
        {
            HorizontalExpand = true,
            VerticalExpand = true,
            HScrollEnabled = false,
        };

        var root = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            HorizontalExpand = true,
            SeparationOverride = 6,
        };
        scroll.AddChild(root);

        var header = MakeSection(string.Empty, out var headerBox);
        var jackpotRow = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            SeparationOverride = 8,
        };
        jackpotRow.AddChild(new Label
        {
            Text = Loc.GetString("slotmachine-casino-jackpot-header"),
            StyleClasses = { "LabelHeading" },
            HorizontalExpand = true,
            VerticalAlignment = Control.VAlignment.Center,
        });
        _jackpotAmount.Text = Loc.GetString("slotmachine-casino-jackpot-amount", ("amount", 0));
        _jackpotAmount.AddStyleClass("LabelHeading");
        _jackpotAmount.Align = Label.AlignMode.Right;
        jackpotRow.AddChild(_jackpotAmount);
        headerBox.AddChild(jackpotRow);
        root.AddChild(header);

        _bonusBannerPanel = MakeBanner(_bonusBanner);
        root.AddChild(_bonusBannerPanel);
        _streakBannerPanel = MakeBanner(_streakBanner);
        root.AddChild(_streakBannerPanel);

        var reelsPanel = new PanelContainer
        {
            HorizontalExpand = true,
            StyleClasses = { "PanelInsetDeep" },
        };
        reelsPanel.AddChild(_reels);
        reelsPanel.AddChild(_resultOverlay);
        root.AddChild(reelsPanel);

        _nearMissBannerPanel = MakeBanner(_nearMissBanner);
        root.AddChild(_nearMissBannerPanel);
        _freeSpinsBannerPanel = MakeBanner(_freeSpinsBanner);
        root.AddChild(_freeSpinsBannerPanel);
        _hotBannerPanel = MakeBanner(_hotBanner);
        root.AddChild(_hotBannerPanel);

        _gamblePanel.AddStyleClass("PanelDeep");
        var gambleBox = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            HorizontalExpand = true,
            SeparationOverride = 6,
            Margin = new Thickness(8),
        };
        _gamblePanel.AddChild(gambleBox);
        _gambleTitle.Align = Label.AlignMode.Center;
        _gambleTitle.FontColorOverride = SlotMachineUiColors.Gold;
        gambleBox.AddChild(_gambleTitle);

        var gambleButtons = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            SeparationOverride = 8,
        };
        gambleBox.AddChild(gambleButtons);

        var redBtn = MakeActionButton(Loc.GetString("slotmachine-casino-gamble-red"));
        redBtn.AddStyleClass("negative");
        redBtn.OnPressed += _ => _bui.SendAction(SlotMachineCasinoAction.Gamble, 0, "red");
        gambleButtons.AddChild(redBtn);

        var blackBtn = MakeActionButton(Loc.GetString("slotmachine-casino-gamble-black"));
        blackBtn.OnPressed += _ => _bui.SendAction(SlotMachineCasinoAction.Gamble, 0, "black");
        gambleButtons.AddChild(blackBtn);

        var collectBtn = MakeActionButton(Loc.GetString("slotmachine-casino-gamble-collect"));
        collectBtn.AddStyleClass("positive");
        collectBtn.OnPressed += _ => _bui.SendAction(SlotMachineCasinoAction.Collect);
        gambleButtons.AddChild(collectBtn);
        root.AddChild(_gamblePanel);

        var betSection = MakeSection(Loc.GetString("slotmachine-casino-bet-title"), out var betBox);
        var betRow = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            SeparationOverride = 6,
        };
        betBox.AddChild(betRow);
        for (var i = 0; i < _betButtons.Length; i++)
        {
            var amount = new[] { 5, 10, 25, 50, 100 }[i];
            var lines = amount switch { 5 => 1, 10 => 2, _ => 3 };
            var btn = new Button { HorizontalExpand = true };
            var inner = new BoxContainer
            {
                Orientation = BoxContainer.LayoutOrientation.Vertical,
                HorizontalExpand = true,
                Align = BoxContainer.AlignMode.Center,
                Margin = new Thickness(0, 4),
            };
            var amountLabel = new Label
            {
                Text = Loc.GetString("slotmachine-casino-bet-amount", ("amount", amount)),
                Align = Label.AlignMode.Center,
            };
            var linesLabel = new Label
            {
                Text = Loc.GetString("slotmachine-casino-lines", ("count", lines)),
                Align = Label.AlignMode.Center,
                FontColorOverride = SlotMachineUiColors.GreyText,
            };
            inner.AddChild(amountLabel);
            inner.AddChild(linesLabel);
            btn.AddChild(inner);
            var captured = amount;
            btn.OnPressed += _ => _bui.SendAction(SlotMachineCasinoAction.SetBet, captured);
            betRow.AddChild(btn);
            _betButtons[i] = btn;
        }
        root.AddChild(betSection);

        var controlsSection = MakeSection(string.Empty, out var controlsBox);
        var balanceRow = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            SeparationOverride = 8,
        };
        balanceRow.AddChild(new Label
        {
            Text = Loc.GetString("slotmachine-casino-balance"),
            HorizontalExpand = true,
            VerticalAlignment = Control.VAlignment.Center,
        });
        _balanceLabel.Text = Loc.GetString("slotmachine-casino-balance-amount", ("amount", 0));
        _balanceLabel.AddStyleClass("LabelHeading");
        _balanceLabel.Align = Label.AlignMode.Right;
        balanceRow.AddChild(_balanceLabel);
        controlsBox.AddChild(balanceRow);
        _sessionLabel.Visible = false;
        _sessionLabel.Align = Label.AlignMode.Right;
        controlsBox.AddChild(_sessionLabel);
        _balanceLabel.ToolTip = Loc.GetString("slotmachine-casino-paymode");

        var actionRow = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            SeparationOverride = 6,
        };
        _spinButton.HorizontalExpand = true;
        _spinButton.MinHeight = 36;
        _spinButton.TextAlign = Label.AlignMode.Center;
        _spinButton.AddStyleClass("positive");
        _spinButton.OnPressed += _ => _bui.SendAction(SlotMachineCasinoAction.Spin);
        actionRow.AddChild(_spinButton);

        _cashOutButton.Text = Loc.GetString("slotmachine-casino-cashout");
        _cashOutButton.TextAlign = Label.AlignMode.Center;
        _cashOutButton.OnPressed += _ => _bui.SendAction(SlotMachineCasinoAction.CashOut);
        actionRow.AddChild(_cashOutButton);
        controlsBox.AddChild(actionRow);

        _autoRow.SeparationOverride = 6;
        foreach (var count in new[] { 5, 10, 25 })
        {
            var autoBtn = new Button
            {
                Text = $"x{count}",
                TextAlign = Label.AlignMode.Center,
                HorizontalExpand = true,
                ToolTip = Loc.GetString("slotmachine-casino-autospin-tooltip", ("count", count)),
            };
            var captured = count;
            autoBtn.OnPressed += _ => _bui.SendAction(SlotMachineCasinoAction.AutoSpin, captured);
            _autoRow.AddChild(autoBtn);
        }
        _stopAutoButton.Text = Loc.GetString("slotmachine-casino-stop-auto");
        _stopAutoButton.TextAlign = Label.AlignMode.Center;
        _stopAutoButton.HorizontalExpand = true;
        _stopAutoButton.Visible = false;
        _stopAutoButton.OnPressed += _ => _bui.SendAction(SlotMachineCasinoAction.StopAuto);
        _autoRow.AddChild(_stopAutoButton);
        controlsBox.AddChild(_autoRow);
        root.AddChild(controlsSection);

        var statsSection = MakeSection(string.Empty, out var statsBox);
        statsSection.ToolTip = Loc.GetString("slotmachine-casino-stats");
        var statsRow = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            SeparationOverride = 8,
        };
        _statsPlays.HorizontalExpand = true;
        statsRow.AddChild(_statsPlays);
        _statsJackpots.Align = Label.AlignMode.Right;
        statsRow.AddChild(_statsJackpots);
        statsBox.AddChild(statsRow);
        _statsStreak.Align = Label.AlignMode.Right;
        _statsStreak.FontColorOverride = SlotMachineUiColors.GreenWin;
        statsBox.AddChild(_statsStreak);
        root.AddChild(statsSection);

        return scroll;
    }

    private IntroControl BuildIntro()
    {
        var intro = new IntroControl
        {
            HorizontalExpand = true,
            VerticalExpand = true,
        };

        var layout = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            HorizontalExpand = true,
            VerticalExpand = true,
            Align = BoxContainer.AlignMode.Center,
            SeparationOverride = 8,
        };
        intro.AddChild(layout);
        layout.AddChild(new Control { VerticalExpand = true });

        layout.AddChild(new TextureRect
        {
            Texture = GetRsiTexture(MachineRsiPath, "mahins"),
            Stretch = TextureRect.StretchMode.KeepAspectCentered,
            SetSize = new Vector2(96, 144),
            HorizontalAlignment = Control.HAlignment.Center,
        });
        layout.AddChild(new Label
        {
            Text = Loc.GetString("slotmachine-casino-intro-title"),
            Align = Label.AlignMode.Center,
            StyleClasses = { "LabelHeadingBigger" },
        });
        layout.AddChild(new Label
        {
            Text = Loc.GetString("slotmachine-casino-intro-subtitle"),
            Align = Label.AlignMode.Center,
            FontColorOverride = SlotMachineUiColors.GreyText,
        });

        var symbolsRow = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 6,
            Align = BoxContainer.AlignMode.Center,
        };
        foreach (var sym in SlotMachineCasinoComponent.SymbolIds)
        {
            symbolsRow.AddChild(new TextureRect
            {
                Texture = _reels.Symbols.GetValueOrDefault(sym),
                Stretch = TextureRect.StretchMode.KeepAspect,
                SetSize = new Vector2(24, 24),
            });
        }
        layout.AddChild(symbolsRow);

        var click = new Label
        {
            Text = Loc.GetString("slotmachine-casino-intro-click"),
            Align = Label.AlignMode.Center,
            FontColorOverride = SlotMachineUiColors.BlueText,
        };
        intro.ClickLabel = click;
        layout.AddChild(click);
        layout.AddChild(new Control { VerticalExpand = true });

        intro.OnKeyBindDown += args =>
        {
            if (args.Function == EngineKeyFunctions.UIClick)
            {
                intro.Visible = false;
                args.Handle();
            }
        };

        return intro;
    }

    private void AddRulesButton()
    {
        var texture = _resCache.GetResource<TextureResource>("/Textures/Interface/VerbIcons/information.svg.192dpi.png").Texture;
        _rulesButton.TextureNormal = texture;
        _rulesButton.ToolTip = Loc.GetString("slotmachine-casino-agreement-tooltip");
        _rulesButton.VerticalAlignment = Control.VAlignment.Center;
        _rulesButton.SetSize = new Vector2(16, 16);
        _rulesButton.Margin = new Thickness(0, 0, 4, 0);
        _rulesButton.OnPressed += _ => ToggleAgreement();

        var header = (Control) CloseButton.Parent!;
        header.RemoveChild(CloseButton);
        header.AddChild(_rulesButton);
        header.AddChild(CloseButton);
    }

    private void ToggleAgreement()
    {
        _agreementOpen = !_agreementOpen;
        _agreementPanel.Visible = _agreementOpen;

        var widthChange = (_agreementOpen ? 1 : -1) * (AgreementWidth + SectionSeparation);
        var center = Position + Size / 2f;
        var size = Size + new Vector2(widthChange, 0);
        MinSize += new Vector2(widthChange, 0);
        SetSize = size;
        LayoutContainer.SetPosition(this, center - size / 2f);
    }

    private PanelContainer BuildAgreement()
    {
        var panel = new PanelContainer
        {
            SetWidth = AgreementWidth,
            VerticalExpand = true,
            Visible = false,
            StyleClasses = { "PanelDeep" },
        };

        var layout = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            HorizontalExpand = true,
            SeparationOverride = 6,
            Margin = new Thickness(8),
        };
        panel.AddChild(layout);

        layout.AddChild(new Label
        {
            Text = Loc.GetString("slotmachine-casino-agreement-company"),
            Align = Label.AlignMode.Center,
            FontColorOverride = SlotMachineUiColors.GreyText,
        });
        layout.AddChild(new Label
        {
            Text = Loc.GetString("slotmachine-casino-agreement-title"),
            Align = Label.AlignMode.Center,
            StyleClasses = { "LabelHeading" },
        });
        var subtitle = new RichTextLabel { HorizontalExpand = true };
        subtitle.SetMessage(FormattedMessage.FromMarkupPermissive(Loc.GetString("slotmachine-casino-agreement-subtitle")), SlotMachineUiColors.GreyText);
        layout.AddChild(subtitle);

        var scroll = new ScrollContainer
        {
            HorizontalExpand = true,
            VerticalExpand = true,
            HScrollEnabled = false,
        };
        var body = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            HorizontalExpand = true,
            SeparationOverride = 8,
        };
        scroll.AddChild(body);
        layout.AddChild(scroll);

        AgreementSection(body, SlotMachineUiColors.LineRed, "slotmachine-casino-agreement-notice-header",
            new[] { "slotmachine-casino-agreement-notice" });
        AgreementSection(body, SlotMachineUiColors.Gold, "slotmachine-casino-agreement-howto-header",
            new[] { "slotmachine-casino-agreement-howto" });
        AgreementSection(body, SlotMachineUiColors.GreenWin, "slotmachine-casino-agreement-payout-header",
            new[]
            {
                "slotmachine-casino-agreement-payout-5",
                "slotmachine-casino-agreement-payout-4",
                "slotmachine-casino-agreement-payout-3",
                "slotmachine-casino-agreement-payout-scatter",
                "slotmachine-casino-agreement-payout-bonus",
                "slotmachine-casino-agreement-payout-gamble",
                "slotmachine-casino-agreement-payout-jackpot",
            });

        body.AddChild(new Label
        {
            Text = Loc.GetString("slotmachine-casino-agreement-odds-header"),
            StyleClasses = { "LabelHeading" },
        });
        foreach (var sym in SlotMachineCasinoComponent.SymbolIds)
        {
            var label = new Label();
            _oddsLabels[sym] = label;
            _oddsList.AddChild(label);
        }
        body.AddChild(_oddsList);
        var oddsNote = new RichTextLabel { HorizontalExpand = true };
        oddsNote.SetMessage(FormattedMessage.FromMarkupPermissive(Loc.GetString("slotmachine-casino-agreement-odds-note")), SlotMachineUiColors.GreyText);
        body.AddChild(oddsNote);

        return panel;
    }

    private void AgreementSection(
        BoxContainer body, Color headerColor, string header,
        string[] lines, bool fine = false)
    {
        body.AddChild(new Label
        {
            Text = Loc.GetString(header),
            FontColorOverride = headerColor,
            StyleClasses = { "LabelHeading" },
        });
        foreach (var line in lines)
        {
            // RichTextLabel wraps text to the panel width; plain Labels would overflow and get clipped.
            var rtl = new RichTextLabel { HorizontalExpand = true };
            rtl.SetMessage(
                FormattedMessage.FromMarkupPermissive(Loc.GetString(line)),
                fine ? Color.FromHex("#9a9aa8") : Color.FromHex("#c8c8d8"));
            body.AddChild(rtl);
        }
    }

    private void UpdateOdds(Dictionary<string, int> weights)
    {
        if (_lastWeights != null && _lastWeights.Count == weights.Count &&
            _lastWeights.All(kv => weights.TryGetValue(kv.Key, out var w) && w == kv.Value))
            return;
        _lastWeights = new Dictionary<string, int>(weights);

        var total = 0;
        foreach (var (_, weight) in weights)
            total += weight;

        foreach (var (id, _, color) in SymbolData)
        {
            if (!_oddsLabels.TryGetValue(id, out var label))
                continue;
            var weight = weights.GetValueOrDefault(id);
            var percent = total > 0 ? (int) MathF.Round(weight * 100f / total) : 0;
            label.Text = Loc.GetString("slotmachine-casino-agreement-odds-line",
                ("name", Loc.GetString($"slotmachine-casino-sym-{id}")), ("percent", percent));
            label.FontColorOverride = color;
        }
    }

    // ============================ helpers ============================

    private static float MeasureText(Font font, string text)
    {
        var width = 0f;
        foreach (var rune in text.EnumerateRunes())
        {
            var metrics = font.GetCharMetrics(rune, 1f);
            if (metrics != null)
                width += metrics.Value.Advance;
        }
        return width;
    }

    private static List<string> WrapLines(Font font, string text, float maxWidth)
    {
        var lines = new List<string>();
        var current = string.Empty;
        foreach (var word in text.Split(' '))
        {
            var candidate = current.Length == 0 ? word : current + " " + word;
            if (current.Length > 0 && MeasureText(font, candidate) > maxWidth)
            {
                lines.Add(current);
                current = word;
            }
            else
            {
                current = candidate;
            }
        }
        if (current.Length > 0)
            lines.Add(current);
        return lines;
    }

    private int SetFittedText(Label label, string text, int size, bool bold, float maxWidth, int maxLines = 2)
    {
        var key = (text, size, (int) maxWidth, bold);
        if (_fitCache.TryGetValue(label, out var cached) && cached == key)
            return _fitLines.GetValueOrDefault(label, 1);
        _fitCache[label] = key;

        for (var s = size; s >= 9; s--)
        {
            var font = _fonts.Get(s, bold);
            var lines = WrapLines(font, text, maxWidth);
            if (lines.Count <= maxLines)
            {
                label.FontOverride = font;
                label.Text = string.Join('\n', lines);
                _fitLines[label] = lines.Count;
                return lines.Count;
            }
        }

        var fallback = _fonts.Get(9, bold);
        var fallbackLines = WrapLines(fallback, text, maxWidth);
        label.FontOverride = fallback;
        label.Text = string.Join('\n', fallbackLines);
        _fitLines[label] = fallbackLines.Count;
        return fallbackLines.Count;
    }

    private static PanelContainer MakeBanner(RichTextLabel label)
    {
        label.HorizontalExpand = true;
        label.Margin = new Thickness(8, 4);
        label.Visible = false;
        var panel = new PanelContainer
        {
            HorizontalExpand = true,
            Visible = false,
            StyleClasses = { "PanelDeep" },
        };
        panel.AddChild(label);
        return panel;
    }

    private static PanelContainer MakeSection(string title, out BoxContainer box)
    {
        var panel = new PanelContainer
        {
            HorizontalExpand = true,
            StyleClasses = { "PanelDeep" },
        };
        box = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            HorizontalExpand = true,
            SeparationOverride = 6,
            Margin = new Thickness(8),
        };
        panel.AddChild(box);

        if (!string.IsNullOrEmpty(title))
        {
            box.AddChild(new Label
            {
                Text = title,
                StyleClasses = { "LabelHeading" },
            });
        }

        return panel;
    }

    private static Button MakeActionButton(string text)
    {
        return new Button
        {
            Text = text,
            HorizontalExpand = true,
            TextAlign = Label.AlignMode.Center,
            MinHeight = 32,
        };
    }

    // ============================ state ============================

    public void UpdateState(SlotMachineCasinoBoundUserInterfaceState state)
    {
        _state = state;

        _jackpotAmount.Text = Loc.GetString("slotmachine-casino-jackpot-amount", ("amount", state.Money));
        _reels.Reels = state.Reels;
        _reels.Stopped = state.ReelsStopped;
        _reels.Working = state.Working;
        _reels.WinningLine = state.WinningLine;

        _bonusBanner.Visible = state.BonusActive && !state.Working;
        _bonusBannerPanel.Visible = _bonusBanner.Visible;
        _bonusBanner.SetMessage(FormattedMessage.FromMarkupPermissive(Loc.GetString("slotmachine-casino-banner-bonus", ("multiplier", state.BonusMultiplier))), SlotMachineUiColors.PinkBonus);
        _streakBanner.Visible = state.WinStreak >= 2;
        _streakBannerPanel.Visible = _streakBanner.Visible;
        _streakBanner.SetMessage(FormattedMessage.FromMarkupPermissive(Loc.GetString("slotmachine-casino-banner-streak", ("count", state.WinStreak))), SlotMachineUiColors.GreenWin);

        if (_lastSpinCount == -1)
        {
            _lastSpinCount = state.SpinCount;
        }
        else if (state.SpinCount != _lastSpinCount && !state.Working &&
                 !string.IsNullOrEmpty(state.ResultMessage))
        {
            _lastSpinCount = state.SpinCount;
            _pendingResult = (
                state.ResultMessage,
                ResultColor(state.ResultType),
                state.ResultType == "jackpot" ? 22 : 18);
        }


        _nearMissBanner.Visible = state.NearMiss && !state.Working;
        _nearMissBannerPanel.Visible = _nearMissBanner.Visible;
        _nearMissBanner.SetMessage(FormattedMessage.FromMarkupPermissive(Loc.GetString("slotmachine-casino-nearmiss", ("message", state.NearMissMessage))), SlotMachineUiColors.OrangeHot);
        _freeSpinsBanner.Visible = state.FreeSpinsRemaining > 0;
        _freeSpinsBannerPanel.Visible = _freeSpinsBanner.Visible;
        _freeSpinsBanner.SetMessage(FormattedMessage.FromMarkupPermissive(Loc.GetString("slotmachine-casino-banner-freespins", ("count", state.FreeSpinsRemaining))), SlotMachineUiColors.GreenWin);
        _hotBanner.Visible = state.LossStreak >= state.LossStreakHot && !state.Working;
        _hotBannerPanel.Visible = _hotBanner.Visible;
        _hotBanner.SetMessage(FormattedMessage.FromMarkupPermissive(Loc.GetString("slotmachine-casino-banner-hot", ("count", state.LossStreak))), SlotMachineUiColors.OrangeHot);

        _gambleTitle.Text = Loc.GetString("slotmachine-casino-gamble-title", ("amount", state.GambleAmount));

        UpdateOdds(state.SymbolWeights);

        if (_lastBet != state.BetAmount)
        {
            _lastBet = state.BetAmount;
            for (var i = 0; i < _betButtons.Length; i++)
            {
                var bet = new[] { 5, 10, 25, 50, 100 }[i];
                _betButtons[i].Pressed = state.BetAmount == bet;
            }
        }

        foreach (var btn in _betButtons)
            btn.Disabled = state.Working || state.FreeSpinsRemaining > 0;
        _balanceLabel.Text = Loc.GetString("slotmachine-casino-balance-amount", ("amount", state.Balance));
        if (state.SessionWinnings != 0)
        {
            _sessionLabel.Visible = true;
            _sessionLabel.Text = Loc.GetString("slotmachine-casino-session",
                ("sign", state.SessionWinnings > 0 ? "+" : ""), ("amount", state.SessionWinnings));
            _sessionLabel.FontColorOverride = state.SessionWinnings > 0 ? SlotMachineUiColors.GreenWin : SlotMachineUiColors.LineRed;
        }
        else
        {
            _sessionLabel.Visible = false;
        }

        _spinButton.Text = state.Working
            ? (state.AutoSpin ? Loc.GetString("slotmachine-casino-spin-auto") : Loc.GetString("slotmachine-casino-spin-spinning"))
            : state.FreeSpinsRemaining > 0
                ? Loc.GetString("slotmachine-casino-spin-free")
                : Loc.GetString("slotmachine-casino-spin", ("amount", state.BetAmount));

        _stopAutoButton.Visible = state.AutoSpin;
        foreach (var child in _autoRow.Children)
        {
            if (child is Button b && b != _stopAutoButton)
                b.Visible = !state.AutoSpin;
        }

        _statsPlays.Text = Loc.GetString("slotmachine-casino-stats-plays", ("count", state.Plays));
        _statsJackpots.Text = Loc.GetString("slotmachine-casino-stats-jackpots", ("count", state.Jackpots));
        _statsStreak.Text = state.WinStreak > 0
            ? Loc.GetString("slotmachine-casino-stats-streak", ("count", state.WinStreak))
            : string.Empty;
        _statsStreak.Visible = state.WinStreak > 0;

        _confetti.Visible = state.ShowConfetti && !state.Working;
        if (_confetti.Visible)
            _confetti.Restart();
    }

    private static Color ResultColor(string type) => type switch
    {
        "jackpot" => SlotMachineUiColors.Gold,
        "win" => SlotMachineUiColors.GreenWin,
        "small" => SlotMachineUiColors.BlueText,
        "bonus" => SlotMachineUiColors.PinkBonus,
        _ => SlotMachineUiColors.GreyLose,
    };

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        _time += args.DeltaSeconds;
        _reels.Time = _time;
        _intro.Time = _time;

        if (_state == null)
            return;

        var uiReady = !_state.Working && !_reels.Working && _reels.AllLanded;
        _gamblePanel.Visible = uiReady && _state.GambleAvailable;

        var canSpin = uiReady &&
            (_state.FreeSpinsRemaining > 0 || _state.Balance >= _state.BetAmount);
        _spinButton.Disabled = !canSpin;
        _cashOutButton.Disabled = !uiReady || _state.Balance <= 0;
        foreach (var child in _autoRow.Children)
        {
            if (child is Button b && b != _stopAutoButton)
                b.Disabled = !uiReady;
        }

        if (_state.Working)
        {
            _pendingResult = null;
            _resultOverlay.Hide();
        }
        else if (_pendingResult != null && uiReady)
        {
            var (text, color, size) = _pendingResult.Value;
            SetFittedText(_resultOverlay.Label, text, size, true,
                MathF.Max(220f, _reels.Width - 16f), maxLines: 3);
            _resultOverlay.Show(_resultOverlay.Label.Text ?? text, color, _resultOverlay.Label.FontOverride!);
            _pendingResult = null;
        }

    }

    private float _time;


    private const string MachineRsiPath = "/Textures/ADT/Structures/Machines/slotmachines/kazino.rsi";
    private Texture? GetRsiTexture(string rsiPath, string state)
    {
        var rsi = _resCache.GetResource<RSIResource>(new ResPath(rsiPath)).RSI;
        if (!rsi.TryGetState(state, out var frames))
            return null;
        var textures = frames.GetFrames(RsiDirection.South);
        return textures.Length > 0 ? textures[0] : null;
    }
}
