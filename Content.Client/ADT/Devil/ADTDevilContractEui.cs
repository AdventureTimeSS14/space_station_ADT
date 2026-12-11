using System.Numerics;
using System.Globalization;
using System.Linq;
using Content.Client.Eui;
using Content.Client.ADT.SpawnMenu.UI;
using Content.Shared.ADT.Devil;
using Content.Shared.Eui;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Utility;
using Robust.Shared.Prototypes;

namespace Content.Client.ADT.Devil;

public sealed class ADTDevilContractEui : BaseEui
{
    private readonly DefaultWindow _window = new()
    {
        Title = Loc.GetString("adt-devil-contract-title"),
        MinSize = new Vector2(440, 350),
    };
    private BoxContainer? _columns;
    private PanelContainer? _summary;
    private DevilContractItemPicker? _itemPicker;
    private DevilContractCardPicker? _cardPicker;
    private DevilBodyChangePicker? _bodyPicker;
    private static readonly Color Ink = Color.FromHex("#F3D1AA");
    private static readonly Color Accent = Color.FromHex("#F7BD83");

    public override void Opened()
    {
        _window.OnClose += OnClosed;
        _window.OnResized += AdaptLayout;
        DevilWindowLayout.Open(_window, new Vector2(865, 635));
    }

    public override void Closed()
    {
        _itemPicker?.Close();
        _cardPicker?.Close();
        _bodyPicker?.Close();
        _window.OnClose -= OnClosed;
        _window.OnResized -= AdaptLayout;
        _window.Close();
    }

    private void OnClosed() => SendMessage(new CloseEuiMessage());

