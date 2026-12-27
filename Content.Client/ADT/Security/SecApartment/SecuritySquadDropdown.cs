using System.Numerics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.ADT.Security.SecApartment;

public sealed class SecuritySquadDropdown : ContainerButton
{
    private readonly SecuritySquadName _label = new() { HorizontalExpand = true };
    private readonly List<(int Id, string Name)> _items = new();
    private Popup? _popup;
    private int _selected;

    public event Action<int>? OnItemSelected;

    public SecuritySquadDropdown()
    {
        AddStyleClass(StyleClassButton);
        AddChild(new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 6,
            Children =
            {
                _label,
                new TextureRect
                {
                    StyleClasses = { OptionButton.StyleClassOptionTriangle },
                    VerticalAlignment = VAlignment.Center,
                },
            },
        });
        OnPressed += _ => Open();
    }

    public void SetItems(IEnumerable<(int Id, string Name)> items, int selected)
    {
        _popup?.Close();
        _items.Clear();
        _items.AddRange(items);
        _selected = selected;
        _label.Text = _items.Find(item => item.Id == selected).Name ?? string.Empty;
        ToolTip = _label.Text;
        Disabled = _items.Count <= 1;
    }

    private void Open()
    {
        var root = Root;
        if (root == null || _items.Count <= 1 || _popup != null)
            return;

        var choices = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 2 };
        var popup = new Popup();
        foreach (var (id, name) in _items)
        {
            var option = new Button
            {
                Text = name,
                ToolTip = name,
                TextAlign = Label.AlignMode.Left,
                ClipText = true,
                ToggleMode = true,
                Pressed = id == _selected,
            };
            option.OnPressed += _ =>
            {
                popup.Close();
                if (id != _selected)
                    OnItemSelected?.Invoke(id);
            };
            choices.AddChild(option);
        }

        var panel = new PanelContainer
        {
            StyleClasses = { "BorderedWindowPanel" },
            Children =
            {
                new ScrollContainer
                {
                    MaxHeight = 280,
                    HScrollEnabled = false,
                    ReturnMeasure = true,
                    Margin = new Thickness(4),
                    Children = { choices },
                },
            },
        };
        popup.AddChild(panel);
        popup.OnPopupHide += () =>
        {
            _popup = null;
            popup.Orphan();
        };

        _popup = popup;
        root.ModalRoot.AddChild(popup);
        var menuWidth = Math.Min(root.Size.X, Math.Max(Width, 240));
        panel.Measure(new Vector2(menuWidth, root.Size.Y));
        var origin = GlobalPosition;
        origin.X = Math.Max(0, GlobalPosition.X + Width - menuWidth);
        popup.Open(UIBox2.FromDimensions(origin + new Vector2(0, Height + 2),
            new Vector2(menuWidth, panel.DesiredSize.Y)), altPosUp: origin - new Vector2(0, 2));
    }

    protected override void ExitedTree()
    {
        _popup?.Close();
        base.ExitedTree();
    }
}
