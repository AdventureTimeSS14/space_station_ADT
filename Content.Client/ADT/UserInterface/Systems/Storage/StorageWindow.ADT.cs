using System.Numerics;
using Robust.Client.Input;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.UserInterface.Systems.Storage.Controls;

public sealed partial class StorageWindow
{
    private const int LargeStorageRows = 7;
    private const int PieceClipMargin = 2048;
    public const string ExpandTexturePath = "/Textures/ADT/Interface/Storage/expand.png";
    private const string CollapseTexturePath = "/Textures/ADT/Interface/Storage/collapse.png";

    private const float SidebarWidth = 32f;

    [Dependency] private IInputManager _adtInput = default!;

    private readonly VScrollBar _verticalScroll = new()
    {
        Visible = false,
        ReservesSpace = false,
    };

    private readonly HScrollBar _horizontalScroll = new()
    {
        Visible = false,
        ReservesSpace = false,
        Margin = new Thickness(SidebarWidth, 0f, 0f, 0f),
    };

    private Control? _adtTrackedParent;
    private bool _adtExpanded;

    private StorageGridViewport GridViewport => (StorageGridViewport) _backgroundGrid.Parent!;

    public void ScrollRows(GUIMouseWheelEventArgs args)
    {
        var sideways = args.Delta.Y == 0f || _adtInput.IsKeyDown(Keyboard.Key.Shift) || !_verticalScroll.Visible;
        ScrollBar bar = sideways && _horizontalScroll.Visible ? _horizontalScroll : _verticalScroll;
        if (!bar.Visible)
            return;

        bar.ValueTarget -= args.Delta.Y == 0f ? -args.Delta.X : args.Delta.Y;
        args.Handle();
    }

    private void SetupScrollBars()
    {
        var content = GridViewport.Parent!;
        content.AddChild(_verticalScroll);
        content.Parent!.AddChild(_horizontalScroll);

        SetupScrollBar(_verticalScroll);
        SetupScrollBar(_horizontalScroll);
    }

    private void SetupScrollBar(ScrollBar bar)
    {
        bar.MouseFilter = MouseFilterMode.Stop;
        bar.OnValueChanged += _ => UpdateScrollOffset();
    }

    private void UpdateScrollOffset()
    {
        GridViewport.SetOffset(new Vector2i(
            (int) MathF.Round(_horizontalScroll.Value),
            (int) MathF.Round(_verticalScroll.Value)));
    }

    public static void SetScrollRange(ScrollBar bar, int visible, int total)
    {
        bar.Visible = visible < total;
        bar.Page = 0f;
        bar.MaxValue = total;
        bar.Page = visible;
        bar.ValueTarget = bar.ValueTarget;
    }

    protected override void MouseWheel(GUIMouseWheelEventArgs args)
    {
        base.MouseWheel(args);
        ScrollRows(args);
    }

    private bool IsLargeStorage(int rows)
    {
        return rows >= LargeStorageRows && _storageController.CompactLargeStorage;
    }

    private int GetVisibleRows(int rows)
    {
        return GetVisibleSize(new Vector2i(0, rows)).Y;
    }

    private Vector2i GetVisibleSize(Vector2i total)
    {
        return IsLargeStorage(total.Y) && !_adtExpanded
            ? Vector2i.ComponentMin(total, _storageController.CompactStorageSize)
            : total;
    }

    private void UpdateLargeStorage(Box2i grid)
    {
        var total = grid.Size + Vector2i.One;
        var visible = GetVisibleSize(total);
        GridViewport.SetView(visible, total, (Vector2) _emptyTexture!.Size * 2);
        SetScrollRange(_verticalScroll, visible.Y, total.Y);
        SetScrollRange(_horizontalScroll, visible.X, total.X);
        UpdateScrollOffset();

        if (visible == total && !_adtExpanded)
            return;

        var toggle = new TextureButton
        {
            Name = "ExpandButton",
            TexturePath = _adtExpanded ? CollapseTexturePath : ExpandTexturePath,
            Scale = new Vector2(2, 2),
            ToolTip = Loc.GetString(_adtExpanded ? "adt-storage-window-collapse" : "adt-storage-window-expand"),
        };
        toggle.OnPressed += _ =>
        {
            _adtExpanded = !_adtExpanded;
            BuildGridRepresentation();
        };

        _sidebar.GetChild(_sidebar.ChildCount - 1).AddChild(toggle);
    }

    protected override void EnteredTree()
    {
        base.EnteredTree();

        if (Parent == null)
            return;

        _adtTrackedParent = Parent;
        _adtTrackedParent.OnResized += OnAdtParentResized;
    }

    protected override void ExitedTree()
    {
        if (_adtTrackedParent != null)
            _adtTrackedParent.OnResized -= OnAdtParentResized;

        _adtTrackedParent = null;
        base.ExitedTree();
    }

    private void OnAdtParentResized()
    {
        if (_adtTrackedParent == null || Parent != _adtTrackedParent || Parent is LayoutContainer)
            return;

        InvalidateArrange();
        Parent.InvalidateArrange();
    }
}