    public override void HandleState(EuiStateBase state)
    {
        if (state is not DevilContractState contract)
            return;

        _itemPicker?.Close();
        _cardPicker?.Close();
        _bodyPicker?.Close();
        _window.Contents.DisposeAllChildren();
        var root = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 8,
            HorizontalExpand = true, VerticalExpand = true };
        var header = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 3 };
        header.AddChild(Heading(contract.Draft ? "adt-devil-contract-draft-heading" : "adt-devil-contract-review-heading"));
        if (contract.Seller.Length > 0)
        {
            var sellerLabel = Loc.GetString("adt-devil-contract-customer-name", ("name", contract.Seller));
            header.AddChild(new Label
            {
                Text = sellerLabel,
                Align = Label.AlignMode.Left,
                ClipText = true,
                ToolTip = sellerLabel,
                FontColorOverride = Accent,
            });
        }
        root.AddChild(Panel(header, "#321D29"));
        var columns = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 16 };
        var price = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 8,
            HorizontalExpand = true,
        };
        price.AddChild(Heading("adt-devil-contract-price"));
        price.AddChild(new Label { Text = Loc.GetString("adt-devil-contract-one-soul"), FontColorOverride = Accent });
        var selectedSeller = contract.SelectedSeller;
        AddParagraph(price, Loc.GetString("adt-devil-contract-soul-claim"), 190);
        var scroll = new ScrollContainer { HorizontalExpand = true, VerticalExpand = true, HScrollEnabled = false };

        var terms = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            HorizontalExpand = true,
            SeparationOverride = 7,
        };
        terms.AddChild(Heading("adt-devil-contract-terms"));
        if (contract.Warning.Length > 0)
        {
            var warning = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical };
            AddParagraph(warning, contract.Warning, 490, Accent);
            terms.AddChild(Panel(warning, "#3D242D"));
        }
        if (contract.Lines.Length == 0)
            terms.AddChild(new Label { Text = Loc.GetString("adt-devil-contract-empty"), StyleClasses = { "LabelSubText" } });
        for (var i = 0; i < contract.Lines.Length; i++)
        {
            var index = i;
            var line = contract.Lines[index];
            var entry = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 5 };
            var termHeader = new BoxContainer { SeparationOverride = 8 };
            termHeader.AddChild(new Label
            {
                Text = Loc.GetString("adt-devil-contract-term-number", ("number", i + 1)),
                FontColorOverride = Ink,
                HorizontalExpand = true,
            });
            if (contract.Draft)
                AddButton(termHeader, "adt-devil-contract-remove", () => SendMessage(new DevilContractRemove(index)));
            entry.AddChild(termHeader);
            AddParagraph(entry, line.Description, 490);
            if (contract.Draft)
            {
                AddParagraph(entry, Loc.GetString("adt-devil-contract-line-cost", ("cost", line.Cost)), 490, Accent);
            }
            terms.AddChild(Panel(entry, "#2B1D25"));
        }

        if (contract.Draft && contract.Lines.Length < DevilContractRules.MaxTerms)
        {
            var editor = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 5 };
            editor.AddChild(Heading("adt-devil-contract-editor-heading"));
            AddTermEditor(editor, contract.Targets, selectedSeller, scroll);
            terms.AddChild(Panel(editor, "#261B24"));
        }

        if (contract.Draft)
        {
            AddParagraph(price, contract.Capacity, 190);
            AddParagraph(price, contract.Total, 190);
        }

        var footer = new ADTFlowContainer { HSeparation = 8, VSeparation = 6, HorizontalExpand = true };
        AddButton(footer, "adt-devil-contract-refresh", () => SendMessage(new DevilContractRefresh()));
        var hasTerms = contract.Lines.Length > 0;
        if (contract.Draft)
        {
            var offer = AddButton(footer, "adt-devil-contract-offer", () => SendMessage(new DevilContractOffer()));
            offer.Disabled = !hasTerms || !selectedSeller.CanOffer;

            AddButton(footer, "adt-devil-contract-close-draft", _window.Close);
        }
        else
        {
            AddButton(footer, "adt-devil-contract-sign", () => SendMessage(new DevilContractSign()));
            AddButton(footer, "adt-devil-contract-decline", _window.Close);
        }

        _summary = Panel(price, "#2D2028");
        _summary.VerticalAlignment = Control.VAlignment.Top;
        _columns = columns;
        columns.AddChild(_summary);
        columns.AddChild(terms);
        scroll.AddChild(columns);
        root.AddChild(scroll);
        root.AddChild(Panel(footer, "#251A24"));
        _window.Contents.AddChild(DevilWindowLayout.Scroll(root));
        AdaptLayout();
    }

    private void AdaptLayout()
    {
        if (_columns == null || _summary == null)
            return;

        var wide = _window.Size.X >= 735;
        _columns.Orientation = wide ? BoxContainer.LayoutOrientation.Horizontal : BoxContainer.LayoutOrientation.Vertical;
        _summary.MinWidth = wide ? 212 : 0;
        _summary.MaxWidth = wide ? 235 : float.PositiveInfinity;
    }

    private void AddTermEditor(BoxContainer parent, DevilContractTarget[] availableTargets, DevilContractTarget seller, ScrollContainer outerScroll)
    {
        var targets = new OptionButton
        {
            Filterable = true,
        };
        targets.AddItem(Loc.GetString("adt-devil-contract-seller-target"), 0);
        for (var i = 0; i < availableTargets.Length; i++)
            targets.AddItem(availableTargets[i].Name, i + 1);
        targets.SelectId(0);
        targets.OnItemSelected += e => targets.SelectId(e.Id);
        AddField(parent, "adt-devil-contract-target-label", targets);

        var triggers = new OptionButton();
        foreach (var trigger in Enum.GetValues<DevilContractTrigger>())
            triggers.AddItem(Loc.GetString($"adt-devil-contract-trigger-{trigger.ToString().ToLowerInvariant()}"), (int) trigger);
        triggers.SelectId((int) DevilContractTrigger.Signing);
        AddField(parent, "adt-devil-contract-trigger-label", triggers);

        var threshold = new LineEdit { Visible = false };
        parent.AddChild(threshold);
        triggers.OnItemSelected += e =>
        {
            triggers.SelectId(e.Id);
            var trigger = (DevilContractTrigger) e.Id;
            threshold.Visible = trigger is DevilContractTrigger.Delay or DevilContractTrigger.Damage;
            threshold.PlaceHolder = trigger == DevilContractTrigger.Delay
                ? Loc.GetString("adt-devil-contract-delay-input", ("max", DevilContractRules.MaxDelaySeconds))
                : Loc.GetString("adt-devil-contract-damage-input", ("max", DevilContractRules.MaxDamage));
        };

        var types = new OptionButton();
        foreach (var type in Enum.GetValues<DevilContractEffectType>())
            types.AddItem(Loc.GetString($"adt-devil-contract-type-{type.ToString().ToLowerInvariant()}"), (int) type);
        types.SelectId((int) DevilContractEffectType.Spawn);
        AddField(parent, "adt-devil-contract-type-label", types);

        EntityPrototype? selectedItem = null;
        var itemName = new Label { FontColorOverride = Accent, ClipText = true };
        var itemButton = AddButton(parent, "adt-devil-contract-catalog-choose", () =>
        {
            if (_itemPicker is { IsOpen: true })
                return;

            _itemPicker = new DevilContractItemPicker(item =>
            {
                selectedItem = item;
                itemName.Text = Loc.GetString("adt-devil-contract-catalog-selection", ("name", item.Name), ("price", DevilContractItemPicker.FormatPrice(item)));
            });
            _itemPicker.OpenCentered();
        });
        parent.AddChild(itemName);
        var roleplayType = new OptionButton { Visible = false };
        foreach (var option in new[] { DevilContractEffect.Roleplay, DevilContractEffect.Love, DevilContractEffect.Separation, DevilContractEffect.Hatred })
            roleplayType.AddItem(Loc.GetString($"adt-devil-roleplay-{option.ToString().ToLowerInvariant()}"), (int) option);
        roleplayType.SelectId((int) DevilContractEffect.Roleplay);
        parent.AddChild(roleplayType);

        var roleplayTitle = new LineEdit { PlaceHolder = Loc.GetString("adt-devil-roleplay-title"), Visible = false };
        parent.AddChild(roleplayTitle);
        var relationshipTarget = new OptionButton { Visible = false };
        relationshipTarget.AddItem(Loc.GetString("adt-devil-contract-seller-target"), 0);
        for (var i = 0; i < availableTargets.Length; i++)
            relationshipTarget.AddItem(availableTargets[i].Name, i + 1);
        relationshipTarget.SelectId(0);
        relationshipTarget.OnItemSelected += e => relationshipTarget.SelectId(e.Id);
        var partnerLabel = new Label { Text = Loc.GetString("adt-devil-roleplay-partner"), Visible = false };
        parent.AddChild(partnerLabel);
        parent.AddChild(relationshipTarget);
        outerScroll.OnScrolled += () =>
        {
            CloseOptions(targets);
            CloseOptions(triggers);
            CloseOptions(types);
            CloseOptions(roleplayType);
            CloseOptions(relationshipTarget);
        };

        var roleplay = new LineEdit
        {
            Visible = false,
            PlaceHolder = Loc.GetString("adt-devil-contract-roleplay-input", ("max", DevilContractRules.MaxRoleplayLength)),
        };
        parent.AddChild(roleplay);
        void UpdateRoleplay()
        {
            var other = roleplayType.SelectedId == (int) DevilContractEffect.Roleplay;
            roleplay.Visible = roleplayTitle.Visible = roleplayType.Visible && other;
            relationshipTarget.Visible = partnerLabel.Visible = roleplayType.Visible && !other;
        }
        roleplayType.OnItemSelected += e =>
        {
            roleplayType.SelectId(e.Id);
            UpdateRoleplay();
        };

        DevilContractEffect? selectedEffect = null;
        var cardName = new Label { FontColorOverride = Accent, ClipText = true };
        var effectiveCardPrice = new Label { FontColorOverride = Accent, ClipText = true };
        var cardButton = AddButton(parent, "adt-devil-contract-card-choose", () =>
        {
            if (_cardPicker is { IsOpen: true })
                return;

            var type = (DevilContractEffectType) types.SelectedId;
            var quote = targets.SelectedId > 0 ? availableTargets[targets.SelectedId - 1] : seller;
            var window = new DevilContractCardPicker(type, effect =>
            {
                selectedEffect = effect;
                cardName.Text = DevilContractCardPicker.GetName(effect);
                UpdateCardPrice();
            }, quote.PriceMultiplier, quote.PriceReason);
            _cardPicker = window;
            window.OnClose += window.Dispose;
            DevilWindowLayout.Open(window, new Vector2(700, 535));
        });

        parent.AddChild(cardName);
        parent.AddChild(effectiveCardPrice);
        targets.OnItemSelected += _ => UpdateCardPrice();

        void UpdateCardPrice()
        {
            effectiveCardPrice.Visible = selectedEffect.HasValue;
            if (selectedEffect is not { } effect)
                return;

            var quote = targets.SelectedId > 0 ? availableTargets[targets.SelectedId - 1] : seller;
            effectiveCardPrice.Text = DevilContractCardPicker.FormatPrice(DevilContractCards.Entries[effect], quote.PriceMultiplier);
            effectiveCardPrice.ToolTip = quote.PriceReason;
        }

        DevilBodyChange? bodyChange = null;
        var bodyName = new Label { FontColorOverride = Accent, ClipText = true };
        var bodyButton = AddButton(parent, "adt-devil-body-select", () =>
        {
            if (_bodyPicker is { IsOpen: true })
                return;

            var picker = new DevilBodyChangePicker(change =>
            {
                bodyChange = change;
                bodyName.Text = DevilBodyChanges.Describe(change);
            });
            _bodyPicker = picker;
            picker.OnClose += picker.Dispose;
            DevilWindowLayout.Open(picker, new Vector2(770, 565));
        });
        parent.AddChild(bodyName);

        void SetType(DevilContractEffectType type)
        {
            types.SelectId((int) type);
            _cardPicker?.Close();
            _itemPicker?.Close();
            _bodyPicker?.Close();
            bodyChange = null;
            selectedEffect = null;
            UpdateCardPrice();
            cardName.Text = "";
            roleplayType.Visible = type == DevilContractEffectType.Roleplay;
            UpdateRoleplay();
            itemButton.Visible = itemName.Visible = type == DevilContractEffectType.Spawn;
            var cardType = type is DevilContractEffectType.Effect or DevilContractEffectType.Punishment;
            cardButton.Visible = cardName.Visible = cardType;
            bodyButton.Visible = bodyName.Visible = type == DevilContractEffectType.Change;
        }

        SetType(DevilContractEffectType.Spawn);
        types.OnItemSelected += e => SetType((DevilContractEffectType) e.Id);

        var inputWarning = new Label { Visible = false };
        parent.AddChild(inputWarning);
        AddButton(parent, "adt-devil-contract-add", () =>
        {
            var trigger = (DevilContractTrigger) triggers.SelectedId;
            var amount = 0;
            if (threshold.Visible)
            {
                var max = trigger == DevilContractTrigger.Delay ? DevilContractRules.MaxDelaySeconds : DevilContractRules.MaxDamage;
                if (!int.TryParse(threshold.Text, NumberStyles.None, CultureInfo.InvariantCulture, out amount)
                    || amount < 1 || amount > max)
                {
                    inputWarning.Text = Loc.GetString("adt-devil-contract-number-invalid", ("max", max));
                    inputWarning.Visible = true;
                    return;
                }
            }

            var text = roleplay.Visible ? roleplay.Text.Trim() : null;
            var title = roleplayTitle.Visible ? roleplayTitle.Text.Trim() : null;
            if (text is { Length: 0 or > DevilContractRules.MaxRoleplayLength } ||
                title is { Length: 0 or > DevilContractRules.MaxRoleplayTitle })
            {
                inputWarning.Text = Loc.GetString("adt-devil-contract-text-invalid", ("max", DevilContractRules.MaxRoleplayLength));
                inputWarning.Visible = true;
                return;
            }

            var target = targets.SelectedId > 0 ? availableTargets[targets.SelectedId - 1].Entity : NetEntity.Invalid;
            var type = (DevilContractEffectType) types.SelectedId;
            if (type is DevilContractEffectType.Effect or DevilContractEffectType.Punishment && selectedEffect == null)
            {
                inputWarning.Text = Loc.GetString("adt-devil-contract-card-choose");
                inputWarning.Visible = true;
                return;
            }

            if (type == DevilContractEffectType.Change && bodyChange == null)
            {
                inputWarning.Text = Loc.GetString("adt-devil-body-select");
                inputWarning.Visible = true;
                return;
            }

            var effect = type == DevilContractEffectType.Change
                ? DevilContractEffect.BodyChange
                : type == DevilContractEffectType.Roleplay
                    ? (DevilContractEffect) roleplayType.SelectedId
                    : type == DevilContractEffectType.Cancellation
                        ? DevilContractEffect.CancelContracts
                        : selectedEffect ?? DevilContractEffect.SummonItem;
            if (effect == DevilContractEffect.SummonItem && selectedItem == null)
            {
                inputWarning.Text = Loc.GetString("adt-devil-contract-catalog-choose");
                inputWarning.Visible = true;
                return;
            }

            var itemId = effect == DevilContractEffect.SummonItem ? selectedItem?.ID : null;
            NetEntity? partner = relationshipTarget.Visible
                ? relationshipTarget.SelectedId == 0 ? seller.Entity : availableTargets[relationshipTarget.SelectedId - 1].Entity
                : null;
            if (partner == (target == NetEntity.Invalid ? seller.Entity : target))
            {
                inputWarning.Text = Loc.GetString("adt-devil-roleplay-distinct");
                inputWarning.Visible = true;
                return;
            }
            SendMessage(new DevilContractAdd(new DevilContractChoice(effect, target, trigger, amount, text, itemId, bodyChange, title, partner)));
        });
    }

    private static BoxContainer AddField(BoxContainer parent, string title, OptionButton field)
    {
        var row = new BoxContainer { SeparationOverride = 8 };
        row.AddChild(new Label
        {
            Text = Loc.GetString(title),
            MinWidth = 115,
            VerticalAlignment = Control.VAlignment.Center,
        });
        field.HorizontalExpand = true;
        row.AddChild(field);
        parent.AddChild(row);
        return row;
    }

    private static Label Heading(string key) => new()
    {
        Text = Loc.GetString(key),
        FontColorOverride = Ink,
        StyleClasses = { "LabelHeading" },
    };

    private static PanelContainer Panel(Control content, string color)
    {
        content.Margin = new Thickness(10);
        var panel = new PanelContainer
        {
            PanelOverride = new StyleBoxFlat
            {
                BackgroundColor = Color.FromHex(color),
                BorderColor = Color.FromHex("#77433D"),
                BorderThickness = new Thickness(1),
            },
        };
        panel.AddChild(content);
        return panel;
    }

    private static void CloseOptions(OptionButton option)
    {
        if (option.OptionsScroll.Parent is Popup popup)
            popup.Close();
    }

    private static void AddParagraph(BoxContainer parent, string text, float width, Color? color = null)
    {
        var label = new RichTextLabel { MaxWidth = width };
        var message = new FormattedMessage();
        message.AddText(text);
        label.SetMessage(message, color);
        parent.AddChild(label);
    }

    private static Button AddButton(Control container, string label, Action handler)
    {
        var button = new Button { Text = Loc.GetString(label) };
        button.OnPressed += _ => handler();
        container.AddChild(button);
        return button;
    }
}
