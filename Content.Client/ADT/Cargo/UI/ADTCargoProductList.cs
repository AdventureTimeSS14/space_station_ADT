using System.Numerics;
using Content.Shared.Cargo.Prototypes;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.Client.ADT.Cargo.UI;

public sealed class ADTCargoProductList : ScrollContainer
{
    private const float DefaultRowHeight = 40f;

    private readonly ContentContainer _content;
    private readonly Dictionary<CargoProductPrototype, ADTCargoProductRow> _rows = new();
    private readonly Dictionary<ProtoId<CargoProductPrototype>, float> _heights = new();

    private Func<CargoProductPrototype, ADTCargoProductRow>? _generateItem;
    private List<CargoProductPrototype> _data = new();
    private float _estimatedHeight;
    private int _topIndex;
    private int _bottomIndex;

    public Func<CargoProductPrototype, ADTCargoProductRow>? GenerateItem
    {
        get => _generateItem;
        set
        {
            _generateItem = value;
            _estimatedHeight = 0f;
            _heights.Clear();
        }
    }

    public IReadOnlyList<CargoProductPrototype> Data => _data;

    public ADTCargoProductList()
    {
        HorizontalExpand = true;
        VerticalExpand = true;
        HScrollEnabled = false;

        _content = new ContentContainer(this);
        AddChild(_content);

        OnScrolled += UpdateVisibleRange;
        OnResized += UpdateVisibleRange;
        _content.OnResized += UpdateVisibleRange;
    }

    public void PopulateList(IReadOnlyList<CargoProductPrototype> data)
    {
        ClearRows();
        _heights.Clear();
        _data = new List<CargoProductPrototype>(data);
        _topIndex = 0;
        _bottomIndex = 0;

        EnsureEstimatedHeight();
        SetScrollValue(Vector2.Zero);
        UpdateVisibleRange();
        InvalidateContent();
    }

    public void UpdateRows(Action<CargoProductPrototype, ADTCargoProductRow> update)
    {
        foreach (var (product, row) in _rows)
            update(product, row);
    }

    public void CollapseOtherRows(ADTCargoProductRow row)
    {
        foreach (var other in _rows.Values)
        {
            if (other != row && other.Details.Visible)
                other.SetExpanded(false);
        }
    }

    public void ResetHeight(ProtoId<CargoProductPrototype> product)
    {
        if (_heights.Remove(product))
            InvalidateContent();
    }

    public void InvalidateRows()
    {
        InvalidateContent();
    }

    private void ClearRows()
    {
        foreach (var row in _rows.Values)
            _content.RemoveChild(row);
        _rows.Clear();
    }

    private void InvalidateContent()
    {
        _content.InvalidateMeasure();
        _content.InvalidateArrange();
    }

    private float GetHeight(CargoProductPrototype product)
    {
        return _heights.TryGetValue(product.ID, out var height) && height > 0f
            ? height
            : _estimatedHeight;
    }

    private float GetTotalHeight()
    {
        var total = 0f;
        foreach (var product in _data)
            total += GetHeight(product);
        return total;
    }

    private float GetOffset(int index)
    {
        var offset = 0f;
        for (var i = 0; i < index; i++)
            offset += GetHeight(_data[i]);
        return offset;
    }

    private void EnsureEstimatedHeight()
    {
        if (_estimatedHeight > 0f || _generateItem == null || _data.Count == 0)
            return;

        var sample = _generateItem(_data[0]);
        sample.SetExpanded(false);
        _content.AddChild(sample);
        var width = _content.Size.X > 0f ? _content.Size.X : 300f;
        sample.Measure(new Vector2(width, float.PositiveInfinity));
        if (sample.DesiredSize.Y > 0f)
            _estimatedHeight = sample.DesiredSize.Y;
        sample.Orphan();

        if (_estimatedHeight <= 0f)
            _estimatedHeight = DefaultRowHeight;
    }

    private void UpdateVisibleRange()
    {
        if (Disposed || _generateItem == null || _data.Count == 0 || Size.Y <= 0f)
        {
            if (_rows.Count == 0)
                return;

            ClearRows();
            _topIndex = 0;
            _bottomIndex = 0;
            InvalidateContent();
            return;
        }

        var scroll = GetScrollValue().Y;
        var viewportBottom = scroll + Size.Y;
        var topIndex = 0;
        var offset = 0f;
        while (topIndex < _data.Count)
        {
            var height = GetHeight(_data[topIndex]);
            if (offset + height > scroll)
                break;

            offset += height;
            topIndex++;
        }

        var bottomIndex = topIndex;
        var bottom = offset;
        while (bottomIndex < _data.Count && bottom < viewportBottom)
        {
            bottom += GetHeight(_data[bottomIndex]);
            bottomIndex++;
        }

        if (topIndex == _topIndex && bottomIndex == _bottomIndex)
            return;

        _topIndex = topIndex;
        _bottomIndex = bottomIndex;

        var visible = new HashSet<CargoProductPrototype>();
        for (var i = topIndex; i < bottomIndex; i++)
            visible.Add(_data[i]);

        var stale = new List<CargoProductPrototype>();
        foreach (var product in _rows.Keys)
        {
            if (!visible.Contains(product))
                stale.Add(product);
        }

        foreach (var product in stale)
        {
            if (!_rows.Remove(product, out var row))
                continue;

            _content.RemoveChild(row);
        }

        for (var i = topIndex; i < bottomIndex; i++)
        {
            var product = _data[i];
            if (_rows.ContainsKey(product))
                continue;

            var row = _generateItem(product);
            _rows.Add(product, row);
            _content.AddChild(row);
        }

        InvalidateContent();
    }

    private sealed class ContentContainer : Control
    {
        private readonly ADTCargoProductList _owner;
        private float _measuredWidth = -1f;

        public ContentContainer(ADTCargoProductList owner)
        {
            _owner = owner;
        }

        protected override Vector2 MeasureOverride(Vector2 availableSize)
        {
            var width = availableSize.X;
            if (width > 0f && Math.Abs(width - _measuredWidth) > 0.01f)
            {
                _measuredWidth = width;
                _owner._heights.Clear();
            }

            foreach (var child in Children)
            {
                child.Measure(new Vector2(width, float.PositiveInfinity));
                if (width <= 0f || child is not ADTCargoProductRow { Product: { } product } row)
                    continue;

                var height = row.DesiredSize.Y;
                if (height > 0f)
                    _owner._heights[product.ID] = height;
            }

            return new Vector2(width, _owner.GetTotalHeight());
        }

        protected override Vector2 ArrangeOverride(Vector2 finalSize)
        {
            var offset = _owner.GetOffset(_owner._topIndex);
            for (var i = _owner._topIndex; i < _owner._bottomIndex; i++)
            {
                var product = _owner._data[i];
                if (!_owner._rows.TryGetValue(product, out var row))
                    continue;

                var height = _owner.GetHeight(product);
                row.Arrange(UIBox2.FromDimensions(0f, offset, finalSize.X, height));
                offset += height;
            }

            return finalSize;
        }
    }
}
