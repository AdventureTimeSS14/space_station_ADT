using System.Numerics;
using Content.Client.ADT.InconnuOS.UI;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.ADT.Arena.UI;

public readonly record struct ADTArenaHordeChoiceEntry(Texture Icon, string Name, string Level, string Description, bool Weapon, bool Evolution);

public sealed class ADTArenaHordeChoiceControl : PanelContainer
{
    private static readonly Color Accent = Color.FromHex("#f2c94c");
    private static readonly Color WeaponColor = Color.FromHex("#ffb36b");
    private static readonly Color PassiveColor = Color.FromHex("#8fd0ff");

    private readonly Label _title;
    private readonly BoxContainer _cards;
    private readonly Font _titleFont;
    private readonly Font _nameFont;
    private readonly Font _smallFont;

    public event Action<int>? OnPick;

    public ADTArenaHordeChoiceControl(IResourceCache cache)
    {
        MouseFilter = MouseFilterMode.Stop;

        _titleFont = OsStyle.CreateBoldFont(cache, 16);
        _nameFont = OsStyle.CreateBoldFont(cache, 13);
        _smallFont = OsStyle.CreateFont(cache, 11);

        PanelOverride = new StyleBoxFlat
        {
            BackgroundColor = Color.FromHex("#0b0e14e8"),
            BorderColor = Accent,
            BorderThickness = new Thickness(2),
            ContentMarginLeftOverride = 10,
            ContentMarginRightOverride = 10,
            ContentMarginTopOverride = 8,
            ContentMarginBottomOverride = 10,
        };

        var root = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 8,
        };

        _title = new Label
        {
            HorizontalAlignment = HAlignment.Center,
            FontOverride = _titleFont,
            FontColorOverride = Accent,
        };

        _cards = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 8,
        };

        root.AddChild(_title);
        root.AddChild(_cards);
        AddChild(root);
    }

    public void SetChoices(IReadOnlyList<ADTArenaHordeChoiceEntry> entries, string title)
    {
        _title.Text = title;
        _cards.RemoveAllChildren();

        for (var i = 0; i < entries.Count; i++)
        {
            var index = i;
            var entry = entries[i];

            var card = new ContainerButton
            {
                SetWidth = 200,
                MinHeight = 120,
            };

            card.AddStyleClass(ContainerButton.StyleClassButton);
            card.OnPressed += _ => OnPick?.Invoke(index);

            var body = new BoxContainer
            {
                Orientation = BoxContainer.LayoutOrientation.Vertical,
                SeparationOverride = 4,
                Margin = new Thickness(8),
            };

            var header = new BoxContainer
            {
                Orientation = BoxContainer.LayoutOrientation.Horizontal,
                SeparationOverride = 6,
            };

            header.AddChild(new TextureRect
            {
                Texture = entry.Icon,
                TextureScale = new Vector2(2f, 2f),
                Stretch = TextureRect.StretchMode.KeepCentered,
                VerticalAlignment = VAlignment.Center,
            });

            var names = new BoxContainer
            {
                Orientation = BoxContainer.LayoutOrientation.Vertical,
                VerticalAlignment = VAlignment.Center,
            };

            names.AddChild(new Label
            {
                Text = entry.Name,
                FontOverride = _nameFont,
                FontColorOverride = entry.Evolution ? Accent : entry.Weapon ? WeaponColor : PassiveColor,
                ClipText = true,
            });

            names.AddChild(new Label
            {
                Text = entry.Level,
                FontOverride = _smallFont,
                FontColorOverride = OsStyle.TextDim,
            });

            header.AddChild(names);

            var description = new RichTextLabel();
            description.SetMessage(entry.Description, OsStyle.Text);

            body.AddChild(header);
            body.AddChild(description);
            card.AddChild(body);

            _cards.AddChild(card);
        }
    }
}
